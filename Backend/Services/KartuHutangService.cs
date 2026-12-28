using Backend.Models;
using JayaSakti.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Backend.Services;

/// <summary>
/// Implementasi pelunasan hutang pembelian pada tabel tb_kartuhutang +
/// tb_kartuhutang_detail. Pembayaran bisa penuh (pelunasan) atau sebagian
/// (cicilan) per nota.
/// </summary>
public class KartuHutangService : IKartuHutangService
{
    private readonly rapi_dbContext _db;
    private readonly ILogger<KartuHutangService> _logger;

    public KartuHutangService(rapi_dbContext db, ILogger<KartuHutangService> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task<PagedResult<KartuHutangDto>> BrowseAsync(string? search, int page, int pageSize)
    {
        if (page < 1) page = 1;
        if (pageSize < 1) pageSize = 20;
        if (pageSize > 200) pageSize = 200;

        var keyword = search?.Trim() ?? string.Empty;
        var query = _db.tb_kartuhutang.AsNoTracking();

        if (keyword.Length > 0)
        {
            query = query.Where(h =>
                h.no_bukti.Contains(keyword) ||
                h.kode_supplier.Contains(keyword) ||
                h.keterangan.Contains(keyword) ||
                h.pembayaran_dengan.Contains(keyword));
        }

        var totalCount = await query.CountAsync();

        var headers = await query
            .OrderByDescending(h => h.tgl_pelunasan).ThenByDescending(h => h.no_bukti)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        var supplierCodes = headers
            .Select(h => h.kode_supplier)
            .Where(c => !string.IsNullOrWhiteSpace(c))
            .Distinct()
            .ToList();
        var supplierNames = supplierCodes.Count == 0
            ? new Dictionary<string, string>()
            : await _db.rapi_supplier.AsNoTracking()
                .Where(s => supplierCodes.Contains(s.id_supplier))
                .ToDictionaryAsync(s => s.id_supplier, s => s.supplier ?? string.Empty);

        return new PagedResult<KartuHutangDto>
        {
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount,
            Items = headers.Select(h => MapToDto(h, supplierNames, details: null)).ToList()
        };
    }

    public async Task<KartuHutangDto?> GetByNoBuktiAsync(string noBukti)
    {
        var key = noBukti?.Trim() ?? string.Empty;
        if (key.Length == 0) return null;

        var header = await _db.tb_kartuhutang.AsNoTracking()
            .FirstOrDefaultAsync(h => h.no_bukti == key);
        if (header == null) return null;

        var details = await _db.tb_kartuhutang_detail.AsNoTracking()
            .Where(d => d.no_bukti == key)
            .OrderBy(d => d.urut)
            .ToListAsync();

        var supplierNames = new Dictionary<string, string>();
        if (!string.IsNullOrWhiteSpace(header.kode_supplier))
        {
            var sup = await _db.rapi_supplier.AsNoTracking()
                .Where(s => s.id_supplier == header.kode_supplier)
                .Select(s => s.supplier)
                .FirstOrDefaultAsync();
            if (!string.IsNullOrWhiteSpace(sup))
                supplierNames[header.kode_supplier] = sup!;
        }

        return MapToDto(header, supplierNames, details);
    }

    public async Task<List<NotaHutangDto>> GetNotaBelumLunasAsync(string kodeSupplier)
    {
        var supplier = kodeSupplier?.Trim() ?? string.Empty;
        if (supplier.Length == 0) return [];

        return await _db.tb_beli.AsNoTracking()
            .Where(b => b.kd_supplier == supplier && b.sisa_hutang != null && b.sisa_hutang > 0)
            .OrderBy(b => b.tgl).ThenBy(b => b.no_tran)
            .Select(b => new NotaHutangDto
            {
                NoTran = b.no_tran,
                Tgl = b.tgl,
                NoBukti = b.no_bukti ?? string.Empty,
                TotalBeli = b.total_beli,
                SudahBayar = b.sudah_bayar,
                Retur = b.retur,
                SisaHutang = b.sisa_hutang,
                TglJatuhTempo = b.tgl_jatuhtempo
            })
            .ToListAsync();
    }

    public async Task<KartuHutangSaveResult> CreateAsync(CreateKartuHutangRequest request)
    {
        var kodeSupplier = request.KodeSupplier?.Trim() ?? string.Empty;
        if (kodeSupplier.Length == 0)
            return KartuHutangSaveResult.Validation("Supplier wajib dipilih.");

        var items = (request.Details ?? [])
            .Select(d => new { NoNota = d.NoNota?.Trim() ?? string.Empty, Bayar = Math.Round(d.Bayar, 2) })
            .Where(d => d.Bayar > 0 || d.NoNota.Length > 0)
            .ToList();

        // Abaikan baris nota tanpa nominal bayar.
        items = items.Where(d => d.Bayar > 0).ToList();
        if (items.Count == 0)
            return KartuHutangSaveResult.Validation("Minimal satu nota harus diisi nominal bayar lebih dari 0.");

        if (items.Any(d => d.NoNota.Length == 0))
            return KartuHutangSaveResult.Validation("Nomor nota wajib diisi.");

        var duplicate = items.GroupBy(d => d.NoNota).FirstOrDefault(g => g.Count() > 1);
        if (duplicate != null)
            return KartuHutangSaveResult.Validation($"Nota '{duplicate.Key}' dipilih lebih dari satu kali.");

        var nos = items.Select(d => d.NoNota).ToList();
        var notabolis = await _db.tb_beli
            .Where(b => nos.Contains(b.no_tran))
            .ToListAsync();

        var paidRows = new List<(tb_beli Nota, decimal Bayar, decimal SudahBayarBaru, decimal SisaBaru, decimal TotalNota)>();
        foreach (var item in items)
        {
            var nota = notabolis.FirstOrDefault(b => b.no_tran == item.NoNota);
            if (nota == null)
                return KartuHutangSaveResult.Validation($"Nota '{item.NoNota}' tidak ditemukan.");

            if (!string.Equals(nota.kd_supplier ?? string.Empty, kodeSupplier, StringComparison.OrdinalIgnoreCase))
                return KartuHutangSaveResult.Validation($"Nota '{item.NoNota}' bukan milik supplier yang dipilih.");

            var sisa = nota.sisa_hutang ?? 0;
            if (sisa <= 0)
                return KartuHutangSaveResult.Validation($"Nota '{item.NoNota}' sudah lunas.");

            if (item.Bayar > sisa)
                return KartuHutangSaveResult.Validation(
                    $"Bayar untuk nota '{item.NoNota}' melebihi sisa hutang.");

            var sudahBayarBaru = Math.Round((nota.sudah_bayar ?? 0) + item.Bayar, 2);
            var sisaBaru = Math.Round(sisa - item.Bayar, 2);
            if (sisaBaru < 0) sisaBaru = 0;

            paidRows.Add((nota, item.Bayar, sudahBayarBaru, sisaBaru, nota.total_beli ?? 0));
        }

        var tglPelunasan = request.TglPelunasan ?? DateTime.Now;
        var tglPosting = DateTime.Now;
        var keterangan = request.Keterangan?.Trim() ?? string.Empty;
        if (keterangan.Length == 0) keterangan = "-";
        if (keterangan.Length > 50) keterangan = keterangan[..50];

        var pembayaranDengan = request.PembayaranDengan?.Trim() ?? string.Empty;
        if (pembayaranDengan.Length == 0) pembayaranDengan = "0";
        if (pembayaranDengan.Length > 255) pembayaranDengan = pembayaranDengan[..255];

        var totalNotaPelunasan = paidRows.Sum(r => r.SudahBayarBaru);
        var totalPelunasan = paidRows.Sum(r => r.Bayar);

        var noBukti = await GenerateNoBuktiAsync(tglPelunasan, kodeSupplier);

        await using var transaction = await _db.Database.BeginTransactionAsync();

        try
        {
            var header = new tb_kartuhutang
            {
                no_bukti = noBukti,
                tgl_pelunasan = tglPelunasan,
                tgl_posting = tglPosting,
                keterangan = keterangan,
                pembayaran_dengan = pembayaranDengan,
                kode_supplier = kodeSupplier,
                total_nota_pelunasan = totalNotaPelunasan,
                total_retur = 0,
                total_potongan = 0,
                total_potongan_percent = 0,
                pembulatan = 0,
                total_pelunasan = totalPelunasan
            };
            _db.tb_kartuhutang.Add(header);

            short urut = 1;
            foreach (var row in paidRows)
            {
                _db.tb_kartuhutang_detail.Add(new tb_kartuhutang_detail
                {
                    urut = urut++,
                    no_bukti = noBukti,
                    no_nota = row.Nota.no_tran,
                    total_nota = row.TotalNota,
                    sudah_bayar = row.SudahBayarBaru,
                    sisa_bayar = row.SisaBaru
                });

                row.Nota.sudah_bayar = row.SudahBayarBaru;
                row.Nota.sisa_hutang = row.SisaBaru;
            }

            await _db.SaveChangesAsync();
            await transaction.CommitAsync();

            _logger.LogInformation(
                "Kartu hutang dibuat: {NoBukti}, supplier={Supplier}, nota={NotaCount}, bayar={Total}",
                noBukti, kodeSupplier, paidRows.Count, totalPelunasan);

            var saved = await GetByNoBuktiAsync(noBukti);
            return KartuHutangSaveResult.Ok(saved);
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync();
            _logger.LogError(ex, "Gagal menyimpan kartu hutang untuk supplier {Supplier}", kodeSupplier);
            return KartuHutangSaveResult.Failed("Gagal menyimpan pembayaran.");
        }
    }

    /// <summary>
    /// Nomor bukti pelunasan mengikuti pola data lama: yyyy-PL{kode_supplier}{urut 4 digit},
    /// contoh 2026-PL001710001. Urutan dihitung per tahun + supplier.
    /// </summary>
    private async Task<string> GenerateNoBuktiAsync(DateTime tgl, string kodeSupplier)
    {
        var prefix = $"{tgl:yyyy}-PL{kodeSupplier}";
        var existing = await _db.tb_kartuhutang.AsNoTracking()
            .Where(h => h.no_bukti.StartsWith(prefix))
            .Select(h => h.no_bukti)
            .ToListAsync();

        var maxUrut = 0;
        foreach (var no in existing)
        {
            if (no.Length <= prefix.Length) continue;
            if (int.TryParse(no[prefix.Length..], out var urut) && urut > maxUrut)
                maxUrut = urut;
        }

        return prefix + (maxUrut + 1).ToString("D4");
    }

    private static KartuHutangDto MapToDto(
        tb_kartuhutang h,
        IReadOnlyDictionary<string, string> supplierNames,
        IEnumerable<tb_kartuhutang_detail>? details) => new()
    {
        NoBukti = h.no_bukti,
        TglPelunasan = h.tgl_pelunasan,
        TglPosting = h.tgl_posting,
        Keterangan = h.keterangan ?? string.Empty,
        PembayaranDengan = h.pembayaran_dengan ?? string.Empty,
        KodeSupplier = h.kode_supplier ?? string.Empty,
        NamaSupplier = supplierNames.TryGetValue(h.kode_supplier ?? string.Empty, out var sup)
            ? sup
            : string.Empty,
        TotalNotaPelunasan = h.total_nota_pelunasan,
        TotalRetur = h.total_retur,
        TotalPotongan = h.total_potongan,
        TotalPotonganPercent = h.total_potongan_percent,
        Pembulatan = h.pembulatan,
        TotalPelunasan = h.total_pelunasan,
        Details = details?.Select(d => new KartuHutangDetailDto
        {
            Urut = d.urut,
            NoBukti = d.no_bukti,
            NoNota = d.no_nota ?? string.Empty,
            TotalNota = d.total_nota,
            SudahBayar = d.sudah_bayar,
            SisaBayar = d.sisa_bayar
        }).ToList() ?? new()
    };
}
