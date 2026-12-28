using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using JayaSakti.Contracts;

namespace Backend.Services;

/// <summary>
/// Mencetak nota langsung ke printer default Windows memakai winspool.drv
/// (raw ESC/POS). Tidak membuka jendela maupun dialog cetak.
/// </summary>
public sealed class WindowsRawReceiptPrinter : IReceiptPrinter
{
    private readonly IConfiguration _configuration;
    private readonly ILogger<WindowsRawReceiptPrinter> _logger;

    public WindowsRawReceiptPrinter(IConfiguration configuration, ILogger<WindowsRawReceiptPrinter> logger)
    {
        _configuration = configuration;
        _logger = logger;
    }

    public Task<PrintNotaResult> PrintNotaAsync(PrintNotaRequest request, CancellationToken cancellationToken = default)
    {
        if (!OperatingSystem.IsWindows())
        {
            return Task.FromResult(new PrintNotaResult
            {
                Success = false,
                Message = "Cetak langsung hanya didukung saat Backend berjalan di Windows."
            });
        }

        try
        {
            var printerName = ResolvePrinterName();
            if (string.IsNullOrWhiteSpace(printerName))
            {
                return Task.FromResult(new PrintNotaResult
                {
                    Success = false,
                    Message = "Tidak ada printer default yang terpasang."
                });
            }

            var data = ReceiptEscPosBuilder.Build(request);
            RawPrinter.Send(printerName, data, $"Nota {request.Invoice}");

            _logger.LogInformation("Nota {Invoice} dicetak ke printer {Printer}", request.Invoice, printerName);
            return Task.FromResult(new PrintNotaResult { Success = true });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Gagal mencetak nota {Invoice}", request.Invoice);
            return Task.FromResult(new PrintNotaResult
            {
                Success = false,
                Message = ex.Message
            });
        }
    }

    private string? ResolvePrinterName()
    {
        var configured = _configuration["Printing:PrinterName"];
        if (!string.IsNullOrWhiteSpace(configured))
            return configured.Trim();

        return RawPrinter.GetDefaultPrinterName();
    }
}

internal static class RawPrinter
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DOC_INFO_1
    {
        [MarshalAs(UnmanagedType.LPWStr)] public string pDocName;
        [MarshalAs(UnmanagedType.LPWStr)] public string? pOutputFile;
        [MarshalAs(UnmanagedType.LPWStr)] public string pDatatype;
    }

    [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool OpenPrinter(string pPrinterName, out IntPtr phPrinter, IntPtr pDefault);

    [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool ClosePrinter(IntPtr hPrinter);

    [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool StartDocPrinter(IntPtr hPrinter, int level, ref DOC_INFO_1 di);

    [DllImport("winspool.drv", SetLastError = true)]
    private static extern bool EndDocPrinter(IntPtr hPrinter);

    [DllImport("winspool.drv", SetLastError = true)]
    private static extern bool StartPagePrinter(IntPtr hPrinter);

    [DllImport("winspool.drv", SetLastError = true)]
    private static extern bool EndPagePrinter(IntPtr hPrinter);

    [DllImport("winspool.drv", SetLastError = true)]
    private static extern bool WritePrinter(IntPtr hPrinter, byte[] pBytes, int dwCount, out int dwWritten);

    [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool GetDefaultPrinter(StringBuilder? pszBuffer, ref int pcchBuffer);

    public static string? GetDefaultPrinterName()
    {
        var size = 0;
        GetDefaultPrinter(null, ref size);
        if (size <= 0) return null;

        var buffer = new StringBuilder(size);
        return GetDefaultPrinter(buffer, ref size) ? buffer.ToString() : null;
    }

    public static void Send(string printerName, byte[] data, string documentName)
    {
        if (!OpenPrinter(printerName, out var hPrinter, IntPtr.Zero))
            throw new Win32Exception(Marshal.GetLastWin32Error(), $"Tidak dapat membuka printer '{printerName}'.");

        try
        {
            var di = new DOC_INFO_1
            {
                pDocName = documentName,
                pOutputFile = null,
                pDatatype = "RAW"
            };

            if (!StartDocPrinter(hPrinter, 1, ref di))
                throw new Win32Exception(Marshal.GetLastWin32Error(), "Gagal memulai dokumen cetak.");

            try
            {
                if (!StartPagePrinter(hPrinter))
                    throw new Win32Exception(Marshal.GetLastWin32Error(), "Gagal memulai halaman cetak.");

                try
                {
                    if (!WritePrinter(hPrinter, data, data.Length, out var written) || written != data.Length)
                        throw new Win32Exception(Marshal.GetLastWin32Error(), "Gagal mengirim data ke printer.");
                }
                finally
                {
                    EndPagePrinter(hPrinter);
                }
            }
            finally
            {
                EndDocPrinter(hPrinter);
            }
        }
        finally
        {
            ClosePrinter(hPrinter);
        }
    }
}
