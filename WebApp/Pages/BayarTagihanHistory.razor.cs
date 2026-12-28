using JayaSakti.Contracts;
using Microsoft.AspNetCore.Components;
using Syncfusion.Blazor.Grids;
using Syncfusion.Blazor.Navigations;
using System.Globalization;

namespace WebApp.Pages;

public partial class BayarTagihanHistory : IDisposable
{
    private static readonly NumberFormatInfo IdFormat = new()
    {
        NumberGroupSeparator = ".",
        NumberDecimalSeparator = ","
    };

    private SfGrid<KartuHutangDto>? _grid;
    private List<KartuHutangDto> _items = [];
    private string? _error;
    private string? _notice;
    private bool _noticeIsError;
    private bool _loading;
    private bool _disposed;
    private KartuHutangDto? _detail;

    private readonly List<ItemModel> _toolbarItems = new()
    {
        new ItemModel { Text = "Refresh", TooltipText = "Muat ulang", PrefixIcon = "e-refresh", Id = "Refresh" },
        new ItemModel { Text = "Cari", PrefixIcon = "e-search", Id = "Search" },
        new ItemModel { Text = "Kolom", PrefixIcon = "e-columnchooser", Id = "ColumnChooser" }
    };

    protected override async Task OnInitializedAsync()
    {
        await Store.EnsureInitializedAsync();
        await LoadAsync();
    }

    public void Dispose()
    {
        _disposed = true;
    }

    private async Task LoadAsync()
    {
        _loading = true;
        _error = null;
        try
        {
            var result = await HutangApi.BrowseAsync(null, 1, 200);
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

    private async Task OpenDetailAsync(KartuHutangDto row)
    {
        var result = await HutangApi.GetByNoBuktiAsync(row.NoBukti);
        if (_disposed) return;

        if (!result.Success || result.Data == null)
        {
            ShowNotice(result.Error ?? "Detail pembayaran gagal dimuat.", error: true);
            return;
        }

        _detail = result.Data;
    }

    private void CloseDetail()
    {
        _detail = null;
    }

    private void ShowNotice(string message, bool error)
    {
        _notice = message;
        _noticeIsError = error;
    }

    private static string FormatRupiah(decimal? value) =>
        value == null ? "—" : "Rp " + value.Value.ToString("#,##0.##", IdFormat);
}
