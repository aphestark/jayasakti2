using JayaSakti.Contracts;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Web;
using WebApp.Services;
using System.Globalization;

namespace WebApp.Pages;

public partial class Penjualan : IDisposable
{
    [Inject] private AuthenticationStateProvider AuthStateProvider { get; set; } = default!;
    [Inject] private NavigationManager Navigation { get; set; } = default!;

    /// <summary>Diisi via query string ?invoice=... untuk masuk mode edit.</summary>
    [SupplyParameterFromQuery(Name = "invoice")]
    public string? Invoice { get; set; }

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
    private string _invoice = string.Empty;
    private DateTime _tglJual = DateTime.Today;
    private string _idCustomer = string.Empty;
    private List<CustomerDto> _customers = [];
    private string _kodeSales = string.Empty;
    private sbyte _jenisTran = 1;
    private int? _jenisBayarId;
    private List<JenisBayarDto> _jenisBayar = [];
    private decimal _diskon;
    private decimal _bayar;
    private bool _saving;
    private string? _notice;
    private bool _noticeIsError;

    // ── Mode edit (dari History Penjualan) ──
    private bool _isEdit;
    private string _editInvoice = string.Empty;
    private int _syntheticDetailId = -1;

    private decimal TotalNota => _cart.Sum(c => c.Jumlah);
    private decimal TotalGrand => Math.Max(0, TotalNota - _diskon);
    private decimal Kembalian => _bayar - TotalGrand;

    protected override async Task OnInitializedAsync()
    {
        var state = await AuthStateProvider.GetAuthenticationStateAsync();
        _kodeSales = state.User.Identity?.Name ?? string.Empty;

        await Store.EnsureInitializedAsync();
        await LoadJenisBayarAsync();
        await LoadCustomersAsync();
        await LoadBarangAsync();
    }

    protected override async Task OnParametersSetAsync()
    {
        var requested = Invoice?.Trim();
        if (string.IsNullOrEmpty(requested))
        {
            // Navigasi ke /penjualan tanpa query = keluar dari mode edit.
            if (_isEdit)
                ResetNota(navigate: false);
            return;
        }

        if (_isEdit && string.Equals(_editInvoice, requested, StringComparison.OrdinalIgnoreCase))
            return;

        await LoadPenjualanUntukEditAsync(requested);
    }

    public void Dispose()
    {
        _disposed = true;
        CancelSearchDebounce();
    }

    private async Task LoadJenisBayarAsync()
    {
        var result = await JenisBayarApi.BrowseAsync(null, 1, 200);
        if (result.Success && result.Data != null)
            _jenisBayar = result.Data.Items;
    }

    private async Task LoadCustomersAsync()
    {
        var result = await CustomerApi.BrowseAsync(null, 1, 200);
        if (result.Success && result.Data != null)
            _customers = result.Data.Items;

        EnsureCustomerOption(_idCustomer);
    }

    // Pastikan customer yang sedang terpilih ada di daftar (mis. data lama
    // yang tidak ada lagi di tabel customer) agar dropdown tetap menampilkannya.
    private void EnsureCustomerOption(string? idCustomer)
    {
        var id = idCustomer?.Trim();
        if (string.IsNullOrEmpty(id)) return;
        if (_customers.Any(c => string.Equals(c.IdCustomer, id, StringComparison.OrdinalIgnoreCase)))
            return;

        _customers.Add(new CustomerDto { IdCustomer = id, Nama = id });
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
            // Keduanya memakai IMemoryCache di BarangService backend.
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
        var detail = barang.Details.FirstOrDefault(d => d.SatuanDasar == 1) ?? barang.Details.FirstOrDefault();
        if (detail == null) return;

        var existing = _cart.FirstOrDefault(c =>
            c.KodeBrg == barang.KodeBrg && c.Detail.Id == detail.Id);

        if (existing != null)
        {
            existing.Qty += 1;
            existing.Harga = HargaJenis(detail, existing.Qty, existing.JenisHarga) ?? existing.Harga;
            return;
        }

        _cart.Add(new CartItem
        {
            Barang = barang,
            Detail = detail,
            KodeBrg = barang.KodeBrg,
            NamaBrg = barang.NamaBrg,
            Qty = 1,
            Harga = detail.HargaUntuk(1) ?? 0,
            Hpp = detail.Hpp ?? 0
        });
    }

    private void ChangeSatuan(CartItem item, string? value)
    {
        if (!int.TryParse(value, out var id)) return;
        var detail = item.Barang.Details.FirstOrDefault(d => d.Id == id);
        if (detail == null) return;

        item.Detail = detail;
        item.Harga = HargaJenis(detail, item.Qty, item.JenisHarga) ?? 0;
        item.Hpp = detail.Hpp ?? 0;
    }

    private void ChangeQty(CartItem item, string? value)
    {
        item.Qty = ParseDouble(value) ?? 0;
        if (item.Qty < 0) item.Qty = 0;
        item.Harga = HargaJenis(item.Detail, item.Qty, item.JenisHarga) ?? item.Harga;
    }

    private void ChangeHarga(CartItem item, string? value)
    {
        item.Harga = ParseDecimal(value) ?? 0;
        if (item.Harga < 0) item.Harga = 0;
    }

    // ── Ganti jenis harga (dialog SfDialog) ──────────────────────────
    private bool _jenisHargaVisible;
    private CartItem? _jenisHargaItem;
    private int _jenisHargaPilih = 1;

    private static string LabelJenisHarga(int jenis) => jenis switch
    {
        2 => "Harga 2 · Instalatir",
        3 => "Harga 3 · Grosir",
        _ => "Harga 1 · Normal"
    };

    private static decimal? HargaJenis(BarangDetailDto detail, double qty, int jenis) => jenis switch
    {
        2 => detail.Harga2 ?? detail.HargaUntuk(qty),
        3 => detail.Harga3 ?? detail.HargaUntuk(qty),
        _ => detail.HargaUntuk(qty)
    };

    private void BukaDialogJenisHarga(CartItem item)
    {
        _jenisHargaItem = item;
        _jenisHargaPilih = item.JenisHarga;
        _jenisHargaVisible = true;
    }

    private void PilihJenisHarga()
    {
        if (_jenisHargaItem != null)
        {
            _jenisHargaItem.JenisHarga = _jenisHargaPilih;
            _jenisHargaItem.Harga = HargaJenis(_jenisHargaItem.Detail, _jenisHargaItem.Qty, _jenisHargaPilih) ?? 0;
        }
        _jenisHargaVisible = false;
        _jenisHargaItem = null;
    }

    private void BatalDialogJenisHarga()
    {
        _jenisHargaVisible = false;
        _jenisHargaItem = null;
    }

    private void RemoveItem(int index)
    {
        if (index >= 0 && index < _cart.Count)
            _cart.RemoveAt(index);
    }

    // ── Mode edit (dari History Penjualan) ──────────────────────────

    private async Task LoadPenjualanUntukEditAsync(string invoice)
    {
        var result = await PenjualanApi.GetByInvoiceAsync(invoice);
        if (_disposed) return;

        if (!result.Success || result.Data == null)
        {
            ShowNotice(result.Error ?? $"Transaksi dengan invoice '{invoice}' tidak ditemukan.", error: true);
            return;
        }

        var data = result.Data;
        _isEdit = true;
        _editInvoice = data.Invoice;
        _invoice = data.Invoice;
        _tglJual = data.TglJual;
        _idCustomer = data.IdCustomer;
        EnsureCustomerOption(_idCustomer);
        _jenisTran = data.JenisTran ?? 1;
        _jenisBayarId = data.JenisBayar;
        _diskon = data.DiskonNota ?? 0;
        _bayar = data.Bayar ?? 0;

        _cart.Clear();
        foreach (var detail in data.Details.OrderBy(d => d.NoUrut ?? short.MaxValue))
        {
            if (string.IsNullOrWhiteSpace(detail.KodeBrg)) continue;
            _cart.Add(await BuildCartItemAsync(detail));
            if (_disposed) return;
        }

        ShowNotice($"Mode edit transaksi {data.Invoice}. Ubah data lalu klik Simpan Perubahan.", error: false);
    }

    private async Task<CartItem> BuildCartItemAsync(PenjualanDetailDto d)
    {
        var kode = d.KodeBrg.Trim();
        BarangSearchResult? barang = null;

        var masterResult = await MasterBarangApi.GetByKodeAsync(kode);
        if (masterResult.Success && masterResult.Data != null)
        {
            var m = masterResult.Data;
            barang = new BarangSearchResult
            {
                KodeBrg = m.KodeBrg,
                NamaBrg = m.NamaBrg,
                Ukuran = m.Ukuran,
                Merk = m.Merk,
                Kelompok = m.Kelompok,
                Supplier = m.Supplier,
                Stok = m.Stok,
                Catatan = m.Catatan,
                Foto = m.Foto,
                Details = m.Details.ToList()
            };
        }

        barang ??= new BarangSearchResult { KodeBrg = kode, NamaBrg = kode, Details = [] };

        var satuan = d.Satuan?.Trim() ?? string.Empty;
        var match = barang.Details.FirstOrDefault(x =>
                string.Equals(x.Satuan, satuan, StringComparison.OrdinalIgnoreCase))
            ?? barang.Details.FirstOrDefault();

        // Nilai satuan/isi satuan mengikuti nota tersimpan supaya perhitungan
        // stok (qty x isi satuan) tidak berubah bila master barang sudah diubah.
        var detail = new BarangDetailDto
        {
            Id = match?.Id ?? _syntheticDetailId--,
            Satuan = satuan.Length > 0 ? satuan : match?.Satuan ?? string.Empty,
            IsiSatuan = d.IsiSatuan ?? match?.IsiSatuan,
            SatuanDasar = match?.SatuanDasar,
            Hpp = match?.Hpp,
            Harga = d.Harga ?? match?.Harga,
            Harga2 = match?.Harga2,
            Harga3 = match?.Harga3,
            PakaiHargaQty = match?.PakaiHargaQty,
            HargaQty = match?.HargaQty ?? []
        };

        if (!barang.Details.Any(x => x.Id == detail.Id))
            barang.Details.Add(detail);

        return new CartItem
        {
            Barang = barang,
            Detail = detail,
            KodeBrg = kode,
            NamaBrg = barang.NamaBrg,
            Qty = d.Qty ?? 0,
            Harga = d.Harga ?? 0,
            Hpp = d.Hpp ?? 0
        };
    }

    // ── Simpan transaksi ─────────────────────────────────────────────

    private async Task SaveAsync()
    {
        if (_saving || _cart.Count == 0) return;

        var state = await AuthStateProvider.GetAuthenticationStateAsync();
        var userId = state.User.Identity?.Name ?? string.Empty;

        var request = new CreatePenjualanRequest
        {
            Invoice = string.Empty,
            TglJual = _tglJual,
            UserId = userId,
            IdCustomer = string.IsNullOrWhiteSpace(_idCustomer) ? "RETAIL" : _idCustomer.Trim(),
            KodeSales = string.IsNullOrWhiteSpace(_kodeSales) ? "COBA" : _kodeSales.Trim(),
            TotalNota = TotalNota,
            DiskonNota = _diskon,
            TotalGrand = TotalGrand,
            TotalHpp = _cart.Sum(c => (decimal)(c.Qty) * c.Hpp),
            Bayar = _bayar,
            JenisTran = _jenisTran,
            JenisBayar = _jenisBayarId,
            StatusLunas = _bayar >= TotalGrand ? (sbyte)1 : (sbyte)0,
            StatusData = 1,
            Details = _cart.Select(c => new CreatePenjualanDetailRequest
            {
                KodeBrg = c.KodeBrg,
                Qty = c.Qty,
                Satuan = c.Detail.Satuan,
                IsiSatuan = c.Detail.IsiSatuan,
                Harga = c.Harga,
                Jumlah = c.Jumlah,
                Hpp = c.Hpp
            }).ToList()
        };

        _saving = true;
        try
        {
            PenjualanApiResult<PenjualanResult> result;
            if (_isEdit)
                result = await PenjualanApi.UpdateAsync(_editInvoice, request);
            else
                result = await PenjualanApi.CreateAsync(request);

            if (!result.Success)
            {
                ShowNotice(result.Error ?? "Gagal menyimpan transaksi.", error: true);
                return;
            }

            var savedInvoice = result.Data?.Invoice ?? (_isEdit ? _editInvoice : request.Invoice);
            var printError = await PrintNota32Async(savedInvoice, request);
            if (_isEdit)
            {
                _notice = printError == null
                    ? $"Transaksi {savedInvoice} berhasil diubah."
                    : $"Transaksi {savedInvoice} berhasil diubah, tapi gagal mencetak nota: {printError}";
                _noticeIsError = printError != null;
                Navigation.NavigateTo("/penjualan/history");
                return;
            }

            ShowNotice(printError == null
                ? $"Transaksi {savedInvoice} tersimpan."
                : $"Transaksi {savedInvoice} tersimpan, tapi gagal mencetak nota: {printError}",
                error: printError != null);
            ResetNota(navigate: false);
        }
        finally
        {
            _saving = false;
        }
    }

    private async Task<string?> PrintNota32Async(string invoice, CreatePenjualanRequest request)
    {
        var customerName = _customers.FirstOrDefault(c => string.Equals(c.IdCustomer, request.IdCustomer, StringComparison.OrdinalIgnoreCase))?.Nama
            ?? request.IdCustomer;

        var receipt = new PrintNotaRequest
        {
            StoreName = Store.StoreName,
            Invoice = invoice,
            Date = request.TglJual.ToString("dd-MM-yyyy HH:mm"),
            Customer = customerName,
            Items = request.Details.Select((item, index) => new PrintNotaItem
            {
                No = index + 1,
                Code = item.KodeBrg,
                Name = _cart.ElementAtOrDefault(index)?.NamaBrg ?? item.KodeBrg,
                Qty = item.Qty ?? 0,
                Unit = item.Satuan,
                Price = item.Harga ?? 0,
                Total = item.Jumlah ?? 0
            }).ToList(),
            Total = request.TotalNota ?? 0,
            Discount = request.DiskonNota ?? 0,
            GrandTotal = request.TotalGrand ?? 0,
            Paid = request.Bayar ?? 0,
            Change = (request.Bayar ?? 0) - (request.TotalGrand ?? 0)
        };

        // Cetak langsung ke printer default mesin Backend (tanpa dialog browser).
        return await PrintApi.PrintNotaAsync(receipt);
    }

    private void ResetNota()
    {
        ResetNota(navigate: true);
    }

    private void ResetNota(bool navigate)
    {
        _cart.Clear();
        _invoice = string.Empty;
        _tglJual = DateTime.Today;
        _diskon = 0;
        _bayar = 0;

        var wasEdit = _isEdit;
        _isEdit = false;
        _editInvoice = string.Empty;

        if (wasEdit && navigate)
            Navigation.NavigateTo("/penjualan");
    }

    private void ShowNotice(string message, bool error)
    {
        _notice = message;
        _noticeIsError = error;
    }

    private static double? ParseDouble(string? value) =>
        double.TryParse(value, NumberStyles.Any, IdFormat, out var result) ? result : null;

    private static decimal? ParseDecimal(string? value) =>
        decimal.TryParse(value, NumberStyles.Any, IdFormat, out var result) ? result : null;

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
        public double Qty { get; set; } = 1;
        public decimal Harga { get; set; }
        public int JenisHarga { get; set; } = 1;
        public decimal Hpp { get; set; }
        public decimal Jumlah => (decimal)Qty * Harga;
    }
}
