using JayaSakti.Contracts;
using Backend.Models;
using Microsoft.EntityFrameworkCore;

namespace Backend.Services;

public class PenjualanService : IPenjualanService
{
    private readonly rapi_dbContext _db;
    private readonly ILogger<PenjualanService> _logger;

    public PenjualanService(rapi_dbContext db, ILogger<PenjualanService> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task<PagedResult<PenjualanResult>> BrowseAsync(int page = 1, int pageSize = 20)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 200);
        var query = _db.nota_retail.AsNoTracking().OrderByDescending(n => n.tgl_jual);
        var total = await query.CountAsync();
        var headers = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        var invoices = headers.Select(h => h.invoice).ToList();
        var details = await _db.nota_detail.AsNoTracking().Where(d => invoices.Contains(d.invoice)).ToListAsync();
        return new PagedResult<PenjualanResult>
        {
            Page = page, PageSize = pageSize, TotalCount = total,
            Items = headers.Select(h => Map(h, details.Where(d => d.invoice == h.invoice))).ToList()
        };
    }

    public async Task<PenjualanResult?> GetByInvoiceAsync(string invoice)
    {
        if (string.IsNullOrWhiteSpace(invoice)) return null;
        var header = await _db.nota_retail.AsNoTracking().FirstOrDefaultAsync(n => n.invoice == invoice);
        if (header == null) return null;
        var details = await _db.nota_detail.AsNoTracking().Where(d => d.invoice == invoice).ToListAsync();
        return Map(header, details);
    }

    public async Task<List<OmzetPenjualanItem>> OmzetAsync(DateTime? from, DateTime? to)
    {
        var query = _db.nota_retail.AsNoTracking()
            .Where(n => n.status_data == 1
                && (!from.HasValue || n.tgl_jual >= from.Value)
                && (!to.HasValue || n.tgl_jual < to.Value.AddDays(1)));
        var rows = await query
            .GroupBy(n => n.jenis_bayar)
            .Select(g => new
            {
                JenisBayar = g.Key,
                Total = g.Sum(x => x.total_grand ?? 0m),
                JumlahNota = g.Count()
            })
            .ToListAsync();

        var ids = rows
            .Select(r => int.TryParse(r.JenisBayar, out var id) ? id : (int?)null)
            .Where(id => id.HasValue)
            .Select(id => id!.Value)
            .Distinct()
            .ToList();
        var names = await _db.jenis_bayar.AsNoTracking()
            .Where(j => ids.Contains(j.id))
            .ToDictionaryAsync(j => j.id, j => j.name);

        return rows
            .Select(r =>
            {
                var id = int.TryParse(r.JenisBayar, out var parsed) ? parsed : (int?)null;
                var nama = id.HasValue && names.TryGetValue(id.Value, out var name)
                    ? name
                    : "(Tidak diketahui)";
                return new OmzetPenjualanItem { JenisBayarId = id, Nama = nama, Total = r.Total, JumlahNota = r.JumlahNota };
            })
            .OrderByDescending(i => i.Total)
            .ToList();
    }

    public async Task<PenjualanSaveResult> CreateAsync(CreatePenjualanRequest request)
    {
        var validationError = PenjualanValidator.Validate(request);
        if (validationError != null)
            return PenjualanSaveResult.Validation(validationError);

        // Semua pembuatan invoice, header, detail, dan mutasi stok berada dalam
        // satu transaksi database. Invoice client tidak pernah dipercaya.
        await using var transaction = await _db.Database.BeginTransactionAsync(
            System.Data.IsolationLevel.Serializable);
        var committed = false;
        var invoice = string.Empty;
        try
        {
            invoice = await GenerateInvoiceAsync(request.TglJual);
            var header = new nota_retail
            {
                invoice = invoice, tgl_jual = request.TglJual, user_id = request.UserId,
                id_customer = string.IsNullOrWhiteSpace(request.IdCustomer) ? "RETAIL" : request.IdCustomer.Trim(),
                kode_sales = string.IsNullOrWhiteSpace(request.KodeSales) ? "COBA" : request.KodeSales.Trim(),
                total_nota = request.TotalNota, diskon_nota = request.DiskonNota, total_grand = request.TotalGrand,
                total_hpp = request.TotalHpp, bayar = request.Bayar, jenis_tran = request.JenisTran,
                jenis_bayar = request.JenisBayar?.ToString(System.Globalization.CultureInfo.InvariantCulture), status_lunas = request.StatusLunas, status_data = request.StatusData
            };
            _db.nota_retail.Add(header);

            AddDetails(invoice, request.Details);

            var codes = request.Details
                .Where(d => !string.IsNullOrWhiteSpace(d.KodeBrg))
                .Select(d => d.KodeBrg.Trim())
                .Distinct()
                .ToList();
            var currentStok = await LoadCurrentStokAsync(codes);
            var running = new Dictionary<string, decimal>();
            foreach (var code in codes)
            {
                running[code] = await GetRunningStokAsync(code, currentStok.GetValueOrDefault(code), request.TglJual);
            }
            // Flush dulu supaya baris stokawal tersimpan sebelum baris mutasi penjualan.
            await _db.SaveChangesAsync();

            foreach (var item in request.Details)
            {
                if (string.IsNullOrWhiteSpace(item.KodeBrg)) continue;
                var code = item.KodeBrg.Trim();
                var qty = PenjualanValidator.QtyKeluar(item.Qty.GetValueOrDefault(), item.IsiSatuan);
                if (qty == 0) continue;

                running[code] = running.GetValueOrDefault(code) - qty;
                _db.kartustok.Add(new kartustok
                {
                    tgl = request.TglJual, noreferensi = invoice, kode_brg = code,
                    masuk = 0, keluar = qty, sisa_stok = running[code]
                });
                await _db.Database.ExecuteSqlInterpolatedAsync(
                    $"UPDATE rapi_brg SET stok = COALESCE(stok, 0) - {qty} WHERE kode_brg = {code}");
            }

            await _db.SaveChangesAsync();
            await transaction.CommitAsync();
            committed = true;

            _logger.LogInformation(
                "Penjualan dibuat: {Invoice}, item={ItemCount}, total={Total}",
                invoice, request.Details.Count, request.TotalGrand);

            var saved = await GetByInvoiceAsync(invoice);
            return PenjualanSaveResult.Ok(saved);
        }
        catch (Exception ex)
        {
            if (!committed)
                await transaction.RollbackAsync();
            _logger.LogError(ex, "Gagal menyimpan penjualan {Invoice}", invoice);
            return PenjualanSaveResult.Failed("Gagal menyimpan transaksi penjualan.");
        }
    }

    public async Task<PenjualanSaveResult> UpdateAsync(string invoice, CreatePenjualanRequest request)
    {
        var key = invoice?.Trim() ?? string.Empty;
        if (key.Length == 0)
            return PenjualanSaveResult.Validation("Invoice wajib diisi.");

        var validationError = PenjualanValidator.Validate(request);
        if (validationError != null)
            return PenjualanSaveResult.Validation(validationError);

        var header = await _db.nota_retail.FirstOrDefaultAsync(n => n.invoice == key);
        if (header == null)
            return PenjualanSaveResult.NotFound($"Transaksi dengan invoice '{key}' tidak ditemukan.");

        var oldDetails = await _db.nota_detail.Where(d => d.invoice == key).ToListAsync();

        // Qty keluar (satuan terkecil) per barang sebelum dan sesudah edit -> selisih stok.
        var oldQty = SumQtyKeluar(oldDetails);
        var newQty = request.Details
            .Where(d => !string.IsNullOrWhiteSpace(d.KodeBrg))
            .GroupBy(d => d.KodeBrg.Trim())
            .ToDictionary(g => g.Key, g => g.Sum(d => PenjualanValidator.QtyKeluar(d.Qty.GetValueOrDefault(), d.IsiSatuan)));
        var allCodes = oldQty.Keys.Union(newQty.Keys).ToList();

        var currentStok = await LoadCurrentStokAsync(allCodes);
        foreach (var code in allCodes)
        {
            var diff = newQty.GetValueOrDefault(code) - oldQty.GetValueOrDefault(code);
            if (diff > 0 && currentStok.GetValueOrDefault(code) - diff < 0)
            {
                return PenjualanSaveResult.Validation(
                    $"Stok barang '{code}' tidak cukup untuk penambahan qty penjualan ini. " +
                    $"Stok saat ini {currentStok.GetValueOrDefault(code):#,##0.##}, perlu dikurangi {diff:#,##0.##}.");
            }
        }

        await using var transaction = await _db.Database.BeginTransactionAsync();
        try
        {
            var running = new Dictionary<string, decimal>();
            foreach (var code in allCodes)
            {
                running[code] = await GetRunningStokAsync(code, currentStok.GetValueOrDefault(code), request.TglJual);
            }
            // Flush dulu supaya baris stokawal tersimpan sebelum baris mutasi penjualan.
            await _db.SaveChangesAsync();

            foreach (var code in allCodes)
            {
                var diff = newQty.GetValueOrDefault(code) - oldQty.GetValueOrDefault(code);
                if (diff == 0) continue;

                running[code] = running.GetValueOrDefault(code) - diff;
                _db.kartustok.Add(new kartustok
                {
                    tgl = request.TglJual,
                    noreferensi = key,
                    kode_brg = code,
                    masuk = diff < 0 ? -diff : 0,
                    keluar = diff > 0 ? diff : 0,
                    sisa_stok = running[code]
                });

                await _db.Database.ExecuteSqlInterpolatedAsync(
                    $"UPDATE rapi_brg SET stok = COALESCE(stok, 0) - {diff} WHERE kode_brg = {code}");
            }

            header.tgl_jual = request.TglJual;
            if (!string.IsNullOrWhiteSpace(request.UserId))
                header.user_id = request.UserId.Trim();
            header.id_customer = string.IsNullOrWhiteSpace(request.IdCustomer) ? "RETAIL" : request.IdCustomer.Trim();
            header.kode_sales = string.IsNullOrWhiteSpace(request.KodeSales) ? "COBA" : request.KodeSales.Trim();
            header.total_nota = request.TotalNota;
            header.diskon_nota = request.DiskonNota;
            header.total_grand = request.TotalGrand;
            header.total_hpp = request.TotalHpp;
            header.bayar = request.Bayar;
            header.jenis_tran = request.JenisTran;
            header.jenis_bayar = request.JenisBayar?.ToString(System.Globalization.CultureInfo.InvariantCulture);
            header.status_lunas = request.StatusLunas;
            header.status_data = request.StatusData;

            _db.nota_detail.RemoveRange(oldDetails);
            await _db.SaveChangesAsync();

            AddDetails(key, request.Details);

            await _db.SaveChangesAsync();
            await transaction.CommitAsync();

            _logger.LogInformation(
                "Penjualan diubah: {Invoice}, item={ItemCount}, total={Total}",
                key, request.Details.Count, request.TotalGrand);

            var saved = await GetByInvoiceAsync(key);
            return PenjualanSaveResult.Ok(saved);
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync();
            _logger.LogError(ex, "Gagal mengubah penjualan {Invoice}", key);
            return PenjualanSaveResult.Failed("Gagal mengubah transaksi penjualan.");
        }
    }

    private async Task<string> GenerateInvoiceAsync(DateTime tglJual)
    {
        var prefix = tglJual.ToString("yyyyMMdd");
        var maxInvoice = await _db.nota_retail
            .Where(n => n.invoice.StartsWith(prefix))
            .OrderByDescending(n => n.invoice)
            .Select(n => n.invoice)
            .FirstOrDefaultAsync();

        var next = 1;
        if (!string.IsNullOrEmpty(maxInvoice) && maxInvoice.Length > prefix.Length &&
            int.TryParse(maxInvoice[prefix.Length..], out var last))
            next = last + 1;

        return prefix + next.ToString("D5");
    }

    private void AddDetails(string invoice, IEnumerable<CreatePenjualanDetailRequest> details)
    {
        short urut = 1;
        foreach (var item in details)
        {
            _db.nota_detail.Add(new nota_detail
            {
                invoice = invoice, nourut = urut++, kodebrg = item.KodeBrg?.Trim(), qty = item.Qty,
                satuan = item.Satuan?.Trim(), isi_satuan = item.IsiSatuan, harga = item.Harga,
                jumlah = item.Jumlah, hpp = item.Hpp, coli = item.Coli,
                catatan_sj = item.CatatanSj?.Trim()
            });
        }
    }

    private Task<Dictionary<string, decimal>> LoadCurrentStokAsync(List<string> codes) =>
        _db.rapi_brg.AsNoTracking()
            .Where(b => codes.Contains(b.kode_brg))
            .ToDictionaryAsync(b => b.kode_brg, b => (decimal)(b.stok ?? 0));

    private static Dictionary<string, decimal> SumQtyKeluar(IEnumerable<nota_detail> details) =>
        details
            .Where(d => !string.IsNullOrWhiteSpace(d.kodebrg))
            .GroupBy(d => d.kodebrg!)
            .ToDictionary(
                g => g.Key,
                g => g.Sum(d => PenjualanValidator.QtyKeluar(d.qty ?? 0, d.isi_satuan)));

    /// <summary>
    /// Saldo terakhir kartu stok untuk satu barang. Bila barang belum punya
    /// kartu stok sama sekali, dibuat baris stok awal {yyyy}-stokawal.
    /// </summary>
    private async Task<decimal> GetRunningStokAsync(string code, decimal fallbackStok, DateTime tgl)
    {
        var last = await _db.kartustok
            .Where(k => k.kode_brg == code)
            .OrderByDescending(k => k.Id)
            .Select(k => (decimal?)k.sisa_stok)
            .FirstOrDefaultAsync();
        if (last.HasValue)
            return last.Value;

        var hasKartu = await _db.kartustok.AnyAsync(k => k.kode_brg == code);
        if (!hasKartu)
        {
            _db.kartustok.Add(new kartustok
            {
                tgl = tgl,
                noreferensi = $"{tgl:yyyy}-stokawal",
                kode_brg = code,
                masuk = 0,
                keluar = 0,
                sisa_stok = fallbackStok
            });
        }

        return fallbackStok;
    }

    private static PenjualanResult Map(nota_retail h, IEnumerable<nota_detail> rows) => new()
    {
        Invoice = h.invoice, TglJual = h.tgl_jual, UserId = h.user_id ?? string.Empty, IdCustomer = h.id_customer ?? string.Empty,
        KodeSales = h.kode_sales ?? string.Empty, TotalNota = h.total_nota, DiskonNota = h.diskon_nota, TotalGrand = h.total_grand,
        TotalHpp = h.total_hpp, Bayar = h.bayar, JenisTran = h.jenis_tran,
        JenisBayar = int.TryParse(h.jenis_bayar, out var jenisBayar) ? jenisBayar : null,
        StatusLunas = h.status_lunas, StatusData = h.status_data,
        Details = rows.Select(d => new PenjualanDetailDto { Id = d.id, NoUrut = d.nourut, KodeBrg = d.kodebrg ?? string.Empty, Qty = d.qty, Satuan = d.satuan ?? string.Empty, IsiSatuan = d.isi_satuan, Harga = d.harga, Jumlah = d.jumlah, Hpp = d.hpp, Coli = d.coli, CatatanSj = d.catatan_sj ?? string.Empty }).ToList()
    };
}
