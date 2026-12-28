using JayaSakti.Contracts;
using Microsoft.AspNetCore.Components;
using System.Globalization;

namespace WebApp.Pages;

public partial class BayarTagihan : IDisposable
{
    private static readonly NumberFormatInfo IdFormat = new()
    {
        NumberGroupSeparator = ".",
        NumberDecimalSeparator = ","
    };

    private List<SupplierDto> _suppliers = [];
    private List<NotaRow> _notas = [];
    private string _kdSupplier = string.Empty;
    private DateTime? _tglPelunasan;
    private string _pembayaranDengan = "tunai";
    private string _keterangan = string.Empty;

    private bool _loading;
    private bool _saving;
    private string? _loadError;
    private string? _notice;
    private bool _noticeIsError;
    private bool _disposed;

    private decimal TotalBayar => _notas.Sum(n => n.Bayar);

    protected override async Task OnInitializedAsync()
    {
        var now = DateTime.Now;
        _tglPelunasan = new DateTime(now.Year, now.Month, now.Day, now.Hour, now.Minute, 0);

        await Store.EnsureInitializedAsync();
        await LoadSuppliersAsync();
    }

    public void Dispose()
    {
        _disposed = true;
    }

    private async Task LoadSuppliersAsync()
    {
        var result = await SupplierApi.BrowseAsync(null, 1, 200);
        if (_disposed) return;

        if (result.Success && result.Data != null)
            _suppliers = result.Data.Items;
    }

    private async Task OnSupplierChangeAsync(ChangeEventArgs e)
    {
        _kdSupplier = e.Value?.ToString() ?? string.Empty;
        _notice = null;
        await LoadNotaAsync();
    }

    private async Task LoadNotaAsync()
    {
        _notas = [];
        _loadError = null;

        if (string.IsNullOrWhiteSpace(_kdSupplier))
            return;

        _loading = true;
        try
        {
            var result = await HutangApi.GetNotaBelumLunasAsync(_kdSupplier);
            if (_disposed) return;

            if (!result.Success)
            {
                _loadError = result.Error;
                return;
            }

            if (result.Data != null)
            {
                _notas = result.Data
                    .Select(n => new NotaRow { Nota = n })
                    .ToList();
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

    private void SetBayar(NotaRow row, string? value)
    {
        var bayar = ParseDecimal(value) ?? 0;
        if (bayar < 0) bayar = 0;

        var sisa = row.SisaHutang;
        if (bayar > sisa) bayar = sisa;

        row.Bayar = bayar;
    }

    private void ResetBayar()
    {
        foreach (var row in _notas)
            row.Bayar = 0;
    }

    private async Task SaveAsync()
    {
        if (_saving) return;

        if (string.IsNullOrWhiteSpace(_kdSupplier))
        {
            ShowNotice("Supplier wajib dipilih.", error: true);
            return;
        }

        var items = _notas
            .Where(n => n.Bayar > 0)
            .Select(n => new CreateKartuHutangDetailRequest
            {
                NoNota = n.Nota.NoTran,
                Bayar = n.Bayar
            })
            .ToList();

        if (items.Count == 0)
        {
            ShowNotice("Isi nominal bayar minimal satu nota.", error: true);
            return;
        }

        var request = new CreateKartuHutangRequest
        {
            KodeSupplier = _kdSupplier.Trim(),
            TglPelunasan = _tglPelunasan,
            Keterangan = _keterangan.Trim(),
            PembayaranDengan = _pembayaranDengan.Trim(),
            Details = items
        };

        _saving = true;
        try
        {
            var result = await HutangApi.CreateAsync(request);
            if (_disposed) return;

            if (!result.Success)
            {
                ShowNotice(result.Error ?? "Gagal menyimpan pembayaran.", error: true);
                return;
            }

            var noBukti = result.Data?.NoBukti ?? string.Empty;
            var total = result.Data?.TotalPelunasan ?? items.Sum(i => i.Bayar);
            ShowNotice($"Pembayaran {noBukti} tersimpan. Total dibayar {FormatRupiah(total)}.", error: false);

            _keterangan = string.Empty;
            await LoadNotaAsync();
        }
        finally
        {
            _saving = false;
        }
    }

    private void ShowNotice(string message, bool error)
    {
        _notice = message;
        _noticeIsError = error;
    }

    private static decimal? ParseDecimal(string? value) =>
        decimal.TryParse(value, NumberStyles.Any, IdFormat, out var result) ? result
        : decimal.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out result) ? result : null;

    private static string FormatRupiah(decimal? value) =>
        value == null ? "—" : "Rp " + value.Value.ToString("#,##0.##", IdFormat);

    private sealed class NotaRow
    {
        public required NotaHutangDto Nota { get; init; }
        public decimal Bayar { get; set; }
        public string NoTran => Nota.NoTran;
        public DateTime? Tgl => Nota.Tgl;
        public string NoBukti => Nota.NoBukti;
        public DateOnly? TglJatuhTempo => Nota.TglJatuhTempo;
        public decimal? TotalBeli => Nota.TotalBeli;
        public decimal? SudahBayar => Nota.SudahBayar;
        public decimal SisaHutang => Nota.SisaHutang ?? 0;
        public decimal SisaSetelahBayar => Math.Max(0, SisaHutang - Bayar);
    }
}
