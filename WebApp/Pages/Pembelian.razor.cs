using JayaSakti.Contracts;
using Microsoft.AspNetCore.Components;
using Syncfusion.Blazor.Grids;
using Syncfusion.Blazor.Navigations;

namespace WebApp.Pages;

public partial class Pembelian : IDisposable
{
    private SfGrid<PembelianDto>? _grid;
    private List<PembelianDto> _items = [];
    private string? _error;
    private string? _notice;
    private bool _noticeIsError;
    private bool _loading;
    private bool _disposed;

    private bool _editorOpen;
    private PembelianDto? _detail;

    private readonly List<ItemModel> _toolbarItems = new()
    {
        new ItemModel { Text = "Tambah", TooltipText = "Tambah pembelian", PrefixIcon = "e-add", Id = "Add" },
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
            // Paging/sort/filter ditangani SfGrid di sisi client; ambil maks 200 baris.
            var result = await PembelianApi.BrowseAsync(null, 1, 200);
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
        switch (args.Item?.Id)
        {
            case "Add":
                OpenCreate();
                break;
            case "Refresh":
                _ = LoadAsync();
                break;
        }
    }

    private void OpenCreate()
    {
        _editorOpen = true;
    }

    private void CloseEditor()
    {
        _editorOpen = false;
    }

    private async Task OnEditorSaved(PembelianDto? saved)
    {
        _editorOpen = false;
        ShowNotice($"Pembelian {saved?.NoTran} tersimpan. Stok barang bertambah dan tercatat di kartu stok.", error: false);
        await LoadAsync();
    }

    private async Task OpenDetailAsync(PembelianDto row)
    {
        var result = await PembelianApi.GetByNoTranAsync(row.NoTran);
        if (_disposed) return;

        if (!result.Success || result.Data == null)
        {
            ShowNotice(result.Error ?? "Detail pembelian gagal dimuat.", error: true);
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
}
