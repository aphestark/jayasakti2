using JayaSakti.Contracts;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace WebApp.Pages;

public partial class Operator : IDisposable
{
    private List<OperatorDto> _items = [];
    private PagedResult<OperatorDto>? _pageResult;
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
    private OperatorDto? _deleteTarget;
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
        _editor = new EditorModel { IsEdit = false, Hak = 50 };
    }

    private void OpenEdit(OperatorDto item)
    {
        _editorError = null;
        _editor = new EditorModel
        {
            IsEdit = true,
            UserId = item.UserId,
            Hak = item.Hak == 100 ? 100 : 50,
            Sandi = string.Empty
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
                ? "User id dan hak wajib diisi."
                : "User id, hak, dan sandi wajib diisi.";
            return;
        }

        _saving = true;
        _editorError = null;
        try
        {
            var result = _editor.IsEdit
                ? await Api.UpdateAsync(_editor.UserId!.Trim(), request)
                : await Api.CreateAsync(request);

            if (!result.Success)
            {
                _editorError = result.Error;
                return;
            }

            var wasEdit = _editor.IsEdit;
            _editor = null;
            ShowNotice(wasEdit ? "Operator berhasil diubah." : "Operator berhasil ditambahkan.", error: false);
            await LoadAsync();
        }
        finally
        {
            _saving = false;
        }
    }

    private void AskDelete(OperatorDto item)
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
            var result = await Api.DeleteAsync(_deleteTarget.UserId);
            if (!result.Success)
            {
                _deleteError = result.Error;
                return;
            }

            _deleteTarget = null;
            ShowNotice("Operator berhasil dihapus.", error: false);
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

    private static OperatorRequest? BuildRequest(EditorModel editor)
    {
        var id = editor.UserId?.Trim() ?? string.Empty;
        var sandi = editor.Sandi?.Trim() ?? string.Empty;
        if (id.Length == 0) return null;
        if (!editor.IsEdit && sandi.Length == 0) return null;
        if (editor.Hak != 100 && editor.Hak != 50) return null;

        return new OperatorRequest
        {
            UserId = id,
            Hak = editor.Hak,
            Sandi = sandi
        };
    }

    private sealed class EditorModel
    {
        public bool IsEdit { get; set; }
        public string? UserId { get; set; } = string.Empty;
        public int Hak { get; set; } = 50;
        public string? Sandi { get; set; } = string.Empty;
    }
}
