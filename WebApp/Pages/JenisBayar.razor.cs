using JayaSakti.Contracts;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Syncfusion.Blazor.Grids;
using Syncfusion.Blazor.Navigations;

namespace WebApp.Pages;

public partial class JenisBayar : IDisposable
{
    private SfGrid<JenisBayarDto>? _grid;
    private List<JenisBayarDto> _items = [];
    private string? _error;
    private string? _notice;
    private bool _noticeIsError;
    private bool _loading;
    private bool _saving;
    private bool _deleting;
    private string _search = string.Empty;
    private EditorModel? _editor;
    private string? _editorError;
    private string? _photoError;
    private JenisBayarDto? _deleteTarget;
    private string? _deleteError;
    private JenisBayarDto? _selected;
    private bool _disposed;

    private readonly List<ItemModel> _toolbarItems = new()
    {
        new ItemModel { Text = "Tambah", TooltipText = "Tambah jenis bayar", PrefixIcon = "e-add", Id = "Add" },
        new ItemModel { Text = "Ubah", TooltipText = "Ubah jenis bayar", PrefixIcon = "e-edit", Id = "Edit" },
        new ItemModel { Text = "Hapus", TooltipText = "Hapus jenis bayar", PrefixIcon = "e-delete", Id = "Delete" },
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

    private void OnRowSelected(RowSelectEventArgs<JenisBayarDto> args)
    {
        _selected = args.Data;
    }

    private void OnRowDeselected(RowDeselectEventArgs<JenisBayarDto> args)
    {
        _selected = null;
    }

    private void OpenCreate()
    {
        _editorError = null;
        _photoError = null;
        _editor = new EditorModel { IsEdit = false };
    }

    private void OpenEdit(JenisBayarDto item)
    {
        _editorError = null;
        _photoError = null;
        _editor = new EditorModel
        {
            IsEdit = true,
            Id = item.Id,
            Nama = item.Nama,
            Photo = item.Photo
        };
    }

    private void CloseEditor()
    {
        _editor = null;
        _editorError = null;
        _photoError = null;
    }

    private async Task OnPhotoSelectedAsync(InputFileChangeEventArgs e)
    {
        _photoError = null;
        if (_editor == null) return;

        var file = e.File;
        if (file.Size > 5 * 1024 * 1024)
        {
            _photoError = "Ukuran foto maksimal 5 MB.";
            return;
        }

        if (!file.ContentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
        {
            _photoError = "Pilih file gambar yang valid.";
            return;
        }

        try
        {
            await using var stream = file.OpenReadStream(5 * 1024 * 1024);
            using var memory = new MemoryStream();
            await stream.CopyToAsync(memory);
            _editor.Photo = Convert.ToBase64String(memory.ToArray());
        }
        catch (Exception)
        {
            _photoError = "Foto gagal dibaca. Silakan pilih file lain.";
        }
    }

    private void RemovePhoto()
    {
        if (_editor != null) _editor.Photo = null;
        _photoError = null;
    }

    private async Task SaveEditorAsync()
    {
        if (_editor == null || _saving) return;

        var request = BuildRequest(_editor);
        if (request == null)
        {
            _editorError = "Nama jenis bayar wajib diisi.";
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
            ShowNotice(wasEdit ? "Jenis bayar berhasil diubah." : "Jenis bayar berhasil ditambahkan.", error: false);
            await LoadAsync();
        }
        finally
        {
            _saving = false;
        }
    }

    private void AskDelete(JenisBayarDto item)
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
            ShowNotice("Jenis bayar berhasil dihapus.", error: false);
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

    private static JenisBayarRequest? BuildRequest(EditorModel editor)
    {
        var nama = editor.Nama?.Trim() ?? string.Empty;
        if (nama.Length == 0)
            return null;

        return new JenisBayarRequest
        {
            Nama = nama,
            Photo = string.IsNullOrWhiteSpace(editor.Photo) ? null : editor.Photo.Trim()
        };
    }

    private static string GetPhotoSrc(string? photo)
    {
        if (string.IsNullOrWhiteSpace(photo)) return string.Empty;
        var value = photo.Trim();
        if (value.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            value.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
            value.StartsWith("data:image/", StringComparison.OrdinalIgnoreCase))
            return value;

        var mimeType = value.StartsWith("/9j/", StringComparison.Ordinal) ? "image/jpeg"
            : value.StartsWith("iVBOR", StringComparison.Ordinal) ? "image/png"
            : value.StartsWith("R0lGOD", StringComparison.Ordinal) ? "image/gif"
            : value.StartsWith("UklGR", StringComparison.Ordinal) ? "image/webp"
            : "image/jpeg";

        return $"data:{mimeType};base64,{value}";
    }

    private sealed class EditorModel
    {
        public bool IsEdit { get; set; }
        public int Id { get; set; }
        public string Nama { get; set; } = string.Empty;
        public string? Photo { get; set; }
    }
}
