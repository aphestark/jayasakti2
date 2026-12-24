using JayaSakti.Contracts;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.JSInterop;
using System.Globalization;

namespace WebApp.Pages;

public partial class MasterBarang : IDisposable
{
    [Inject] private IJSRuntime JS { get; set; } = default!;

    private List<MasterBarangDto> _items = [];
    private PagedResult<MasterBarangDto>? _pageResult;
    private string? _error;
    private string? _notice;
    private bool _noticeIsError;
    private bool _loading;
    private bool _saving;
    private bool _deleting;
    private bool _downloadingTemplate;
    private bool _importing;
    private int _importInputKey;
    private MasterBarangImportResult? _importResult;
    private const int SearchDebounceMs = 350;
    private string _search = string.Empty;
    private int _pageSize = 20;
    private CancellationTokenSource? _searchDebounceCts;
    private int _loadVersion;
    private EditorModel? _editor;
    private string? _editorError;
    private string? _fotoError;
    private MasterBarangDto? _deleteTarget;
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

        // Tombol Reset menghapus cache backend agar data diambil segar dari DB.
        var invalidated = await Api.InvalidateCacheAsync();
        if (!invalidated.Success)
            ShowNotice(invalidated.Error ?? "Cache gagal di-invalidate.", error: true);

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
        var editor = new EditorModel { IsEdit = false };
        editor.Details.Add(new SatuanEditor { SatuanDasar = 1 });
        _editor = editor;
    }

    private void OpenEdit(MasterBarangDto item)
    {
        _editorError = null;
        _editor = MapToEditor(item);
    }

    private void CloseEditor()
    {
        _editor = null;
        _editorError = null;
        _fotoError = null;
    }

    private async Task DownloadTemplateAsync()
    {
        if (_downloadingTemplate) return;

        _downloadingTemplate = true;
        try
        {
            var result = await Api.DownloadTemplateAsync();
            if (!result.Success || result.Data == null)
            {
                ShowNotice(result.Error ?? "Template gagal diunduh.", error: true);
                return;
            }

            try
            {
                await JS.InvokeVoidAsync("downloadFileFromBase64",
                    "Template_Master_Barang.xlsx", Convert.ToBase64String(result.Data));
            }
            catch (JSException)
            {
                ShowNotice("Template gagal disimpan di browser.", error: true);
            }
        }
        finally
        {
            _downloadingTemplate = false;
        }
    }

    private async Task OnImportFileSelectedAsync(InputFileChangeEventArgs e)
    {
        if (_importing) return;

        _importResult = null;
        var file = e.File;
        if (file == null) return;

        if (!file.Name.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase))
        {
            ShowNotice("Format file harus .xlsx. Gunakan template yang diunduh.", error: true);
            return;
        }

        if (file.Size > 5 * 1024 * 1024)
        {
            ShowNotice("Ukuran file maksimal 5 MB.", error: true);
            return;
        }

        _importing = true;
        try
        {
            await using var stream = file.OpenReadStream(5 * 1024 * 1024);
            using var memory = new MemoryStream();
            await stream.CopyToAsync(memory);

            var result = await Api.ImportAsync(memory.ToArray(), file.Name);
            if (!result.Success || result.Data == null)
            {
                ShowNotice(result.Error ?? "Import gagal.", error: true);
                return;
            }

            _importResult = result.Data;
            var failed = result.Data.Errors.Count;
            ShowNotice(
                $"Import selesai: {result.Data.Created} barang baru, {result.Data.Updated} diperbarui, {failed} gagal.",
                error: failed > 0);
            await LoadAsync();
        }
        catch (Exception)
        {
            ShowNotice("File gagal dibaca. Pastikan file .xlsx valid dan sesuai template.", error: true);
        }
        finally
        {
            _importing = false;
            // Reset input file agar file yang sama bisa dipilih lagi.
            _importInputKey++;
        }
    }

    private async Task OnFotoSelectedAsync(InputFileChangeEventArgs e)
    {
        _fotoError = null;
        if (_editor == null) return;

        var file = e.File;
        if (file.Size > 5 * 1024 * 1024)
        {
            _fotoError = "Ukuran foto maksimal 5 MB.";
            return;
        }

        if (!file.ContentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
        {
            _fotoError = "Pilih file gambar yang valid.";
            return;
        }

        try
        {
            await using var stream = file.OpenReadStream(5 * 1024 * 1024);
            using var memory = new MemoryStream();
            await stream.CopyToAsync(memory);
            _editor.Foto = Convert.ToBase64String(memory.ToArray());
        }
        catch (Exception)
        {
            _fotoError = "Foto gagal dibaca. Silakan pilih file lain.";
        }
    }

    private void RemoveFoto()
    {
        if (_editor != null) _editor.Foto = null;
        _fotoError = null;
    }

    private void AddSatuan()
    {
        if (_editor == null) return;
        _editor.Details.Add(new SatuanEditor());
        EnsureSingleDasar(_editor);
    }

    private void RemoveSatuan(int index)
    {
        if (_editor == null || _editor.Details.Count <= 1) return;
        _editor.Details.RemoveAt(index);
        EnsureSingleDasar(_editor);
    }

    // Minimal satu satuan dasar wajib ada; pindahkan ke satuan pertama bila hilang.
    private void EnsureSingleDasar(EditorModel editor)
    {
        if (editor.Details.Count == 0) return;
        if (editor.Details.Any(d => d.SatuanDasar == 1)) return;
        editor.Details[0].SatuanDasar = 1;
    }

    private void SetSatuanDasar(int index, bool value)
    {
        if (_editor == null || !value) return;
        foreach (var d in _editor.Details) d.SatuanDasar = 0;
        _editor.Details[index].SatuanDasar = 1;
    }

    private void TogglePakaiQty(int index, bool value)
    {
        if (_editor == null) return;
        var s = _editor.Details[index];
        s.PakaiHargaQty = value ? (sbyte)1 : (sbyte)0;
        if (value && s.HargaQty.Count == 0)
            s.HargaQty.Add(new QtyEditor { MinQty = 1 });
    }

    private void AddQty(int satuanIndex)
    {
        if (_editor == null) return;
        var list = _editor.Details[satuanIndex].HargaQty;
        var lastMin = list.Count > 0 ? list[^1].MinQty : 0;
        list.Add(new QtyEditor { MinQty = lastMin + 1 });
    }

    private void RemoveQty(int satuanIndex, int qtyIndex)
    {
        if (_editor == null) return;
        var list = _editor.Details[satuanIndex].HargaQty;
        if (qtyIndex < list.Count) list.RemoveAt(qtyIndex);
    }

    private async Task SaveEditorAsync()
    {
        if (_editor == null || _saving) return;

        EnsureSingleDasar(_editor);
        var request = BuildRequest(_editor);
        if (request == null)
        {
            _editorError = "Lengkapi kode, nama, satuan, dan harga terlebih dahulu.";
            return;
        }

        _saving = true;
        _editorError = null;
        try
        {
            var result = _editor.IsEdit
                ? await Api.UpdateAsync(_editor.OriginalKode, request)
                : await Api.CreateAsync(request);

            if (!result.Success)
            {
                _editorError = result.Error;
                return;
            }

            var wasEdit = _editor.IsEdit;
            _editor = null;
            ShowNotice(wasEdit ? "Barang berhasil diubah." : "Barang berhasil ditambahkan.", error: false);
            await LoadAsync();
        }
        finally
        {
            _saving = false;
        }
    }

    private void AskDelete(MasterBarangDto item)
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
            var result = await Api.DeleteAsync(_deleteTarget.KodeBrg);
            if (!result.Success)
            {
                _deleteError = result.Error;
                return;
            }

            _deleteTarget = null;
            ShowNotice("Barang berhasil dihapus.", error: false);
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

    private MasterBarangRequest? BuildRequest(EditorModel editor)
    {
        if (string.IsNullOrWhiteSpace(editor.KodeBrg) || string.IsNullOrWhiteSpace(editor.NamaBrg))
            return null;

        var details = new List<MasterBarangDetailRequest>();

        foreach (var s in editor.Details)
        {
            var satuan = s.Satuan?.Trim() ?? string.Empty;
            if (satuan.Length == 0) return null;
            if (s.Harga == null) return null;

            var req = new MasterBarangDetailRequest
            {
                Satuan = satuan,
                IsiSatuan = s.IsiSatuan,
                SatuanDasar = s.SatuanDasar == 1 ? (sbyte)1 : (sbyte)0,
                Hpp = s.Hpp,
                PL = s.PL,
                Sp = s.Sp,
                B1 = s.B1,
                B2 = s.B2,
                B3 = s.B3,
                Ec = s.Ec,
                Harga = s.Harga,
                Harga2 = s.Harga2,
                Harga3 = s.Harga3,
                PakaiHargaQty = s.PakaiHargaQty == 1 ? (sbyte)1 : (sbyte)0
            };

            if (s.PakaiHargaQty == 1)
            {
                foreach (var q in s.HargaQty)
                {
                    if (q.MinQty > 0)
                    {
                        req.HargaQty.Add(new BarangHargaQtyDto
                        {
                            MinQty = q.MinQty,
                            Harga = q.Harga,
                            Harga2 = q.Harga2,
                            Harga3 = q.Harga3,
                            Keterangan = q.Keterangan?.Trim() ?? string.Empty
                        });
                    }
                }
            }

            details.Add(req);
        }

        if (details.Count == 0) return null;

        return new MasterBarangRequest
        {
            KodeBrg = editor.KodeBrg!.Trim(),
            NamaBrg = editor.NamaBrg!.Trim(),
            Ukuran = editor.Ukuran?.Trim() ?? string.Empty,
            Supplier = editor.Supplier?.Trim() ?? string.Empty,
            Merk = editor.Merk?.Trim() ?? string.Empty,
            Kelompok = editor.Kelompok?.Trim() ?? string.Empty,
            Stok = editor.Stok,
            TglAwal = editor.TglAwal,
            StokAwal = editor.StokAwal,
            Dijual = editor.Dijual,
            Catatan = editor.Catatan?.Trim() ?? string.Empty,
            Foto = editor.Foto?.Trim(),
            Details = details
        };
    }

    private EditorModel MapToEditor(MasterBarangDto item)
    {
        var editor = new EditorModel
        {
            IsEdit = true,
            OriginalKode = item.KodeBrg,
            KodeBrg = item.KodeBrg,
            NamaBrg = item.NamaBrg,
            Ukuran = item.Ukuran,
            Supplier = item.Supplier,
            Merk = item.Merk,
            Kelompok = item.Kelompok,
            Stok = item.Stok,
            TglAwal = item.TglAwal,
            StokAwal = item.StokAwal,
            Dijual = item.Dijual,
            Catatan = item.Catatan == "-" ? string.Empty : item.Catatan,
            Foto = item.Foto
        };

        foreach (var d in item.Details)
        {
            var s = new SatuanEditor
            {
                Satuan = d.Satuan,
                IsiSatuan = d.IsiSatuan,
                SatuanDasar = d.SatuanDasar == 1 ? (sbyte)1 : (sbyte)0,
                Hpp = d.Hpp,
                PL = d.PL,
                Sp = d.Sp,
                B1 = d.B1,
                B2 = d.B2,
                B3 = d.B3,
                Ec = d.Ec,
                Harga = d.Harga,
                Harga2 = d.Harga2,
                Harga3 = d.Harga3,
                PakaiHargaQty = d.PakaiHargaQty == 1 ? (sbyte)1 : (sbyte)0
            };

            foreach (var q in d.HargaQty)
            {
                s.HargaQty.Add(new QtyEditor
                {
                    MinQty = q.MinQty,
                    Harga = q.Harga,
                    Harga2 = q.Harga2,
                    Harga3 = q.Harga3,
                    Keterangan = q.Keterangan
                });
            }

            editor.Details.Add(s);
        }

        if (editor.Details.Count == 0)
            editor.Details.Add(new SatuanEditor { SatuanDasar = 1 });

        return editor;
    }

    private static string GetFotoSrc(string? foto)
    {
        if (string.IsNullOrWhiteSpace(foto)) return string.Empty;
        if (foto.StartsWith("data:image/", StringComparison.OrdinalIgnoreCase)) return foto;

        var mimeType = foto.StartsWith("/9j/", StringComparison.Ordinal) ? "image/jpeg"
            : foto.StartsWith("iVBOR", StringComparison.Ordinal) ? "image/png"
            : foto.StartsWith("R0lGOD", StringComparison.Ordinal) ? "image/gif"
            : foto.StartsWith("UklGR", StringComparison.Ordinal) ? "image/webp"
            : "image/jpeg";

        return $"data:{mimeType};base64,{foto}";
    }

    private static string BuildMeta(MasterBarangDto item)
    {
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(item.Merk) && item.Merk != "-") parts.Add(item.Merk);
        if (!string.IsNullOrWhiteSpace(item.Ukuran) && item.Ukuran != "-") parts.Add(item.Ukuran);
        if (!string.IsNullOrWhiteSpace(item.Supplier) && item.Supplier != "-") parts.Add(item.Supplier);
        return parts.Count > 0 ? string.Join(" \u00B7 ", parts) : item.Kelompok;
    }

    private static string FormatRupiah(decimal? value) =>
        value == null ? "—" : "Rp " + value.Value.ToString("#,##0.##", IdFormat);

    private static string FormatNumber(double? value) =>
        value == null ? "—" : value.Value.ToString("#,##0.##", IdFormat);

    private static readonly NumberFormatInfo IdFormat = new()
    {
        NumberGroupSeparator = ".",
        NumberDecimalSeparator = ","
    };

    private sealed class EditorModel
    {
        public bool IsEdit { get; set; }
        public string OriginalKode { get; set; } = string.Empty;
        public string? KodeBrg { get; set; } = string.Empty;
        public string? NamaBrg { get; set; } = string.Empty;
        public string? Ukuran { get; set; } = string.Empty;
        public string? Supplier { get; set; } = string.Empty;
        public string? Merk { get; set; } = string.Empty;
        public string? Kelompok { get; set; } = string.Empty;
        public double? Stok { get; set; }
        public DateOnly? TglAwal { get; set; }
        public double? StokAwal { get; set; }
        public sbyte Dijual { get; set; } = 1;
        public string? Catatan { get; set; } = string.Empty;
        public string? Foto { get; set; }
        public List<SatuanEditor> Details { get; } = [];
    }

    private sealed class SatuanEditor
    {
        public string? Satuan { get; set; } = string.Empty;
        public double? IsiSatuan { get; set; }
        public sbyte SatuanDasar { get; set; }
        public decimal? Hpp { get; set; }
        public decimal? PL { get; set; }
        public decimal? Sp { get; set; }
        public decimal? B1 { get; set; }
        public decimal? B2 { get; set; }
        public decimal? B3 { get; set; }
        public decimal? Ec { get; set; }
        public decimal? Harga { get; set; }
        public decimal? Harga2 { get; set; }
        public decimal? Harga3 { get; set; }
        public sbyte PakaiHargaQty { get; set; }
        public List<QtyEditor> HargaQty { get; } = [];
    }

    private sealed class QtyEditor
    {
        public double MinQty { get; set; } = 1;
        public decimal? Harga { get; set; }
        public decimal? Harga2 { get; set; }
        public decimal? Harga3 { get; set; }
        public string? Keterangan { get; set; } = string.Empty;
    }
}
