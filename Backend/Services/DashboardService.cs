using Backend.Models;
using JayaSakti.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Backend.Services;

/// <summary>
/// Implementasi ringkasan dashboard dari tabel nota_retail, nota_detail,
/// rapi_brg, dan jenis_bayar. Hanya nota aktif (status_data = 1) yang dihitung.
/// </summary>
public class DashboardService : IDashboardService
{
    /// <summary>Batas stok menipis (tabel rapi_brg belum punya kolom stok minimum).</summary>
    public const double LowStockThreshold = 10;

    /// <summary>Stok &lt;= nilai ini ditandai kritis (merah).</summary>
    public const double CriticalStockThreshold = 5;

    private const int TrendDays = 7;
    private const int TopProductCount = 5;
    private const int RecentTransactionCount = 4;
    private const int LowStockListCount = 4;
    private static readonly sbyte ActiveStatusData = 1;

    private static readonly string[] DayLabels = ["Min", "Sen", "Sel", "Rab", "Kam", "Jum", "Sab"];

    private readonly rapi_dbContext _db;
    private readonly ILogger<DashboardService> _logger;

    public DashboardService(rapi_dbContext db, ILogger<DashboardService> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task<DashboardSummary> GetSummaryAsync()
    {
        var today = DateTime.Today;
        var tomorrow = today.AddDays(1);
        var yesterday = today.AddDays(-1);
        var trendStart = today.AddDays(-(TrendDays - 1));

        // Header nota selama 7 hari terakhir (termasuk hari ini) dipakai untuk
        // KPI hari ini/kemarin, tren harian, dan omzet per metode bayar.
        var headers = await _db.nota_retail.AsNoTracking()
            .Where(n => n.status_data == ActiveStatusData
                && n.tgl_jual >= trendStart && n.tgl_jual < tomorrow)
            .Select(n => new NotaHeaderRow
            {
                Invoice = n.invoice,
                TglJual = n.tgl_jual,
                TotalGrand = n.total_grand ?? 0m,
                TotalHpp = n.total_hpp ?? 0m,
                JenisBayar = n.jenis_bayar
            })
            .ToListAsync();

        var todayRows = headers.Where(n => n.TglJual >= today).ToList();
        var yesterdayRows = headers.Where(n => n.TglJual >= yesterday && n.TglJual < today).ToList();

        var summary = new DashboardSummary
        {
            TodaySales = todayRows.Sum(n => n.TotalGrand),
            YesterdaySales = yesterdayRows.Sum(n => n.TotalGrand),
            TodayGrossProfit = todayRows.Sum(n => n.TotalGrand - n.TotalHpp),
            YesterdayGrossProfit = yesterdayRows.Sum(n => n.TotalGrand - n.TotalHpp),
            TodayTransactions = todayRows.Count,
            YesterdayTransactions = yesterdayRows.Count
        };

        // Tren penjualan 7 hari (termasuk hari ini), urut terlama -> hari ini.
        for (var i = 0; i < TrendDays; i++)
        {
            var date = trendStart.AddDays(i);
            var next = date.AddDays(1);
            summary.SalesTrend.Add(new DashboardSalesPoint
            {
                Date = date,
                Label = DayLabels[(int)date.DayOfWeek],
                Total = headers.Where(n => n.TglJual >= date && n.TglJual < next).Sum(n => n.TotalGrand)
            });
        }

        summary.PaymentMethods = await BuildPaymentMethodsAsync(headers);
        summary.TopProducts = await BuildTopProductsAsync(headers.Select(h => h.Invoice).ToList());
        summary.RecentTransactions = await BuildRecentTransactionsAsync();
        await FillLowStockAsync(summary);

        _logger.LogDebug(
            "Dashboard: hari ini {TodaySales} ({TodayTx} nota), stok menipis {LowStock} produk",
            summary.TodaySales, summary.TodayTransactions, summary.LowStockCount);

        return summary;
    }

    private async Task<List<DashboardPaymentItem>> BuildPaymentMethodsAsync(List<NotaHeaderRow> headers)
    {
        var groups = headers
            .GroupBy(n => n.JenisBayar)
            .Select(g => new
            {
                JenisBayar = g.Key,
                Total = g.Sum(x => x.TotalGrand),
                JumlahNota = g.Count()
            })
            .ToList();

        if (groups.Count == 0)
            return [];

        var ids = groups
            .Select(g => int.TryParse(g.JenisBayar, out var id) ? id : (int?)null)
            .Where(id => id.HasValue)
            .Select(id => id!.Value)
            .Distinct()
            .ToList();

        var names = await _db.jenis_bayar.AsNoTracking()
            .Where(j => ids.Contains(j.id))
            .ToDictionaryAsync(j => j.id, j => j.name);

        var grandTotal = groups.Sum(g => g.Total);

        return groups
            .Select(g =>
            {
                var id = int.TryParse(g.JenisBayar, out var parsed) ? parsed : (int?)null;
                var nama = id.HasValue && names.TryGetValue(id.Value, out var name) && !string.IsNullOrWhiteSpace(name)
                    ? name
                    : "Lainnya";
                return new DashboardPaymentItem
                {
                    Nama = nama,
                    Total = g.Total,
                    JumlahNota = g.JumlahNota,
                    Percent = grandTotal > 0 ? (double)(g.Total / grandTotal * 100m) : 0
                };
            })
            .OrderByDescending(p => p.Total)
            .ToList();
    }

    private async Task<List<DashboardTopProduct>> BuildTopProductsAsync(List<string> invoices)
    {
        if (invoices.Count == 0)
            return [];

        var details = await _db.nota_detail.AsNoTracking()
            .Where(d => invoices.Contains(d.invoice))
            .Select(d => new { d.kodebrg, d.qty, d.jumlah })
            .ToListAsync();

        var top = details
            .Where(d => !string.IsNullOrWhiteSpace(d.kodebrg))
            .GroupBy(d => d.kodebrg.Trim())
            .Select(g => new
            {
                KodeBrg = g.Key,
                Qty = g.Sum(x => x.qty ?? 0),
                Total = g.Sum(x => x.jumlah ?? 0m)
            })
            .OrderByDescending(x => x.Qty)
            .ThenBy(x => x.KodeBrg)
            .Take(TopProductCount)
            .ToList();

        if (top.Count == 0)
            return [];

        var codes = top.Select(t => t.KodeBrg).ToList();
        var names = await _db.rapi_brg.AsNoTracking()
            .Where(b => codes.Contains(b.kode_brg))
            .ToDictionaryAsync(b => b.kode_brg, b => b.nama_brg);

        return top
            .Select(t => new DashboardTopProduct
            {
                KodeBrg = t.KodeBrg,
                Nama = names.TryGetValue(t.KodeBrg, out var nama) && !string.IsNullOrWhiteSpace(nama)
                    ? nama
                    : t.KodeBrg,
                Qty = t.Qty,
                Total = t.Total
            })
            .ToList();
    }

    private async Task<List<DashboardRecentTransaction>> BuildRecentTransactionsAsync()
    {
        var rows = await _db.nota_retail.AsNoTracking()
            .Where(n => n.status_data == ActiveStatusData)
            .OrderByDescending(n => n.tgl_jual)
            .ThenByDescending(n => n.invoice)
            .Take(RecentTransactionCount)
            .Select(n => new NotaHeaderRow
            {
                Invoice = n.invoice,
                TglJual = n.tgl_jual,
                TotalGrand = n.total_grand ?? 0m,
                UserId = n.user_id,
                StatusLunas = n.status_lunas
            })
            .ToListAsync();

        return rows
            .Select(n => new DashboardRecentTransaction
            {
                Invoice = n.Invoice ?? string.Empty,
                TglJual = n.TglJual,
                UserId = n.UserId ?? string.Empty,
                Total = n.TotalGrand,
                Paid = n.StatusLunas == 1
            })
            .ToList();
    }

    private async Task FillLowStockAsync(DashboardSummary summary)
    {
        var query = _db.rapi_brg.AsNoTracking()
            .Where(b => b.stok != null && b.stok <= LowStockThreshold);

        summary.LowStockCount = await query.CountAsync();
        summary.LowStockMinimum = LowStockThreshold;

        var rows = await query
            .OrderBy(b => b.stok)
            .ThenBy(b => b.nama_brg)
            .Take(LowStockListCount)
            .Select(b => new { b.kode_brg, b.nama_brg, b.stok })
            .ToListAsync();

        summary.LowStockItems = rows
            .Select(b =>
            {
                var stok = b.stok ?? 0;
                return new DashboardLowStockItem
                {
                    KodeBrg = b.kode_brg ?? string.Empty,
                    Nama = string.IsNullOrWhiteSpace(b.nama_brg) ? b.kode_brg ?? string.Empty : b.nama_brg,
                    Stok = stok,
                    Minimum = LowStockThreshold,
                    Critical = stok <= CriticalStockThreshold
                };
            })
            .ToList();
    }

    /// <summary>Proyeksi ringkas header nota untuk agregasi di memori.</summary>
    private sealed class NotaHeaderRow
    {
        public string Invoice { get; init; } = string.Empty;
        public DateTime TglJual { get; init; }
        public decimal TotalGrand { get; init; }
        public decimal TotalHpp { get; init; }
        public string? JenisBayar { get; init; }
        public string? UserId { get; init; }
        public sbyte? StatusLunas { get; init; }
    }
}
