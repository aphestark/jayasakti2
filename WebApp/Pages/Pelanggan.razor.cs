using JayaSakti.Contracts;
using Microsoft.AspNetCore.Components;
using Syncfusion.Blazor.Grids;
using Syncfusion.Blazor.Navigations;

namespace WebApp.Pages;

public partial class Pelanggan : IDisposable
{
    private SfGrid<CustomerDto>? _grid;
    private List<CustomerDto> _items = [];
    private string? _error;
    private string? _notice;
    private bool _noticeIsError;
    private bool _loading;
    private bool _saving;
    private bool _deleting;
    private EditorModel? _editor;
    private string? _editorError;
    private CustomerDto? _deleteTarget;
    private string? _deleteError;
    private CustomerDto? _selected;
    private bool _disposed;

    private readonly List<ItemModel> _toolbarItems = new()
    {
        new ItemModel { Text = "Tambah", TooltipText = "Tambah pelanggan", PrefixIcon = "e-add", Id = "Add" },
        new ItemModel { Text = "Ubah", TooltipText = "Ubah pelanggan", PrefixIcon = "e-edit", Id = "Edit" },
        new ItemModel { Text = "Hapus", TooltipText = "Hapus pelanggan", PrefixIcon = "e-delete", Id = "Delete" },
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
            // Paging/sort/filter/search ditangani SfGrid di sisi client; ambil semua baris (maks 200).
            var result = await Api.BrowseAsync(null, 1, 200);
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
            case "Edit":
                if (_selected != null)
                    OpenEdit(_selected);
                else
                    ShowNotice("Pilih baris terlebih dahulu.", error: true);
                break;
            case "Delete":
                if (_selected != null)
                    AskDelete(_selected);
                else
                    ShowNotice("Pilih baris terlebih dahulu.", error: true);
                break;
            case "Refresh":
                _ = LoadAsync();
                break;
        }
    }

    private void OnRowSelected(RowSelectEventArgs<CustomerDto> args)
    {
        _selected = args.Data;
    }

    private void OnRowDeselected(RowDeselectEventArgs<CustomerDto> args)
    {
        _selected = null;
    }

    private void OpenCreate()
    {
        _editorError = null;
        _editor = new EditorModel { IsEdit = false };
    }

    private void OpenEdit(CustomerDto item)
    {
        _editorError = null;
        _editor = new EditorModel
        {
            IsEdit = true,
            IdCustomer = item.IdCustomer,
            Nama = item.Nama,
            Alamat = item.Alamat,
            Telp = item.Telp
        };
    }

    private void CloseEditor()
    {
        _editor = null;
        _editorError = null;
    }

    private async Task SaveEditorAsync()
    {
        if (_editor == null || _saving) return;

        var request = BuildRequest(_editor);
        if (request == null)
        {
            _editorError = _editor.IsEdit
                ? "Kode dan nama pelanggan wajib diisi."
                : "Nama pelanggan wajib diisi.";
            return;
        }

        _saving = true;
        _editorError = null;
        try
        {
            var result = _editor.IsEdit
                ? await Api.UpdateAsync(_editor.IdCustomer!.Trim(), request)
                : await Api.CreateAsync(request);

            if (!result.Success)
            {
                _editorError = result.Error;
                return;
            }

            var wasEdit = _editor.IsEdit;
            _editor = null;
            ShowNotice(wasEdit ? "Pelanggan berhasil diubah." : "Pelanggan berhasil ditambahkan.", error: false);
            await LoadAsync();
        }
        finally
        {
            _saving = false;
        }
    }

    private void AskDelete(CustomerDto item)
    {
        _deleteTarget = item;
        _deleteError = null;
    }

    private void CancelDelete()
    {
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
            var result = await Api.DeleteAsync(_deleteTarget.IdCustomer);
            if (!result.Success)
            {
                _deleteError = result.Error;
                return;
            }

            _deleteTarget = null;
            _selected = null;
            ShowNotice("Pelanggan berhasil dihapus.", error: false);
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

    private static CustomerRequest? BuildRequest(EditorModel editor)
    {
        var id = editor.IdCustomer?.Trim() ?? string.Empty;
        var nama = editor.Nama?.Trim() ?? string.Empty;
        // Saat tambah, kode dibuat otomatis oleh server. Saat ubah, kode wajib ada.
        if (nama.Length == 0 || (editor.IsEdit && id.Length == 0))
            return null;

        return new CustomerRequest
        {
            IdCustomer = id,
            Nama = nama,
            Alamat = editor.Alamat?.Trim() ?? string.Empty,
            Telp = editor.Telp?.Trim() ?? string.Empty
        };
    }

    private sealed class EditorModel
    {
        public bool IsEdit { get; set; }
        public string? IdCustomer { get; set; } = string.Empty;
        public string? Nama { get; set; } = string.Empty;
        public string? Alamat { get; set; } = string.Empty;
        public string? Telp { get; set; } = string.Empty;
    }
}
