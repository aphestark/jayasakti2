using JayaSakti.Contracts;
using Backend.Models;
using Microsoft.EntityFrameworkCore;

namespace Backend.Services;

/// <summary>
/// Implementasi service transaksi penjualan dengan Entity Framework
/// </summary>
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
        if (page < 1) page = 1;
        if (pageSize < 1) pageSize = 20;
        if (pageSize > 200) pageSize = 200;

        _logger.LogInformation("Browsing penjualan page={Page}, pageSize={PageSize}", page, pageSize);

        var baseQuery = _db.rapi_notag
            .OrderByDescending(n => n.tgl_jual)
            .AsNoTracking();

        var totalCount = await baseQuery.CountAsync();

        var items = await baseQuery
            .Include(n => n.rapi_notag_detail)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(n => new PenjualanResult
            {
                Invoice = n.invoice,
                TglJual = n.tgl_jual,
                TglJatuhTempo = n.tgljatuhtempo,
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
                TglBayar = n.tgl_bayar,
                Details = n.rapi_notag_detail.Select(d => new PenjualanDetailDto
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

        _logger.LogInformation("Browsing penjualan returned {Count} items (total: {TotalCount})", items.Count, totalCount);

        return new PagedResult<PenjualanResult>
        {
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount,
            Items = items
        };
    }

    public async Task<PenjualanResult?> GetByInvoiceAsync(string invoice)
    {
        _logger.LogInformation("Getting penjualan by invoice: {Invoice}", invoice);

        if (string.IsNullOrWhiteSpace(invoice))
        {
            _logger.LogWarning("Invoice is empty");
            return null;
        }

        var result = await _db.rapi_notag
            .Include(n => n.rapi_notag_detail)
            .AsNoTracking()
            .Where(n => n.invoice == invoice)
            .Select(n => new PenjualanResult
            {
                Invoice = n.invoice,
                TglJual = n.tgl_jual,
                TglJatuhTempo = n.tgljatuhtempo,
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
                TglBayar = n.tgl_bayar,
                Details = n.rapi_notag_detail.Select(d => new PenjualanDetailDto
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
            _logger.LogWarning("Penjualan with invoice {Invoice} not found", invoice);
        else
            _logger.LogInformation("Found penjualan: {Invoice}", invoice);

        return result;
    }

    public async Task<PenjualanResult> CreateAsync(CreatePenjualanRequest request)
    {
        _logger.LogInformation("Creating penjualan: {Invoice}", request.Invoice);

        // Map header
        var header = new rapi_notag
        {
            invoice = request.Invoice,
            tgl_jual = request.TglJual,
            tgljatuhtempo = request.TglJatuhTempo,
            user_id = request.UserId,
            id_customer = request.IdCustomer,
            kode_sales = request.KodeSales,
            total_nota = request.TotalNota,
            diskon_nota = request.DiskonNota,
            total_grand = request.TotalGrand,
            total_hpp = request.TotalHpp,
            bayar = request.Bayar,
            jenis_tran = request.JenisTran,
            status_lunas = request.StatusLunas,
            status_data = request.StatusData,
            tgl_bayar = request.TglBayar
        };

        // Map details with auto-numbering nourut
        short urut = 1;
        foreach (var item in request.Details)
        {
            header.rapi_notag_detail.Add(new rapi_notag_detail
            {
                invoice = request.Invoice,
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
        }

        _db.rapi_notag.Add(header);
        await _db.SaveChangesAsync();

        _logger.LogInformation("Penjualan created successfully: {Invoice} with {DetailCount} items",
            request.Invoice, header.rapi_notag_detail.Count);

        // Return the created data using the same mapping
        return await GetByInvoiceAsync(request.Invoice)
            ?? throw new InvalidOperationException($"Failed to retrieve created penjualan: {request.Invoice}");
    }
}
