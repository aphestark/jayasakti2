using JayaSakti.Contracts;

namespace Backend.Services;

/// <summary>
/// Mencetak nota penjualan langsung ke printer (tanpa dialog cetak browser).
/// </summary>
public interface IReceiptPrinter
{
    Task<PrintNotaResult> PrintNotaAsync(PrintNotaRequest request, CancellationToken cancellationToken = default);
}
