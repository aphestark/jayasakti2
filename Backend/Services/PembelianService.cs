using Backend.Models;
using JayaSakti.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Backend.Services;

/// <summary>
/// Implementasi transaksi pembelian pada tabel tb_beli + tb_detail_beli.
/// Saat simpan: stok rapi_brg bertambah dan mutasi masuk dicatat di kartustok.
/// </summary>
public class PembelianService : IPembelianService
{
    private readonly rapi_dbContext _db;
    private readonly ILogger<PembelianService> _logger;

    public PembelianService(rapi_dbContext db, ILogger<PembelianService> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task<PagedResult<PembelianDto>> BrowseAsync(string? search, int page, int pageSize)
    {
        if (page < 1) page = 1;
        if (pageSize < 1) pageSize = 20;
        if (pageSize > 200) pageSize = 200;

        var keyword = search?.Trim() ?? string.Empty;
        var query = _db.tb_beli.AsNoTracking();

        if (keyword.Length > 0)
        {
            query = query.Where(b =>
                b.no_tran.Contains(keyword) ||
                (b.kd_supplier != null && b.kd_supplier.Contains(keyword)) ||
                (b.no_bukti != null && b.no_bukti.Contains(keyword)));
        }

        var totalCount = await query.CountAsync();

        var headers = await query
            .OrderByDescending(b => b.tgl).ThenByDescending(b => b.no_tran)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        var nos = headers.Select(h => h.no_tran).ToList();
        var details = nos.Count == 0
            ? new List<tb_detail_beli>()
            : await _db.tb_detail_beli.AsNoTracking()
                .Where(d => d.no_tran != null && nos.Contains(d.no_tran))
                .OrderBy(d => d.urut)
                .ToListAsync();

        var supplierCodes = headers
            .Where(h => !string.IsNullOrWhiteSpace(h.kd_supplier))
            .Select(h => h.kd_supplier!)
            .Distinct()
            .ToList();
        var supplierNames = supplierCodes.Count == 0
            ? new Dictionary<string, string>()
            : await _db.rapi_supplier.AsNoTracking()
                .Where(s => supplierCodes.Contains(s.id_supplier))
                .ToDictionaryAsync(s => s.id_supplier, s => s.supplier ?? string.Empty);

        var kodeBrgs = details
            .Where(d => !string.IsNullOrWhiteSpace(d.kode_brg))
            .Select(d => d.kode_brg!)
            .Distinct()
            .ToList();
        var barangNames = kodeBrgs.Count == 0
            ? new Dictionary<string, string>()
            : await _db.rapi_brg.AsNoTracking()
                .Where(b => kodeBrgs.Contains(b.kode_brg))
                .ToDictionaryAsync(b => b.kode_brg, b => b.nama_brg ?? string.Empty);

        return new PagedResult<PembelianDto>
        {
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount,
            Items = headers.Select(h => MapToDto(
                h,
                details.Where(d => d.no_tran == h.no_tran),
                supplierNames,
                barangNames)).ToList()
        };
    }

    public async Task<PembelianDto?> GetByNoTranAsync(string noTran)
    {
        var key = noTran?.Trim() ?? string.Empty;
        if (key.Length == 0) return null;

        var header = await _db.tb_beli.AsNoTracking().FirstOrDefaultAsync(b => b.no_tran == key);
        if (header == null) return null;

        var details = await _db.tb_detail_beli.AsNoTracking()
            .Where(d => d.no_tran == key)
            .OrderBy(d => d.urut)
            .ToListAsync();

        var supplierNames = new Dictionary<string, string>();
        if (!string.IsNullOrWhiteSpace(header.kd_supplier))
        {
            var sup = await _db.rapi_supplier.AsNoTracking()
                .Where(s => s.id_supplier == header.kd_supplier)
                .Select(s => s.supplier)
                .FirstOrDefaultAsync();
            if (!string.IsNullOrWhiteSpace(sup))
                supplierNames[header.kd_supplier!] = sup!;
        }

        var kodeBrgs = details
            .Where(d => !string.IsNullOrWhiteSpace(d.kode_brg))
            .Select(d => d.kode_brg!)
            .Distinct()
            .ToList();
        var barangNames = kodeBrgs.Count == 0
            ? new Dictionary<string, string>()
            : await _db.rapi_brg.AsNoTracking()
                .Where(b => kodeBrgs.Contains(b.kode_brg))
                .ToDictionaryAsync(b => b.kode_brg, b => b.nama_brg ?? string.Empty);

        return MapToDto(header, details, supplierNames, barangNames);
    }

    public async Task<PembelianSaveResult> CreateAsync(CreatePembelianRequest request)
    {
        var validationError = PembelianValidator.Validate(request);
        if (validationError != null)
            return PembelianSaveResult.Validation(validationError);

        var tgl = request.Tgl ?? DateTime.Now;
        var noTran = request.NoTran?.Trim() ?? string.Empty;
        if (noTran.Length == 0)
            noTran = await GenerateNoTranAsync(tgl);

        if (await _db.tb_beli.AnyAsync(b => b.no_tran == noTran))
            return PembelianSaveResult.Conflict($"No transaksi '{noTran}' sudah ada.");

        var codes = request.Details
            .Select(d => d.KodeBrg.Trim())
            .Distinct()
            .ToList();
        var masters = await _db.rapi_brg
            .Where(b => codes.Contains(b.kode_brg))
            .ToDictionaryAsync(b => b.kode_brg);

        foreach (var code in codes)
        {
            if (!masters.ContainsKey(code))
                return PembelianSaveResult.Validation($"Kode barang '{code}' tidak ditemukan di master barang.");
        }

        var items = request.Details.Select(d => new
        {
            KodeBrg = d.KodeBrg.Trim(),
            d.Qty,
            Satuan = d.Satuan?.Trim() ?? string.Empty,
            d.IsiSatuan,
            HargaJual = d.HargaJual ?? 0,
            Potongan = d.Potongan ?? 0,
            HargaBeli = d.HargaBeli ?? 0
        }).ToList();

        var jumlah = items.Sum(i => (decimal)i.Qty * i.HargaBeli - i.Potongan);
        var potonganHargaBeli = request.PotonganHargaBeli ?? 0;
        var potonganTambahan = request.PotonganTambahan ?? 0;
        var retur = request.Retur ?? 0;
        var sudahBayar = request.SudahBayar ?? 0;
        var totalBiaya = request.TotalBiaya ?? 0;
        var ppnMasukan = request.PpnMasukan ?? 0;

        var nilaiNetto = jumlah - potonganHargaBeli - potonganTambahan;
        var totalBeli = nilaiNetto + totalBiaya + ppnMasukan;
        var sisaHutang = totalBeli - sudahBayar - retur;
        var tglJatuhTempo = request.TglJatuhTempo
            ?? (request.Top is > 0 ? DateOnly.FromDateTime(tgl.AddDays(request.Top.Value)) : null);

        await using var transaction = await _db.Database.BeginTransactionAsync();

        try
        {
            var header = new tb_beli
            {
                no_tran = noTran,
                kd_supplier = string.IsNullOrWhiteSpace(request.KdSupplier) ? null : request.KdSupplier.Trim(),
                tgl = tgl,
                no_bukti = string.IsNullOrWhiteSpace(request.NoBukti) ? null : request.NoBukti.Trim(),
                jumlah = jumlah,
                potongan_harga_beli = potonganHargaBeli,
                potongan_tambahan = potonganTambahan,
                nilai_netto = nilaiNetto,
                retur = retur,
                sudah_bayar = sudahBayar,
                sisa_hutang = sisaHutang,
                top = request.Top,
                tgl_jatuhtempo = tglJatuhTempo,
                selisih = 0,
                total_biaya = totalBiaya,
                ppn_masukan = ppnMasukan,
                total_beli = totalBeli
            };
            _db.tb_beli.Add(header);

            short urut = 1;
            foreach (var item in items)
            {
                _db.tb_detail_beli.Add(new tb_detail_beli
                {
                    no_tran = noTran,
                    urut = urut++,
                    kode_brg = item.KodeBrg,
                    qty = item.Qty,
                    satuan = item.Satuan,
                    isi_satuan = item.IsiSatuan,
                    harga_jual = item.HargaJual,
                    potongan = item.Potongan,
                    jumlah_harga_jual = (decimal)item.Qty * item.HargaJual,
                    harga_beli = item.HargaBeli,
                    jumlah_harga_beli = (decimal)item.Qty * item.HargaBeli - item.Potongan
                });
            }

            // Siapkan saldo berjalan kartu stok per barang.
            var running = new Dictionary<string, decimal>();
            foreach (var code in codes)
            {
                var stock = (decimal)(masters[code].stok ?? 0);
                running[code] = await GetRunningStokAsync(code, stock, tgl);
            }

            await _db.SaveChangesAsync();

            foreach (var item in items)
            {
                var qtyMasuk = QtyMasuk(item.Qty, item.IsiSatuan);
                if (qtyMasuk == 0) continue;

                running[item.KodeBrg] = running.GetValueOrDefault(item.KodeBrg) + qtyMasuk;

                _db.kartustok.Add(new kartustok
                {
                    tgl = tgl,
                    noreferensi = noTran,
                    kode_brg = item.KodeBrg,
                    masuk = qtyMasuk,
                    keluar = 0,
                    sisa_stok = running[item.KodeBrg]
                });

                await _db.Database.ExecuteSqlInterpolatedAsync(
                    $"UPDATE rapi_brg SET stok = COALESCE(stok, 0) + {qtyMasuk} WHERE kode_brg = {item.KodeBrg}");
            }

            await _db.SaveChangesAsync();
            await transaction.CommitAsync();

            _logger.LogInformation(
                "Pembelian dibuat: {NoTran}, supplier={Supplier}, item={ItemCount}, total={Total}",
                noTran, header.kd_supplier, items.Count, totalBeli);

            var saved = await GetByNoTranAsync(noTran);
            return PembelianSaveResult.Ok(saved);
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync();
            _logger.LogError(ex, "Gagal menyimpan pembelian {NoTran}", noTran);
            return PembelianSaveResult.Failed("Gagal menyimpan pembelian.");
        }
    }

    public async Task<PembelianSaveResult> UpdateAsync(string noTran, CreatePembelianRequest request)
    {
        var key = noTran?.Trim() ?? string.Empty;
        if (key.Length == 0)
            return PembelianSaveResult.Validation("No transaksi wajib diisi.");

        var validationError = PembelianValidator.Validate(request);
        if (validationError != null)
            return PembelianSaveResult.Validation(validationError);

        var header = await _db.tb_beli.FirstOrDefaultAsync(b => b.no_tran == key);
        if (header == null)
            return PembelianSaveResult.NotFound($"Pembelian '{key}' tidak ditemukan.");

        var oldDetails = await _db.tb_detail_beli
            .Where(d => d.no_tran == key)
            .ToListAsync();

        var codes = request.Details
            .Select(d => d.KodeBrg.Trim())
            .Distinct()
            .ToList();
        var masters = await _db.rapi_brg
            .Where(b => codes.Contains(b.kode_brg))
            .ToDictionaryAsync(b => b.kode_brg);

        foreach (var code in codes)
        {
            if (!masters.ContainsKey(code))
                return PembelianSaveResult.Validation($"Kode barang '{code}' tidak ditemukan di master barang.");
        }

        var tgl = request.Tgl ?? DateTime.Now;
        var items = request.Details.Select(d => new
        {
            KodeBrg = d.KodeBrg.Trim(),
            d.Qty,
            Satuan = d.Satuan?.Trim() ?? string.Empty,
            d.IsiSatuan,
            HargaJual = d.HargaJual ?? 0,
            Potongan = d.Potongan ?? 0,
            HargaBeli = d.HargaBeli ?? 0
        }).ToList();

        var jumlah = items.Sum(i => (decimal)i.Qty * i.HargaBeli - i.Potongan);
        var potonganHargaBeli = request.PotonganHargaBeli ?? 0;
        var potonganTambahan = request.PotonganTambahan ?? 0;
        var retur = request.Retur ?? 0;
        var sudahBayar = request.SudahBayar ?? 0;
        var totalBiaya = request.TotalBiaya ?? 0;
        var ppnMasukan = request.PpnMasukan ?? 0;

        var nilaiNetto = jumlah - potonganHargaBeli - potonganTambahan;
        var totalBeli = nilaiNetto + totalBiaya + ppnMasukan;
        var sisaHutang = totalBeli - sudahBayar - retur;
        var tglJatuhTempo = request.TglJatuhTempo
            ?? (request.Top is > 0 ? DateOnly.FromDateTime(tgl.AddDays(request.Top.Value)) : null);

        // Qty masuk per barang sebelum dan sesudah edit -> selisih stok.
        var oldQty = SumQtyMasuk(oldDetails);
        var newQty = items
            .GroupBy(i => i.KodeBrg)
            .ToDictionary(g => g.Key, g => g.Sum(i => QtyMasuk(i.Qty, i.IsiSatuan)));
        var allCodes = oldQty.Keys.Union(newQty.Keys).ToList();

        await using var transaction = await _db.Database.BeginTransactionAsync();

        try
        {
            var currentStok = await _db.rapi_brg.AsNoTracking()
                .Where(b => allCodes.Contains(b.kode_brg))
                .ToDictionaryAsync(b => b.kode_brg, b => (decimal)(b.stok ?? 0));

            foreach (var code in allCodes)
            {
                var diff = newQty.GetValueOrDefault(code) - oldQty.GetValueOrDefault(code);
                if (diff < 0 && currentStok.GetValueOrDefault(code) + diff < 0)
                {
                    return PembelianSaveResult.Validation(
                        $"Stok barang '{code}' tidak cukup untuk mengurangi pembelian ini.");
                }
            }

            foreach (var code in allCodes)
            {
                var diff = newQty.GetValueOrDefault(code) - oldQty.GetValueOrDefault(code);
                if (diff == 0) continue;

                var running = await GetRunningStokAsync(code, currentStok.GetValueOrDefault(code), tgl);
                var sisa = running + diff;

                _db.kartustok.Add(new kartustok
                {
                    tgl = tgl,
                    noreferensi = key,
                    kode_brg = code,
                    masuk = diff > 0 ? diff : 0,
                    keluar = diff < 0 ? -diff : 0,
                    sisa_stok = sisa
                });

                await _db.Database.ExecuteSqlInterpolatedAsync(
                    $"UPDATE rapi_brg SET stok = COALESCE(stok, 0) + {diff} WHERE kode_brg = {code}");
            }

            header.kd_supplier = string.IsNullOrWhiteSpace(request.KdSupplier) ? null : request.KdSupplier.Trim();
            header.tgl = tgl;
            header.no_bukti = string.IsNullOrWhiteSpace(request.NoBukti) ? null : request.NoBukti.Trim();
            header.jumlah = jumlah;
            header.potongan_harga_beli = potonganHargaBeli;
            header.potongan_tambahan = potonganTambahan;
            header.nilai_netto = nilaiNetto;
            header.retur = retur;
            header.sudah_bayar = sudahBayar;
            header.sisa_hutang = sisaHutang;
            header.top = request.Top;
            header.tgl_jatuhtempo = tglJatuhTempo;
            header.selisih = 0;
            header.total_biaya = totalBiaya;
            header.ppn_masukan = ppnMasukan;
            header.total_beli = totalBeli;

            // Hapus detail lama dulu supaya kunci (no_tran, urut) tidak bentrok.
            _db.tb_detail_beli.RemoveRange(oldDetails);
            await _db.SaveChangesAsync();

            short urut = 1;
            foreach (var item in items)
            {
                _db.tb_detail_beli.Add(new tb_detail_beli
                {
                    no_tran = key,
                    urut = urut++,
                    kode_brg = item.KodeBrg,
                    qty = item.Qty,
                    satuan = item.Satuan,
                    isi_satuan = item.IsiSatuan,
                    harga_jual = item.HargaJual,
                    potongan = item.Potongan,
                    jumlah_harga_jual = (decimal)item.Qty * item.HargaJual,
                    harga_beli = item.HargaBeli,
                    jumlah_harga_beli = (decimal)item.Qty * item.HargaBeli - item.Potongan
                });
            }

            await _db.SaveChangesAsync();
            await transaction.CommitAsync();

            _logger.LogInformation(
                "Pembelian diubah: {NoTran}, item={ItemCount}, total={Total}", key, items.Count, totalBeli);

            var saved = await GetByNoTranAsync(key);
            return PembelianSaveResult.Ok(saved);
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync();
            _logger.LogError(ex, "Gagal mengubah pembelian {NoTran}", key);
            return PembelianSaveResult.Failed("Gagal mengubah pembelian.");
        }
    }

    public async Task<PembelianSaveResult> DeleteAsync(string noTran)
    {
        var key = noTran?.Trim() ?? string.Empty;
        if (key.Length == 0)
            return PembelianSaveResult.Validation("No transaksi wajib diisi.");

        var header = await _db.tb_beli.FirstOrDefaultAsync(b => b.no_tran == key);
        if (header == null)
            return PembelianSaveResult.NotFound($"Pembelian '{key}' tidak ditemukan.");

        var details = await _db.tb_detail_beli
            .Where(d => d.no_tran == key)
            .ToListAsync();
        var oldQty = SumQtyMasuk(details);
        var codes = oldQty.Keys.ToList();

        await using var transaction = await _db.Database.BeginTransactionAsync();

        try
        {
            var currentStok = await _db.rapi_brg.AsNoTracking()
                .Where(b => codes.Contains(b.kode_brg))
                .ToDictionaryAsync(b => b.kode_brg, b => (decimal)(b.stok ?? 0));

            foreach (var code in codes)
            {
                var qty = oldQty[code];
                if (qty == 0) continue;
                if (currentStok.GetValueOrDefault(code) - qty < 0)
                {
                    return PembelianSaveResult.Validation(
                        $"Stok barang '{code}' tidak cukup untuk menghapus pembelian ini. " +
                        $"Stok saat ini {currentStok.GetValueOrDefault(code):#,##0.##}, perlu dikurangi {qty:#,##0.##}.");
                }
            }

            var tgl = DateTime.Now;
            foreach (var code in codes)
            {
                var qty = oldQty[code];
                if (qty == 0) continue;

                var running = await GetRunningStokAsync(code, currentStok.GetValueOrDefault(code), tgl);

                _db.kartustok.Add(new kartustok
                {
                    tgl = tgl,
                    noreferensi = key,
                    kode_brg = code,
                    masuk = 0,
                    keluar = qty,
                    sisa_stok = running - qty
                });

                await _db.Database.ExecuteSqlInterpolatedAsync(
                    $"UPDATE rapi_brg SET stok = COALESCE(stok, 0) - {qty} WHERE kode_brg = {code}");
            }

            _db.tb_detail_beli.RemoveRange(details);
            await _db.SaveChangesAsync();

            _db.tb_beli.Remove(header);
            await _db.SaveChangesAsync();
            await transaction.CommitAsync();

            _logger.LogInformation("Pembelian dihapus: {NoTran}, item={ItemCount}", key, details.Count);
            return PembelianSaveResult.Ok();
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync();
            _logger.LogError(ex, "Gagal menghapus pembelian {NoTran}", key);
            return PembelianSaveResult.Failed("Gagal menghapus pembelian.");
        }
    }

    /// <summary>Qty stok bertambah = qty x isi satuan (minimal 1 bila isi kosong/0).</summary>
    private static decimal QtyMasuk(double qty, double? isiSatuan)
    {
        var factor = isiSatuan.GetValueOrDefault(1);
        if (factor <= 0) factor = 1;
        return (decimal)qty * (decimal)factor;
    }

    private static Dictionary<string, decimal> SumQtyMasuk(IEnumerable<tb_detail_beli> details) =>
        details
            .Where(d => !string.IsNullOrWhiteSpace(d.kode_brg))
            .GroupBy(d => d.kode_brg!)
            .ToDictionary(
                g => g.Key,
                g => g.Sum(d => QtyMasuk(d.qty ?? 0, d.isi_satuan)));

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

    /// <summary>
    /// Generate nomor transaksi pembelian dengan format yyyyMMdd00001 dst.
    /// Urutan harian dihitung dari max(no_tran) berawalan prefix tanggal.
    /// </summary>
    private async Task<string> GenerateNoTranAsync(DateTime tgl)
    {
        var prefix = tgl.ToString("yyyyMMdd");

        var maxNo = await _db.tb_beli
            .Where(b => b.no_tran.StartsWith(prefix))
            .OrderByDescending(b => b.no_tran)
            .Select(b => b.no_tran)
            .FirstOrDefaultAsync();

        var urut = 1;
        if (!string.IsNullOrEmpty(maxNo) && maxNo.Length > prefix.Length &&
            int.TryParse(maxNo[prefix.Length..], out var last))
        {
            urut = last + 1;
        }

        return prefix + urut.ToString("D5");
    }

    private static PembelianDto MapToDto(
        tb_beli h,
        IEnumerable<tb_detail_beli> details,
        IReadOnlyDictionary<string, string> supplierNames,
        IReadOnlyDictionary<string, string> barangNames) => new()
    {
        NoTran = h.no_tran,
        KdSupplier = h.kd_supplier ?? string.Empty,
        NamaSupplier = h.kd_supplier != null && supplierNames.TryGetValue(h.kd_supplier, out var sup)
            ? sup
            : string.Empty,
        Tgl = h.tgl,
        NoBukti = h.no_bukti ?? string.Empty,
        Jumlah = h.jumlah,
        PotonganHargaBeli = h.potongan_harga_beli,
        PotonganTambahan = h.potongan_tambahan,
        NilaiNetto = h.nilai_netto,
        Retur = h.retur,
        SudahBayar = h.sudah_bayar,
        SisaHutang = h.sisa_hutang,
        Top = h.top,
        TglJatuhTempo = h.tgl_jatuhtempo,
        Selisih = h.selisih,
        TotalBiaya = h.total_biaya,
        PpnMasukan = h.ppn_masukan,
        TotalBeli = h.total_beli,
        Details = details.Select(d => new PembelianDetailDto
        {
            Urut = d.urut,
            NoTran = d.no_tran ?? string.Empty,
            KodeBrg = d.kode_brg ?? string.Empty,
            NamaBrg = d.kode_brg != null && barangNames.TryGetValue(d.kode_brg, out var nama)
                ? nama
                : string.Empty,
            Qty = d.qty,
            Satuan = d.satuan ?? string.Empty,
            IsiSatuan = d.isi_satuan,
            HargaJual = d.harga_jual,
            Potongan = d.potongan,
            JumlahHargaJual = d.jumlah_harga_jual,
            HargaBeli = d.harga_beli,
            JumlahHargaBeli = d.jumlah_harga_beli
        }).ToList()
    };
}
