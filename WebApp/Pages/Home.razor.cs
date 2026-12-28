using System.Globalization;
using JayaSakti.Contracts;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;

namespace WebApp.Pages;

public partial class Home : IDisposable
{
    [Inject] private NavigationManager Navigation { get; set; } = default!;

    private string _namaOperator = string.Empty;
    private string _areaLabel = string.Empty;
    private DashboardSummary? _summary;
    private bool _loading = true;
    private string? _error;
    private bool _disposed;

    private (double X, double Y)[] _chartPoints = [];
    private string[] _trendLabels = [];
    private decimal _axisMax = 1_000_000m;

    // Koordinat grafik tren (viewBox 720x270): area plot x 88..684, y 212..20.
    private const double ChartLeft = 88;
    private const double ChartRight = 684;
    private const double ChartBottom = 212;
    private const double ChartHeight = 192;

    protected override async Task OnInitializedAsync()
    {
        await Store.EnsureInitializedAsync();

        // Halaman ini sudah dilindungi [Authorize]; data operator dipakai
        // hanya untuk sapaan di header.
        var state = await AuthStateProvider.GetAuthenticationStateAsync();
        if (state.User.Identity?.IsAuthenticated != true)
            return;

        _namaOperator = state.User.Identity.Name ?? string.Empty;

        var areaClaim = state.User.FindFirst("areaTran")?.Value;
        _areaLabel = areaClaim switch
        {
            "1" => "Grosir",
            "2" => "Retail",
            "3" => "Semua",
            _ => string.Empty
        };

        Store.Changed += OnStoreChanged;
        await LoadAsync();
    }

    public void Dispose()
    {
        _disposed = true;
        Store.Changed -= OnStoreChanged;
    }

    private void OnStoreChanged() => InvokeAsync(StateHasChanged);

    private async Task LoadAsync()
    {
        _loading = true;
        _error = null;
        try
        {
            var result = await Api.GetSummaryAsync();
            if (_disposed) return;

            if (!result.Success || result.Data == null)
            {
                _error = result.Error ?? "Gagal memuat data dashboard.";
                _summary = null;
            }
            else
            {
                _summary = result.Data;
                BuildChart(_summary.SalesTrend);
            }
        }
        finally
        {
            if (!_disposed)
            {
                _loading = false;
                StateHasChanged();
            }
        }
    }

    private void GoToPenjualan() => Navigation.NavigateTo("/penjualan");

    private void GoToMasterBarang() => Navigation.NavigateTo("/master-barang");

    // ── Grafik tren penjualan ────────────────────────────────────────────

    private void BuildChart(List<DashboardSalesPoint> trend)
    {
        _trendLabels = trend.Select(p => p.Label).ToArray();
        var max = trend.Count == 0 ? 0m : trend.Max(p => p.Total);
        _axisMax = NiceAxisMax(max);

        if (trend.Count == 0)
        {
            _chartPoints = [];
            return;
        }

        var points = new (double X, double Y)[trend.Count];
        for (var i = 0; i < trend.Count; i++)
        {
            var x = trend.Count == 1
                ? ChartLeft
                : ChartLeft + i * (ChartRight - ChartLeft) / (double)(trend.Count - 1);
            var ratio = _axisMax > 0 ? (double)(trend[i].Total / _axisMax) : 0;
            var y = ChartBottom - ratio * ChartHeight;
            points[i] = (x, y);
        }
        _chartPoints = points;
    }

    /// <summary>Pembulatan atas sumbu Y agar label rapi (3 interval).</summary>
    private static decimal NiceAxisMax(decimal max)
    {
        if (max <= 0) return 1_000_000m;

        var roughStep = max / 3m;
        var magnitude = (decimal)Math.Pow(10, Math.Floor(Math.Log10((double)roughStep)));
        if (magnitude <= 0) magnitude = 1m;

        var niceStep = Math.Ceiling(roughStep / magnitude) * magnitude;
        return niceStep * 3m;
    }

    private string BuildLinePath()
    {
        if (_chartPoints.Length == 0) return string.Empty;

        var parts = new string[_chartPoints.Length];
        for (var i = 0; i < _chartPoints.Length; i++)
            parts[i] = $"{(i == 0 ? "M" : "L")}{F(_chartPoints[i].X)},{F(_chartPoints[i].Y)}";
        return string.Join(" ", parts);
    }

    private string? BuildAreaPath()
    {
        if (_chartPoints.Length == 0) return null;

        return $"{BuildLinePath()} L{F(_chartPoints[^1].X)},{F(ChartBottom)} L{F(_chartPoints[0].X)},{F(ChartBottom)} Z";
    }

    // ── Grafik donut metode pembayaran ───────────────────────────────────

    private static readonly string[] PaymentPalette =
        ["#14213D", "#38BDF8", "#F59E0B", "#64748B", "#8B5CF6", "#10B981", "#EF4444"];

    private static string PaymentColor(int index) => PaymentPalette[index % PaymentPalette.Length];

    private const double DonutCircumference = 2 * Math.PI * 52;
    private const double DonutGap = 2.5;

    private static string DashArray(double percent)
    {
        var length = Math.Max(0, percent / 100.0 * DonutCircumference - DonutGap);
        return $"{F(length)} {F(DonutCircumference - length)}";
    }

    private static string DashOffset(List<DashboardPaymentItem> items, int index)
    {
        var start = 0.0;
        for (var i = 0; i < index && i < items.Count; i++)
            start += items[i].Percent / 100.0 * DonutCircumference;
        return F(-start);
    }

    // ── Format angka & delta KPI ─────────────────────────────────────────

    private static readonly NumberFormatInfo IdFormat = new()
    {
        NumberGroupSeparator = ".",
        NumberDecimalSeparator = ","
    };

    private static string F(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    private static string FormatNumber(double value) => value.ToString("#,##0.##", IdFormat);

    private static string FormatRupiah(decimal value) =>
        "Rp " + value.ToString("#,##0.##", IdFormat);

    private static string FormatAxis(decimal value)
    {
        if (value == 0) return "0";
        if (value >= 1_000_000m) return (value / 1_000_000m).ToString("#,##0.##", IdFormat) + " jt";
        if (value >= 1_000m) return (value / 1_000m).ToString("#,##0.##", IdFormat) + " rb";
        return value.ToString("#,##0.##", IdFormat);
    }

    private static string DeltaText(decimal today, decimal yesterday)
    {
        if (yesterday == 0m)
            return today > 0m ? "▲ Baru hari ini" : "— Tidak ada transaksi";

        var diff = today - yesterday;
        if (diff == 0m) return "— Sama dengan kemarin";

        var pct = Math.Abs(diff / yesterday * 100m);
        return (diff > 0m ? "▲ " : "▼ ") + pct.ToString("#,##0.#", IdFormat) + "% dari kemarin";
    }

    private static string DeltaClass(decimal today, decimal yesterday)
    {
        if (yesterday == 0m)
            return today > 0m ? "up" : string.Empty;
        if (today > yesterday) return "up";
        if (today < yesterday) return "down";
        return string.Empty;
    }
}
