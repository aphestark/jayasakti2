using JayaSakti.Contracts;
using Microsoft.AspNetCore.Components;
using Syncfusion.Blazor.Grids;
using Syncfusion.Blazor.Navigations;

namespace WebApp.Pages;

public partial class PembelianHistory : IDisposable
{
    private SfGrid<PembelianDto>? _grid;
    private List<PembelianDto> _items = [];
    private string? _error;
    private string? _notice;
    private bool _noticeIsError;
    private bool _loading;
    private bool _deleting;
    private bool _disposed;

    private PembelianDto? _editRow;
    private PembelianDto? _detail;
    private PembelianDto? _deleteTarget;
    private string? _deleteError;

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
        if (args.Item?.Id == "Refresh")
            _ = LoadAsync();
    }

    // ── Detail ───────────────────────────────────────────────────────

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

    // ── Edit ─────────────────────────────────────────────────────────

    private async Task OpenEditAsync(PembelianDto row)
    {
        // Ambil data terbaru (termasuk detail) sebelum form edit dibuka.
        var result = await PembelianApi.GetByNoTranAsync(row.NoTran);
        if (_disposed) return;

        if (!result.Success || result.Data == null)
        {
            ShowNotice(result.Error ?? "Data pembelian gagal dimuat.", error: true);
            return;
        }

        _editRow = result.Data;
    }

    private void CloseEditor()
    {
        _editRow = null;
    }

    private async Task OnEdited(PembelianDto? saved)
    {
        _editRow = null;
        ShowNotice($"Pembelian {saved?.NoTran ?? string.Empty} berhasil diubah. Stok dan kartu stok sudah disesuaikan.", error: false);
        await LoadAsync();
    }

    // ── Hapus ────────────────────────────────────────────────────────

    private void AskDelete(PembelianDto row)
    {
        _deleteTarget = row;
        _deleteError = null;
    }

    private void CancelDelete()
    {
        if (_deleting) return;
        _deleteTarget = null;
        _deleteError = null;
    }

    private async Task ConfirmDeleteAsync()
    {
        if (_deleteTarget == null || _deleting) return;

        _deleting = true;
        _deleteError = null;
        try
        {
            var result = await PembelianApi.DeleteAsync(_deleteTarget.NoTran);
            if (!result.Success)
            {
                _deleteError = result.Error;
                return;
            }

            var deletedNo = _deleteTarget.NoTran;
            _deleteTarget = null;
            ShowNotice($"Pembelian {deletedNo} berhasil dihapus. Stok sudah dikurangi dan tercatat di kartu stok.", error: false);
            await LoadAsync();
        }
        finally
        {
            _deleting = false;
        }
    }

    private void ShowNotice(string message, bool error)
    {
        _notice = message;
        _noticeIsError = error;
    }
}
