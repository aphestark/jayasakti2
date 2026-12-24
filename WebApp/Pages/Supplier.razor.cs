using JayaSakti.Contracts;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace WebApp.Pages;

public partial class Supplier : IDisposable
{
    private List<SupplierDto> _items = [];
    private PagedResult<SupplierDto>? _pageResult;
    private string? _error;
    private string? _notice;
    private bool _noticeIsError;
    private bool _loading;
    private bool _saving;
    private bool _deleting;
    private const int SearchDebounceMs = 350;
    private string _search = string.Empty;
    private int _pageSize = 20;
    private CancellationTokenSource? _searchDebounceCts;
    private int _loadVersion;
    private EditorModel? _editor;
    private string? _editorError;
    private SupplierDto? _deleteTarget;
    private string? _deleteError;
    private bool _disposed;

    protected override async Task OnInitializedAsync()
    {
        await Store.EnsureInitializedAsync();
        await LoadAsync();
    }

    public void Dispose()
    {
        _disposed = true;
        CancelSearchDebounce();
    }

    private async Task LoadAsync()
    {
        var version = ++_loadVersion;
        _loading = true;
        _error = null;
        try
        {
            var page = _pageResult?.Page ?? 1;
            var result = await Api.BrowseAsync(_search, page, _pageSize);
            // Abaikan respons lama bila sudah ada permintaan yang lebih baru.
            if (_disposed || version != _loadVersion) return;

            if (!result.Success)
            {
                _error = result.Error;
            }
            else if (result.Data != null)
            {
                _pageResult = result.Data;
                _items = result.Data.Items;

                // Auto-clamp: habis hapus baris terakhir, mundur satu halaman.
                if (_items.Count == 0 && result.Data.TotalCount > 0 && result.Data.Page > 1)
                {
                    _pageResult = null;
                    await LoadAsync();
                    return;
                }
            }
        }
        finally
        {
            if (!_disposed && version == _loadVersion)
            {
                _loading = false;
                StateHasChanged();
            }
        }
    }

    private async Task SearchAsync()
    {
        CancelSearchDebounce();
        _pageResult = null;
        await LoadAsync();
    }

    private async Task ResetSearchAsync()
    {
        CancelSearchDebounce();
        _search = string.Empty;
        _pageResult = null;
        await LoadAsync();
    }

    private void OnSearchInput(ChangeEventArgs e)
    {
        _search = e.Value?.ToString() ?? string.Empty;
        CancelSearchDebounce();

        var cts = new CancellationTokenSource();
        _searchDebounceCts = cts;
        _ = DebouncedSearchAsync(cts);
    }

    private async Task DebouncedSearchAsync(CancellationTokenSource cts)
    {
        try
        {
            await Task.Delay(SearchDebounceMs, cts.Token);
        }
        catch (TaskCanceledException)
        {
            return;
        }

        if (_disposed || cts.IsCancellationRequested) return;

        await InvokeAsync(async () =>
        {
            if (_disposed || cts.IsCancellationRequested) return;
            await SearchAsync();
        });
    }

    private void CancelSearchDebounce()
    {
        _searchDebounceCts?.Cancel();
        _searchDebounceCts?.Dispose();
        _searchDebounceCts = null;
    }

    private async Task OnSearchKeyDownAsync(KeyboardEventArgs e)
    {
        if (e.Key == "Enter") await SearchAsync();
    }

    private async Task ChangePageSizeAsync()
    {
        _pageResult = null;
        await LoadAsync();
    }

    private async Task GoToPageAsync(int page)
    {
        if (_pageResult == null || page < 1 || page > _pageResult.TotalPages) return;
        _pageResult.Page = page;
        await LoadAsync();
    }

    private void OpenCreate()
    {
        _editorError = null;
        _editor = new EditorModel { IsEdit = false };
    }

    private void OpenEdit(SupplierDto item)
    {
        _editorError = null;
        _editor = new EditorModel
        {
            IsEdit = true,
            IdSupplier = item.IdSupplier,
            Supplier = item.Supplier,
            NoHp = item.NoHp,
            Alamat = item.Alamat,
            Kota = item.Kota,
            Norek = item.Norek,
            Bank = item.Bank,
            AtasNama = item.AtasNama,
            Tampil = item.Tampil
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
                ? "Kode dan nama supplier wajib diisi."
                : "Nama supplier wajib diisi.";
            return;
        }

        _saving = true;
        _editorError = null;
        try
        {
            var result = _editor.IsEdit
                ? await Api.UpdateAsync(_editor.IdSupplier!.Trim(), request)
                : await Api.CreateAsync(request);

            if (!result.Success)
            {
                _editorError = result.Error;
                return;
            }

            var wasEdit = _editor.IsEdit;
            _editor = null;
            ShowNotice(wasEdit ? "Supplier berhasil diubah." : "Supplier berhasil ditambahkan.", error: false);
            await LoadAsync();
        }
        finally
        {
            _saving = false;
        }
    }

    private void AskDelete(SupplierDto item)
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
            var result = await Api.DeleteAsync(_deleteTarget.IdSupplier);
            if (!result.Success)
            {
                _deleteError = result.Error;
                return;
            }

            _deleteTarget = null;
            ShowNotice("Supplier berhasil dihapus.", error: false);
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

    private static SupplierRequest? BuildRequest(EditorModel editor)
    {
        var id = editor.IdSupplier?.Trim() ?? string.Empty;
        var nama = editor.Supplier?.Trim() ?? string.Empty;
        // Pada tambah baru, kode otomatis dibuat server, jadi hanya nama
        // yang wajib. Pada ubah, kode wajib ada.
        if (nama.Length == 0 || (editor.IsEdit && id.Length == 0))
            return null;

        return new SupplierRequest
        {
            IdSupplier = id,
            Supplier = nama,
            NoHp = editor.NoHp?.Trim() ?? string.Empty,
            Alamat = editor.Alamat?.Trim() ?? string.Empty,
            Kota = editor.Kota?.Trim() ?? string.Empty,
            Norek = editor.Norek?.Trim() ?? string.Empty,
            Bank = editor.Bank?.Trim() ?? string.Empty,
            AtasNama = editor.AtasNama?.Trim() ?? string.Empty,
            Tampil = editor.Tampil == 1 ? (sbyte)1 : (sbyte)0
        };
    }

    private static string EmptyDash(string? value) =>
        string.IsNullOrWhiteSpace(value) ? "—" : value.Trim();

    private static string FormatRekening(SupplierDto item)
    {
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(item.Bank)) parts.Add(item.Bank.Trim());
        if (!string.IsNullOrWhiteSpace(item.Norek)) parts.Add(item.Norek.Trim());
        if (!string.IsNullOrWhiteSpace(item.AtasNama)) parts.Add($"a.n. {item.AtasNama.Trim()}");

        return parts.Count == 0 ? "—" : string.Join(" · ", parts);
    }

    private sealed class EditorModel
    {
        public bool IsEdit { get; set; }
        public string? IdSupplier { get; set; } = string.Empty;
        public string? Supplier { get; set; } = string.Empty;
        public string? NoHp { get; set; } = string.Empty;
        public string? Alamat { get; set; } = string.Empty;
        public string? Kota { get; set; } = string.Empty;
        public string? Norek { get; set; } = string.Empty;
        public string? Bank { get; set; } = string.Empty;
        public string? AtasNama { get; set; } = string.Empty;
        public sbyte Tampil { get; set; } = 1;
    }
}
