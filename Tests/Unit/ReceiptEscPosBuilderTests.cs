using System.Text;
using Backend.Services;
using JayaSakti.Contracts;
using Xunit;

namespace JayaSakti.Tests;

public class ReceiptEscPosBuilderTests
{
    [Fact]
    public void Build_ProducesEscPosInitAndRightAlignedTotals()
    {
        var receipt = new PrintNotaRequest
        {
            StoreName = "Jaya Sakti 2",
            Invoice = "2026122800001",
            Date = "28-12-2026 10:30",
            Customer = "Umum",
            Items =
            [
                new PrintNotaItem
                {
                    No = 1,
                    Code = "BRG001",
                    Name = "Kabel NYM 2x1.5",
                    Qty = 2,
                    Unit = "Roll",
                    Price = 125000,
                    Total = 250000
                }
            ],
            Total = 250000,
            Discount = 10000,
            GrandTotal = 240000,
            Paid = 250000,
            Change = 10000
        };

        var bytes = ReceiptEscPosBuilder.Build(receipt);
        var text = Encoding.Latin1.GetString(bytes);
        var printable = StripEscCommands(text);

        Assert.StartsWith("\x1B@", text);
        Assert.Contains("Jaya Sakti 2", printable);
        Assert.Contains("2026122800001", printable);
        Assert.Contains("Kabel NYM 2x1.5", printable);

        // Header harus di-center oleh printer (ESC a 1) tanpa spasi manual,
        // agar posisinya tepat di tengah kertas.
        Assert.Matches("\u001B@\u001Ba\u0001\u001BE\u0001Jaya Sakti 2\n", text);
        Assert.Matches("\u001BE\u0000NOTA PENJUALAN\n", text);

        var lines = printable.Split('\n');
        Assert.All(lines.Where(l => l.Length > 0), line => Assert.True(line.Length <= 32, $"Baris melebihi 32 kolom: '{line}'"));

        var grandLine = lines.First(l => l.Contains("GRAND TOTAL"));
        Assert.EndsWith("240.000", grandLine);
        Assert.Equal(32, grandLine.Length);

        var changeLine = lines.First(l => l.Contains("Kembali"));
        Assert.EndsWith("10.000", changeLine);
        Assert.Equal(32, changeLine.Length);
    }

    private static string StripEscCommands(string text) =>
        System.Text.RegularExpressions.Regex.Replace(text, "\x1B[@]|\x1B[aE].", string.Empty);

    [Fact]
    public void Build_LongItemName_IsTruncatedToReceiptWidth()
    {
        var receipt = new PrintNotaRequest
        {
            StoreName = "Toko",
            Invoice = "INV1",
            Date = "01-01-2026 00:00",
            Items =
            [
                new PrintNotaItem
                {
                    No = 1,
                    Name = new string('X', 80),
                    Qty = 1,
                    Unit = "Pcs",
                    Price = 1000,
                    Total = 1000
                }
            ],
            Total = 1000,
            GrandTotal = 1000,
            Paid = 1000
        };

        var text = Encoding.Latin1.GetString(ReceiptEscPosBuilder.Build(receipt));
        var itemLine = text.Split('\n').First(l => l.Contains("1. "));

        Assert.Equal(32, itemLine.Length);
    }
}
