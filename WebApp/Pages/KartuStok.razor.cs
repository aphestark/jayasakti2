using System.Globalization;
using JayaSakti.Contracts;
using Microsoft.AspNetCore.Components;

namespace WebApp.Pages;

public partial class KartuStok : IDisposable
{
    private const int SearchDebounceMs = 350;
    private const int BarangMax = 200;

    private static readonly NumberFormatInfo IdFormat = new()
    {
        NumberGroupSeparator = ".",
        NumberDecimalSeparator = ","
    };

    // ── Kolom kiri: daftar barang ──
    private List<BarangSearchResult> _barang = [];
    private string _searchBarang = string.Empty;
    private string? _errorBarang;
    private bool _loadingBarang;
    private CancellationTokenSource? _searchDebounceCts;
    private int _barangVersion;

    // ── Kolom kanan: pergerakan stok barang terpilih ──
    private BarangSearchResult? _selectedBarang;
    private List<KartuStokDto> _movements = [];
    private string? _errorMovements;
    private bool _loadingMovements;
    private int _movementVersion;

    private string? _notice;
    private bool _noticeIsError;
    private bool _saving;
    private bool _deleting;
    private EditorModel? _editor;
    private string? _editorError;
    private KartuStokDto? _deleteTarget;
    private string? _deleteError;
    private bool _disposed;

    protected override async Task OnInitializedAsync()
    {
        await Store.EnsureInitializedAsync();
        await LoadBarangAsync();
    }

    public void Dispose()
    {
        _disposed = true;
        CancelSearchDebounce();
    }

    // ── Memuat daftar barang ─────────────────────────────────────────

    private async Task LoadBarangAsync()
    {
        var version = ++_barangVersion;
        _loadingBarang = true;
        _errorBarang = null;
        try
        {
            if (string.IsNullOrWhiteSpace(_searchBarang))
            {
                var result = await BarangApi.BrowseAsync(1, BarangMax);
                if (_disposed || version != _barangVersion) return;
                if (!result.Success)
                {
                    _errorBarang = result.Error;
                    _barang = [];
                }
                else if (result.Data != null)
                {
                    _barang = result.Data.Items;
                }
            }
            else
            {
                var result = await BarangApi.SearchAsync(_searchBarang.Trim(), BarangMax);
                if (_disposed || version != _barangVersion) return;
                if (!result.Success)
                {
                    _errorBarang = result.Error;
                    _barang = [];
                }
                else if (result.Data != null)
                {
                    _barang = result.Data;
                }
            }
        }
        finally
        {
            if (!_disposed && version == _barangVersion)
            {
                _loadingBarang = false;
                StateHasChanged();
            }
        }
    }

    private void OnSearchInput(ChangeEventArgs e)
    {
        _searchBarang = e.Value?.ToString() ?? string.Empty;
        DebounceSearch();
    }

    private void DebounceSearch()
    {
        CancelSearchDebounce();
        var cts = new CancellationTokenSource();
        _searchDebounceCts = cts;
        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(SearchDebounceMs, cts.Token);
            }
            catch (TaskCanceledException)
            {
                return;
            }

            if (cts.IsCancellationRequested || _disposed) return;
            await InvokeAsync(LoadBarangAsync);
        });
    }

    private void CancelSearchDebounce()
    {
        if (_searchDebounceCts == null) return;
        _searchDebounceCts.Cancel();
        _searchDebounceCts.Dispose();
        _searchDebounceCts = null;
    }

    private bool IsSelected(BarangSearchResult item) =>
        _selectedBarang != null &&
        string.Equals(_selectedBarang.KodeBrg, item.KodeBrg, StringComparison.OrdinalIgnoreCase);

    private async Task SelectBarangAsync(BarangSearchResult item)
    {
        _selectedBarang = item;
        await LoadMovementsAsync();
    }

    // ── Memuat pergerakan stok barang terpilih ───────────────────────

    private async Task LoadMovementsAsync()
    {
        var version = ++_movementVersion;
        _errorMovements = null;

        if (_selectedBarang == null)
        {
            _movements = [];
            _loadingMovements = false;
            return;
        }

        _loadingMovements = true;
        try
        {
            var result = await Api.BrowseAsync(null, 1, 200, _selectedBarang.KodeBrg);
            if (_disposed || version != _movementVersion) return;

            if (!result.Success)
            {
                _errorMovements = result.Error;
                _movements = [];
            }
            else if (result.Data != null)
            {
                _movements = result.Data.Items;
            }
        }
        finally
        {
            if (!_disposed && version == _movementVersion)
            {
                _loadingMovements = false;
                StateHasChanged();
            }
        }
    }

    // ── CRUD kartu stok ──────────────────────────────────────────────

    private void OpenCreate()
    {
        _editorError = null;
        _editor = new EditorModel
        {
            IsEdit = false,
            Tgl = DateTime.Now,
            KodeBrg = _selectedBarang?.KodeBrg ?? string.Empty
        };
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
            await LoadMovementsAsync();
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
            ShowNotice("Kartu stok berhasil dihapus.", error: false);
            await LoadMovementsAsync();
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

    private static string FormatNumber(decimal value) => value.ToString("#,##0.##", IdFormat);

    private static string FormatNumber(double value) => ((decimal)value).ToString("#,##0.##", IdFormat);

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
