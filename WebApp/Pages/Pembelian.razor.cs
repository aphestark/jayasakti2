using JayaSakti.Contracts;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using WebApp.Services;
using System.Globalization;

namespace WebApp.Pages;

public partial class Pembelian : IDisposable
{
    [Inject] private NavigationManager Navigation { get; set; } = default!;

    /// <summary>Diisi via query string ?noTran=... untuk masuk mode edit.</summary>
    [SupplyParameterFromQuery(Name = "noTran")]
    public string? NoTran { get; set; }

    private const int SearchDebounceMs = 350;
    private const int BarangPageSize = 24;
    private const int BarangSearchMax = 50;

    private static readonly NumberFormatInfo IdFormat = new()
    {
        NumberGroupSeparator = ".",
        NumberDecimalSeparator = ","
    };

    // ── Kartu barang (kanan) ──
    private List<BarangSearchResult> _items = [];
    private string _search = string.Empty;
    private string? _error;
    private bool _loading;
    private CancellationTokenSource? _searchDebounceCts;
    private int _loadVersion;
    private bool _disposed;

    // ── Nota & item (kiri) ──
    private readonly List<CartItem> _cart = [];
    private string _noTran = string.Empty;
    private string _kdSupplier = string.Empty;
    private List<SupplierDto> _suppliers = [];
    private DateTime? _tgl;
    private string _noBukti = string.Empty;
    private int? _top;
    private DateTime? _tglJatuhTempo;
    private decimal _potonganHargaBeli;
    private decimal _potonganTambahan;
    private decimal _totalBiaya;
    private decimal _ppnMasukan;
    private decimal _retur;
    private decimal _sudahBayar;
    private bool _saving;
    private string? _notice;
    private bool _noticeIsError;

    // ── Mode edit (dari History Pembelian) ──
    private bool _isEdit;
    private string _editNoTran = string.Empty;

    private decimal TotalJumlah => _cart.Sum(c => c.JumlahBeli);
    private decimal NilaiNetto => TotalJumlah - _potonganHargaBeli - _potonganTambahan;
    private decimal TotalBeli => NilaiNetto + _totalBiaya + _ppnMasukan;
    private decimal SisaHutang => TotalBeli - _sudahBayar - _retur;

    protected override async Task OnInitializedAsync()
    {
        SetNewDefaults();

        await Store.EnsureInitializedAsync();
        await LoadSuppliersAsync();
        await LoadBarangAsync();
    }

    protected override async Task OnParametersSetAsync()
    {
        var requested = NoTran?.Trim();
        if (string.IsNullOrEmpty(requested))
        {
            // Navigasi ke /pembelian tanpa query = keluar dari mode edit.
            if (_isEdit)
                ResetNota(navigate: false);
            return;
        }

        if (_isEdit && string.Equals(_editNoTran, requested, StringComparison.OrdinalIgnoreCase))
            return;

        await LoadPembelianUntukEditAsync(requested);
    }

    public void Dispose()
    {
        _disposed = true;
        CancelSearchDebounce();
    }

    private void SetNewDefaults()
    {
        var now = DateTime.Now;
        _noTran = string.Empty;
        _tgl = new DateTime(now.Year, now.Month, now.Day, now.Hour, now.Minute, 0);
        _noBukti = string.Empty;
        _top = null;
        _tglJatuhTempo = null;
        _potonganHargaBeli = 0;
        _potonganTambahan = 0;
        _totalBiaya = 0;
        _ppnMasukan = 0;
        _retur = 0;
        _sudahBayar = 0;
    }

    private async Task LoadSuppliersAsync()
    {
        var result = await SupplierApi.BrowseAsync(null, 1, 200);
        if (_disposed) return;
        if (result.Success && result.Data != null)
            _suppliers = result.Data.Items;

        EnsureSupplierOption(_kdSupplier);
    }

    // Pastikan supplier yang sedang terpilih ada di daftar (mis. data lama
    // yang tidak ada lagi di tabel supplier) agar dropdown tetap menampilkannya.
    private void EnsureSupplierOption(string? idSupplier)
    {
        var id = idSupplier?.Trim();
        if (string.IsNullOrEmpty(id)) return;
        if (_suppliers.Any(s => string.Equals(s.IdSupplier, id, StringComparison.OrdinalIgnoreCase)))
            return;

        _suppliers.Insert(0, new SupplierDto { IdSupplier = id, Supplier = id });
    }

    private void HitungJatuhTempo()
    {
        if (_top is > 0 && _tgl.HasValue)
            _tglJatuhTempo = _tgl.Value.Date.AddDays(_top.Value);
    }

    // ── Memuat kartu barang ──────────────────────────────────────────

    private async Task LoadBarangAsync()
    {
        var version = ++_loadVersion;
        _loading = true;
        _error = null;
        try
        {
            // Kosong = browse halaman pertama; ada kata kunci = search.
            if (string.IsNullOrWhiteSpace(_search))
            {
                var result = await BarangApi.BrowseAsync(1, BarangPageSize);
                if (_disposed || version != _loadVersion) return;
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
            else
            {
                var result = await BarangApi.SearchAsync(_search.Trim(), BarangSearchMax);
                if (_disposed || version != _loadVersion) return;
                if (!result.Success)
                {
                    _error = result.Error;
                    _items = [];
                }
                else if (result.Data != null)
                {
                    _items = result.Data;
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
            await LoadBarangAsync();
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
        if (e.Key == "Enter")
        {
            CancelSearchDebounce();
            await LoadBarangAsync();
        }
    }

    // ── Keranjang item ───────────────────────────────────────────────

    private void AddBarang(BarangSearchResult barang)
    {
        var detail = barang.Details.FirstOrDefault(d => d.SatuanDasar == 1)
            ?? barang.Details.FirstOrDefault();
        if (detail == null)
        {
            ShowNotice($"Barang {barang.NamaBrg} belum punya data satuan.", error: true);
            return;
        }

        var existing = _cart.FirstOrDefault(c =>
            c.KodeBrg == barang.KodeBrg && c.Detail.Id == detail.Id);

        if (existing != null)
        {
            existing.Qty += 1;
            return;
        }

        _cart.Add(new CartItem
        {
            Barang = barang,
            Detail = detail,
            KodeBrg = barang.KodeBrg,
            NamaBrg = barang.NamaBrg,
            Qty = 1,
            HargaBeli = detail.Hpp ?? 0,
            HargaJual = detail.Harga ?? 0,
            Potongan = 0
        });
    }

    private void ChangeSatuan(CartItem item, string? value)
    {
        if (!int.TryParse(value, out var id)) return;
        var detail = item.Barang.Details.FirstOrDefault(d => d.Id == id);
        if (detail == null) return;

        item.Detail = detail;
        item.HargaJual = detail.Harga ?? 0;
    }

    private void ChangeQty(CartItem item, string? value)
    {
        item.Qty = ParseDouble(value) ?? 0;
        if (item.Qty < 0) item.Qty = 0;
    }

    private void RemoveItem(int index)
    {
        if (index >= 0 && index < _cart.Count)
            _cart.RemoveAt(index);
    }

    // ── Mode edit (dari History Pembelian) ──────────────────────────

    private async Task LoadPembelianUntukEditAsync(string noTran)
    {
        var result = await PembelianApi.GetByNoTranAsync(noTran);
        if (_disposed) return;

        if (!result.Success || result.Data == null)
        {
            ShowNotice(result.Error ?? $"Transaksi pembelian '{noTran}' tidak ditemukan.", error: true);
            return;
        }

        var data = result.Data;
        _isEdit = true;
        _editNoTran = data.NoTran;
        _noTran = data.NoTran;
        _kdSupplier = data.KdSupplier ?? string.Empty;
        EnsureSupplierOption(_kdSupplier);
        _tgl = data.Tgl;
        _noBukti = data.NoBukti ?? string.Empty;
        _top = data.Top;
        _tglJatuhTempo = data.TglJatuhTempo?.ToDateTime(TimeOnly.MinValue);
        _potonganHargaBeli = data.PotonganHargaBeli ?? 0;
        _potonganTambahan = data.PotonganTambahan ?? 0;
        _totalBiaya = data.TotalBiaya ?? 0;
        _ppnMasukan = data.PpnMasukan ?? 0;
        _retur = data.Retur ?? 0;
        _sudahBayar = data.SudahBayar ?? 0;

        _cart.Clear();
        foreach (var detail in data.Details.OrderBy(d => d.Urut))
        {
            if (string.IsNullOrWhiteSpace(detail.KodeBrg)) continue;
            await AddExistingDetailAsync(detail);
            if (_disposed) return;
        }

        ShowNotice($"Mode edit transaksi {data.NoTran}. Ubah data lalu klik Simpan Perubahan.", error: false);
    }

    private async Task AddExistingDetailAsync(PembelianDetailDto d)
    {
        var kode = d.KodeBrg.Trim();
        BarangSearchResult? barang = null;

        var masterResult = await BarangApi.SearchAsync(kode, 20);
        if (masterResult.Success && masterResult.Data != null)
            barang = masterResult.Data.FirstOrDefault(b =>
                string.Equals(b.KodeBrg, kode, StringComparison.OrdinalIgnoreCase));

        if (barang == null)
        {
            barang = new BarangSearchResult { KodeBrg = kode, NamaBrg = string.IsNullOrWhiteSpace(d.NamaBrg) ? kode : d.NamaBrg };
            barang.Details.Add(new BarangDetailDto
            {
                Satuan = d.Satuan,
                IsiSatuan = d.IsiSatuan,
                Harga = d.HargaJual,
                Hpp = d.HargaBeli
            });
        }

        var satuan = d.Satuan?.Trim() ?? string.Empty;
        var source = barang.Details.FirstOrDefault(x =>
                string.Equals(x.Satuan, satuan, StringComparison.OrdinalIgnoreCase))
            ?? barang.Details.FirstOrDefault();

        if (source == null)
        {
            source = new BarangDetailDto { Satuan = satuan, IsiSatuan = d.IsiSatuan };
            barang.Details.Add(source);
        }

        // Pakai satuan & isi satuan yang tersimpan di transaksi agar stok tidak berubah bila
        // master barang sudah diubah setelah transaksi dibuat.
        var stored = new BarangDetailDto
        {
            Id = source.Id,
            Satuan = string.IsNullOrEmpty(satuan) ? source.Satuan : satuan,
            IsiSatuan = d.IsiSatuan ?? source.IsiSatuan,
            SatuanDasar = source.SatuanDasar,
            Hpp = source.Hpp,
            Harga = source.Harga,
            Harga2 = source.Harga2,
            Harga3 = source.Harga3,
            PakaiHargaQty = source.PakaiHargaQty,
            HargaQty = source.HargaQty
        };

        if (!barang.Details.Any(x => x.Id == stored.Id))
            barang.Details.Add(stored);

        _cart.Add(new CartItem
        {
            Barang = barang,
            Detail = stored,
            KodeBrg = kode,
            NamaBrg = barang.NamaBrg,
            Qty = d.Qty ?? 0,
            HargaBeli = d.HargaBeli ?? 0,
            HargaJual = d.HargaJual ?? 0,
            Potongan = d.Potongan ?? 0
        });
    }

    // ── Simpan transaksi ─────────────────────────────────────────────

    private async Task SaveAsync()
    {
        if (_saving || _cart.Count == 0) return;

        if (_cart.Any(i => i.Qty <= 0))
        {
            ShowNotice("Qty setiap item harus lebih besar dari 0.", error: true);
            return;
        }

        var request = new CreatePembelianRequest
        {
            NoTran = _isEdit ? _editNoTran : _noTran.Trim(),
            KdSupplier = _kdSupplier?.Trim() ?? string.Empty,
            Tgl = _tgl,
            NoBukti = _noBukti.Trim(),
            PotonganHargaBeli = _potonganHargaBeli,
            PotonganTambahan = _potonganTambahan,
            Retur = _retur,
            SudahBayar = _sudahBayar,
            Top = _top,
            TglJatuhTempo = _tglJatuhTempo.HasValue
                ? DateOnly.FromDateTime(_tglJatuhTempo.Value)
                : null,
            TotalBiaya = _totalBiaya,
            PpnMasukan = _ppnMasukan,
            Details = _cart.Select(c => new CreatePembelianDetailRequest
            {
                KodeBrg = c.KodeBrg,
                Qty = c.Qty,
                Satuan = c.Detail.Satuan,
                IsiSatuan = c.Detail.IsiSatuan,
                HargaJual = c.HargaJual,
                Potongan = c.Potongan,
                HargaBeli = c.HargaBeli
            }).ToList()
        };

        _saving = true;
        try
        {
            PembelianApiResult<PembelianDto> result;
            if (_isEdit)
                result = await PembelianApi.UpdateAsync(_editNoTran, request);
            else
                result = await PembelianApi.CreateAsync(request);

            if (!result.Success)
            {
                ShowNotice(result.Error ?? "Gagal menyimpan transaksi pembelian.", error: true);
                return;
            }

            var savedNo = result.Data?.NoTran ?? (_isEdit ? _editNoTran : request.NoTran);
            if (_isEdit)
            {
                _notice = $"Transaksi pembelian {savedNo} berhasil diubah.";
                _noticeIsError = false;
                Navigation.NavigateTo("/pembelian/history");
                return;
            }

            ShowNotice($"Transaksi pembelian {savedNo} tersimpan. Stok barang bertambah dan tercatat di kartu stok.", error: false);
            ResetNota(navigate: false);
        }
        finally
        {
            _saving = false;
        }
    }

    private void ResetNota()
    {
        ResetNota(navigate: true);
    }

    private void ResetNota(bool navigate)
    {
        _cart.Clear();
        _kdSupplier = string.Empty;
        SetNewDefaults();

        var wasEdit = _isEdit;
        _isEdit = false;
        _editNoTran = string.Empty;

        if (wasEdit && navigate)
            Navigation.NavigateTo("/pembelian");
    }

    private void ShowNotice(string message, bool error)
    {
        _notice = message;
        _noticeIsError = error;
    }

    private static double? ParseDouble(string? value) =>
        double.TryParse(value, NumberStyles.Any, IdFormat, out var result) ? result
        : double.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out result) ? result : null;

    private static decimal? ParseDecimal(string? value) =>
        decimal.TryParse(value, NumberStyles.Any, IdFormat, out var result) ? result
        : decimal.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out result) ? result : null;

    private static string FormatRupiah(decimal? value) =>
        value == null ? "—" : "Rp " + value.Value.ToString("#,##0.##", IdFormat);

    private static string FormatNumber(double? value) =>
        value == null ? "—" : value.Value.ToString("#,##0.##", IdFormat);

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

    private static string BuildMeta(BarangSearchResult item)
    {
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(item.Merk) && item.Merk != "-") parts.Add(item.Merk);
        if (!string.IsNullOrWhiteSpace(item.Ukuran) && item.Ukuran != "-") parts.Add(item.Ukuran);
        return string.Join(" · ", parts);
    }

    private sealed class CartItem
    {
        public required BarangSearchResult Barang { get; init; }
        public required BarangDetailDto Detail { get; set; }
        public required string KodeBrg { get; init; }
        public required string NamaBrg { get; init; }
        public double Qty { get; set; }
        public decimal HargaBeli { get; set; }
        public decimal Potongan { get; set; }
        public decimal HargaJual { get; set; }

        public decimal JumlahBeli => (decimal)Qty * HargaBeli - Potongan;

        /// <summary>Jumlah stok yang bertambah di rapi_brg (qty × isi satuan).</summary>
        public double StokBertambah
        {
            get
            {
                var factor = Detail.IsiSatuan.GetValueOrDefault(1);
                if (factor <= 0) factor = 1;
                return Qty * factor;
            }
        }
    }
}
