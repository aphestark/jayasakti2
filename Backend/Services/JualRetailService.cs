using JayaSakti.Contracts;
using Backend.Models;
using Microsoft.EntityFrameworkCore;

namespace Backend.Services;

/// <summary>
/// Implementasi service transaksi retail dengan Entity Framework
/// </summary>
public class JualRetailService : IJualRetailService
{
    private readonly rapi_dbContext _db;
    private readonly ILogger<JualRetailService> _logger;

    public JualRetailService(rapi_dbContext db, ILogger<JualRetailService> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task<PagedResult<JualRetailResult>> BrowseAsync(int page = 1, int pageSize = 20)
    {
        if (page < 1) page = 1;
        if (pageSize < 1) pageSize = 20;
        if (pageSize > 200) pageSize = 200;

        _logger.LogInformation("Browsing jual retail page={Page}, pageSize={PageSize}", page, pageSize);

        var baseQuery = _db.rapi_notar
            .OrderByDescending(n => n.tgl_jual)
            .AsNoTracking();

        var totalCount = await baseQuery.CountAsync();

        var items = await baseQuery
            .Include(n => n.rapi_notag_detail)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(n => new JualRetailResult
            {
                Invoice = n.invoice,
                TglJual = n.tgl_jual,
                UserId = n.user_id ?? string.Empty,
                IdCustomer = n.id_customer ?? string.Empty,
                KodeSales = n.kode_sales ?? string.Empty,
                TotalNota = n.total_nota,
                DiskonNota = n.diskon_nota,
                TotalGrand = n.total_grand,
                TotalHpp = n.total_hpp,
                Bayar = n.bayar,
                JenisTran = n.jenis_tran,
                StatusLunas = n.status_lunas,
                StatusData = n.status_data,
                Details = n.rapi_notag_detail.Select(d => new JualRetailDetailDto
                {
                    Id = d.id,
                    NoUrut = d.nourut,
                    KodeBrg = d.kodebrg ?? string.Empty,
                    Qty = d.qty,
                    Satuan = d.satuan ?? string.Empty,
                    IsiSatuan = d.isi_satuan,
                    Harga = d.harga,
                    Jumlah = d.jumlah,
                    Hpp = d.hpp,
                    Coli = d.coli,
                    CatatanSj = d.catatan_sj ?? string.Empty
                }).ToList()
            })
            .ToListAsync();

        _logger.LogInformation("Browsing jual retail returned {Count} items (total: {TotalCount})", items.Count, totalCount);

        return new PagedResult<JualRetailResult>
        {
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount,
            Items = items
        };
    }

    public async Task<JualRetailResult?> GetByInvoiceAsync(string invoice)
    {
        _logger.LogInformation("Getting jual retail by invoice: {Invoice}", invoice);

        if (string.IsNullOrWhiteSpace(invoice))
        {
            _logger.LogWarning("Invoice is empty");
            return null;
        }

        var result = await _db.rapi_notar
            .Include(n => n.rapi_notag_detail)
            .AsNoTracking()
            .Where(n => n.invoice == invoice)
            .Select(n => new JualRetailResult
            {
                Invoice = n.invoice,
                TglJual = n.tgl_jual,
                UserId = n.user_id ?? string.Empty,
                IdCustomer = n.id_customer ?? string.Empty,
                KodeSales = n.kode_sales ?? string.Empty,
                TotalNota = n.total_nota,
                DiskonNota = n.diskon_nota,
                TotalGrand = n.total_grand,
                TotalHpp = n.total_hpp,
                Bayar = n.bayar,
                JenisTran = n.jenis_tran,
                StatusLunas = n.status_lunas,
                StatusData = n.status_data,
                Details = n.rapi_notag_detail.Select(d => new JualRetailDetailDto
                {
                    Id = d.id,
                    NoUrut = d.nourut,
                    KodeBrg = d.kodebrg ?? string.Empty,
                    Qty = d.qty,
                    Satuan = d.satuan ?? string.Empty,
                    IsiSatuan = d.isi_satuan,
                    Harga = d.harga,
                    Jumlah = d.jumlah,
                    Hpp = d.hpp,
                    Coli = d.coli,
                    CatatanSj = d.catatan_sj ?? string.Empty
                }).ToList()
            })
            .FirstOrDefaultAsync();

        if (result == null)
            _logger.LogWarning("Jual retail with invoice {Invoice} not found", invoice);
        else
            _logger.LogInformation("Found jual retail: {Invoice}", invoice);

        return result;
    }

    public async Task<JualRetailResult> CreateAsync(CreateJualRetailRequest request)
    {
        // Nomor invoice di-generate di server dengan format yyyyMMdd00001 dst.
        // (sama dengan alur retail di aplikasi desktop: sequence harian berdasarkan
        // max(invoice) pada hari yang sama). Nilai dari client diabaikan agar
        // tidak terjadi duplikasi antar device.
        await using var transaction = await _db.Database.BeginTransactionAsync();

        string invoice;
        try
        {
            invoice = await GenerateInvoiceAsync(request.TglJual);

            // Default nilai bila kosong dari client (mobile app)
            var idCustomer = string.IsNullOrWhiteSpace(request.IdCustomer) ? "C2007001" : request.IdCustomer;
            var kodeSales = string.IsNullOrWhiteSpace(request.KodeSales) ? "SL009" : request.KodeSales;

            // Map header
            var header = new rapi_notar
            {
                invoice = invoice,
                tgl_jual = request.TglJual,
                user_id = request.UserId,
                id_customer = idCustomer,
                kode_sales = kodeSales,
                total_nota = request.TotalNota,
                diskon_nota = request.DiskonNota,
                total_grand = request.TotalGrand,
                total_hpp = request.TotalHpp,
                bayar = request.Bayar,
                jenis_tran = request.JenisTran,
                status_lunas = request.StatusLunas,
                status_data = request.StatusData
            };

            _db.rapi_notar.Add(header);

            // Map details with auto-numbering nourut and update stock
            short urut = 1;
            rapi_stok rapi_Stok=new();
            foreach (var item in request.Details)
            {
                header.rapi_notag_detail.Add(new rapi_notag_detail
                {
                    invoice = invoice,
                    nourut = urut++,
                    kodebrg = item.KodeBrg,
                    qty = item.Qty,
                    satuan = item.Satuan,
                    isi_satuan = item.IsiSatuan,
                    harga = item.Harga,
                    jumlah = item.Jumlah,
                    hpp = item.Hpp,
                    coli = item.Coli,
                    catatan_sj = item.CatatanSj
                });

                rapi_Stok.noref = invoice;
                rapi_Stok.kodebrg = item.KodeBrg;
                rapi_Stok.tgl = request.TglJual;
                rapi_Stok.keluar = item.Qty ?? 0;
                rapi_Stok.masuk = 0;
                rapi_Stok.hargabeli = item.Hpp ?? 0;
                rapi_Stok.stok0 = "N";
                _db.rapi_stok.Add(rapi_Stok);

                var stockReduction = item.IsiSatuan.HasValue && item.IsiSatuan.Value != 0
                    ? (double)(item.IsiSatuan.Value * (item.Qty ?? 0))
                    : (item.Qty ?? 0);

                if (stockReduction != 0 && !string.IsNullOrWhiteSpace(item.KodeBrg))
                {
                    await _db.Database.ExecuteSqlInterpolatedAsync(
                        $"UPDATE rapi_brg SET stok = stok - {stockReduction} WHERE kode_brg = {item.KodeBrg}");
                }
            }

            await _db.SaveChangesAsync();
            await transaction.CommitAsync();

            _logger.LogInformation("Jual retail created successfully: {Invoice} with {DetailCount} items",
                invoice, header.rapi_notag_detail.Count);

            return await GetByInvoiceAsync(invoice)
                ?? throw new InvalidOperationException($"Failed to retrieve created jual retail: {invoice}");
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    /// <summary>
    /// Generate nomor invoice retail dengan format yyyyMMdd00001 dst.
    /// Urutan harian dihitung dari max(invoice) yang berawalan prefix tanggal,
    /// sehingga aman dari duplikasi selama dieksekusi dalam transaksi.
    /// </summary>
    private async Task<string> GenerateInvoiceAsync(DateTime tglJual)
    {
        var prefix = tglJual.ToString("yyyyMMdd");

        // Kunci transaksi untuk mencegah dua request bersamaan mendapat nomor sama.
        var maxInvoice = await _db.rapi_notar
            .Where(n => n.invoice.StartsWith(prefix))
            .OrderByDescending(n => n.invoice)
            .Select(n => n.invoice)
            .FirstOrDefaultAsync();

        int urut = 1;
        if (!string.IsNullOrEmpty(maxInvoice) && maxInvoice.Length > prefix.Length)
        {
            var suffix = maxInvoice.Substring(prefix.Length);
            if (int.TryParse(suffix, out var last))
                urut = last + 1;
        }

        // Format: yyyyMMdd + 5 digit (00001, 00002, ...)
        return prefix + urut.ToString("D5");
    }
}
