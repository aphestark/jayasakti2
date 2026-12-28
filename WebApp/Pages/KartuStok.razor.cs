using JayaSakti.Contracts;
using Microsoft.AspNetCore.Components;
using Syncfusion.Blazor.Grids;
using Syncfusion.Blazor.Navigations;

namespace WebApp.Pages;

public partial class KartuStok : IDisposable
{
    private SfGrid<KartuStokDto>? _grid;
    private List<KartuStokDto> _items = [];
    private string? _error;
    private string? _notice;
    private bool _noticeIsError;
    private bool _loading;
    private bool _saving;
    private bool _deleting;
    private EditorModel? _editor;
    private string? _editorError;
    private KartuStokDto? _deleteTarget;
    private string? _deleteError;
    private KartuStokDto? _selected;
    private bool _disposed;

    private readonly List<ItemModel> _toolbarItems = new()
    {
        new ItemModel { Text = "Tambah", TooltipText = "Tambah kartu stok", PrefixIcon = "e-add", Id = "Add" },
        new ItemModel { Text = "Ubah", TooltipText = "Ubah kartu stok", PrefixIcon = "e-edit", Id = "Edit" },
        new ItemModel { Text = "Hapus", TooltipText = "Hapus kartu stok", PrefixIcon = "e-delete", Id = "Delete" },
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
            // Paging/sort/filter ditangani SfGrid di sisi client; ambil semua baris (maks 200).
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

    private void OnRowSelected(RowSelectEventArgs<KartuStokDto> args)
    {
        _selected = args.Data;
    }

    private void OnRowDeselected(RowDeselectEventArgs<KartuStokDto> args)
    {
        _selected = null;
    }

    private void OpenCreate()
    {
        _editorError = null;
        _editor = new EditorModel { IsEdit = false, Tgl = DateTime.Now };
    }

    private void OpenEdit(KartuStokDto item)
    {
        _editorError = null;
        _editor = new EditorModel
        {
            IsEdit = true,
            Id = item.Id,
            Tgl = item.Tgl,
            NoReferensi = item.NoReferensi,
            KodeBrg = item.KodeBrg,
            Masuk = item.Masuk,
            Keluar = item.Keluar,
            SisaStok = item.SisaStok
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
            _editorError = "No referensi dan kode barang wajib diisi. Angka tidak boleh negatif.";
            return;
        }

        _saving = true;
        _editorError = null;
        try
        {
            var result = _editor.IsEdit
                ? await Api.UpdateAsync(_editor.Id, request)
                : await Api.CreateAsync(request);

            if (!result.Success)
            {
                _editorError = result.Error;
                return;
            }

            var wasEdit = _editor.IsEdit;
            _editor = null;
            ShowNotice(wasEdit ? "Kartu stok berhasil diubah." : "Kartu stok berhasil ditambahkan.", error: false);
            await LoadAsync();
        }
        finally
        {
            _saving = false;
        }
    }

    private void AskDelete(KartuStokDto item)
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
            var result = await Api.DeleteAsync(_deleteTarget.Id);
            if (!result.Success)
            {
                _deleteError = result.Error;
                return;
            }

            _deleteTarget = null;
            _selected = null;
            ShowNotice("Kartu stok berhasil dihapus.", error: false);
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

    private static KartuStokRequest? BuildRequest(EditorModel editor)
    {
        var referensi = editor.NoReferensi?.Trim() ?? string.Empty;
        var kode = editor.KodeBrg?.Trim() ?? string.Empty;
        if (referensi.Length == 0 || kode.Length == 0)
            return null;
        if (editor.Masuk < 0 || editor.Keluar < 0 || editor.SisaStok < 0)
            return null;

        return new KartuStokRequest
        {
            Tgl = editor.Tgl,
            NoReferensi = referensi,
            KodeBrg = kode,
            Masuk = editor.Masuk,
            Keluar = editor.Keluar,
            SisaStok = editor.SisaStok
        };
    }

    private sealed class EditorModel
    {
        public bool IsEdit { get; set; }
        public long Id { get; set; }
        public DateTime? Tgl { get; set; }
        public string NoReferensi { get; set; } = string.Empty;
        public string KodeBrg { get; set; } = string.Empty;
        public decimal Masuk { get; set; }
        public decimal Keluar { get; set; }
        public decimal SisaStok { get; set; }
    }
}
