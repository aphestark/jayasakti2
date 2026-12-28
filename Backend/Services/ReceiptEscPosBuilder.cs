using System.Globalization;
using System.Text;
using JayaSakti.Contracts;

namespace Backend.Services;

/// <summary>
/// Menyusun nota thermal 58mm (32 kolom) dalam format ESC/POS.
/// Semua baris nominal dibuat rata kanan dengan lebar tetap agar hasil cetak
/// konsisten di printer thermal.
/// </summary>
public static class ReceiptEscPosBuilder
{
    private const int Width = 32;
    private const char Esc = '\x1B';

    private static readonly NumberFormatInfo IdFormat = new()
    {
        NumberGroupSeparator = ".",
        NumberDecimalSeparator = ","
    };

    public static byte[] Build(PrintNotaRequest receipt)
    {
        var sb = new StringBuilder();

        // Inisialisasi printer, lalu header rata tengah + tebal.
        // Centering diserahkan sepenuhnya ke printer (ESC a 1) agar posisi
        // selalu tepat di tengah kertas, apa pun lebar cetak printernya.
        // Jangan tambah spasi manual: printer akan men-center teks yang sudah
        // berisi spasi sehingga hasilnya bergeser ke kanan.
        sb.Append(Esc).Append('@');
        sb.Append(Esc).Append('a').Append((char)1);
        sb.Append(Esc).Append('E').Append((char)1);
        AppendLine(sb, Truncate(receipt.StoreName, Width));
        sb.Append(Esc).Append('E').Append((char)0);
        AppendLine(sb, "NOTA PENJUALAN");
        sb.Append(Esc).Append('a').Append((char)0);
        AppendLine(sb, new string('-', Width));

        AppendLine(sb, $"No   : {receipt.Invoice}");
        AppendLine(sb, $"Tgl  : {receipt.Date}");
        if (!string.IsNullOrWhiteSpace(receipt.Customer))
            AppendLine(sb, $"Cust : {receipt.Customer}");

        AppendLine(sb, new string('-', Width));

        foreach (var item in receipt.Items)
        {
            AppendLine(sb, Truncate($"{item.No}. {item.Name}", Width));
            var left = $"{FormatQty(item.Qty)} {item.Unit} x {FormatMoney(item.Price)}";
            AppendLine(sb, TwoColumns(left, FormatMoney(item.Total)));
        }

        AppendLine(sb, new string('-', Width));
        AppendLine(sb, TwoColumns("Total Qty", FormatQty(receipt.Items.Sum(i => i.Qty))));
        AppendLine(sb, TwoColumns("Total", FormatMoney(receipt.Total)));
        if (receipt.Discount > 0)
            AppendLine(sb, TwoColumns("Diskon", "-" + FormatMoney(receipt.Discount)));

        sb.Append(Esc).Append('E').Append((char)1);
        AppendLine(sb, TwoColumns("GRAND TOTAL", FormatMoney(receipt.GrandTotal)));
        sb.Append(Esc).Append('E').Append((char)0);
        AppendLine(sb, TwoColumns("Bayar", FormatMoney(receipt.Paid)));
        AppendLine(sb, TwoColumns("Kembali", FormatMoney(receipt.Change)));

        AppendLine(sb, new string('-', Width));
        sb.Append(Esc).Append('a').Append((char)1);
        AppendLine(sb, "Terima kasih");
        AppendLine(sb, "atas kepercayaannya");
        sb.Append(Esc).Append('a').Append((char)0);

        // Beri jarak agar kertas mudah disobek.
        AppendLine(sb, string.Empty);
        AppendLine(sb, string.Empty);
        AppendLine(sb, string.Empty);

        return Encoding.Latin1.GetBytes(sb.ToString());
    }

    private static void AppendLine(StringBuilder sb, string line)
    {
        sb.Append(line);
        sb.Append('\n');
    }

    private static string Truncate(string? text, int max)
    {
        var value = text ?? string.Empty;
        return value.Length <= max ? value : value[..max];
    }

    private static string TwoColumns(string left, string right)
    {
        var rightText = Truncate(right, Width);
        var maxLeft = Width - rightText.Length - 1;
        if (maxLeft < 0) return rightText;

        var leftText = Truncate(left, maxLeft);
        var spaces = Width - leftText.Length - rightText.Length;
        return leftText + new string(' ', Math.Max(1, spaces)) + rightText;
    }

    private static string FormatMoney(decimal value) => value.ToString("#,##0", IdFormat);

    private static string FormatQty(double value) => value.ToString("#,##0.##", IdFormat);
}
