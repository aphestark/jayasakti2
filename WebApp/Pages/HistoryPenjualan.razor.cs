using JayaSakti.Contracts;
using Microsoft.AspNetCore.Components;
using Syncfusion.Blazor.Grids;
using Syncfusion.Blazor.Navigations;

namespace WebApp.Pages;

public partial class HistoryPenjualan : IDisposable
{
    [Inject] private NavigationManager Navigation { get; set; } = default!;

    private SfGrid<PenjualanResult>? _grid;
    private List<PenjualanResult> _items = [];
    private List<JenisBayarDto> _jenisBayar = [];
    private string? _error;
    private bool _loading;
    private bool _disposed;

    private readonly List<ItemModel> _toolbarItems = new()
    {
        new ItemModel { Text = "Refresh", TooltipText = "Muat ulang", PrefixIcon = "e-refresh", Id = "Refresh" },
        new ItemModel { Text = "Cari", PrefixIcon = "e-search", Id = "Search" },
        new ItemModel { Text = "Kolom", PrefixIcon = "e-columnchooser", Id = "ColumnChooser" }
    };

    protected override async Task OnInitializedAsync()
    {
        await Store.EnsureInitializedAsync();
        await LoadJenisBayarAsync();
        await LoadAsync();
    }

    public void Dispose()
    {
        _disposed = true;
    }

    private async Task LoadJenisBayarAsync()
    {
        var result = await JenisBayarApi.BrowseAsync(null, 1, 200);
        if (!_disposed && result.Success && result.Data != null)
            _jenisBayar = result.Data.Items;
    }

    private async Task LoadAsync()
    {
        _loading = true;
        _error = null;
        try
        {
            // Paging/sort/filter ditangani SfGrid di sisi client; ambil maks 200 baris.
            var result = await PenjualanApi.BrowseAsync(1, 200);
            if (_disposed) return;

            if (!result.Success)
            {
                _error = result.Error;
                _items = [];
            }
            else if (result.Data != null)
            {
                _items = result.Data.Items;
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

    private void OnToolbarClick(ClickEventArgs args)
    {
        if (args.Item?.Id == "Refresh")
            _ = LoadAsync();
    }

    private string NamaJenisBayar(int? id)
    {
        if (id == null) return "—";
        var jenis = _jenisBayar.FirstOrDefault(j => j.Id == id.Value);
        return jenis?.Nama ?? id.Value.ToString();
    }

    private void Edit(PenjualanResult row)
    {
        if (string.IsNullOrWhiteSpace(row.Invoice)) return;
        Navigation.NavigateTo($"/penjualan?invoice={Uri.EscapeDataString(row.Invoice)}");
    }
}
