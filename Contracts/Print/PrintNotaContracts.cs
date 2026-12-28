namespace JayaSakti.Contracts;

/// <summary>Request cetak nota langsung ke printer default mesin Backend.</summary>
public class PrintNotaRequest
{
    public string StoreName { get; set; } = string.Empty;
    public string Invoice { get; set; } = string.Empty;
    public string Date { get; set; } = string.Empty;
    public string Customer { get; set; } = string.Empty;
    public List<PrintNotaItem> Items { get; set; } = new();
    public decimal Total { get; set; }
    public decimal Discount { get; set; }
    public decimal GrandTotal { get; set; }
    public decimal Paid { get; set; }
    public decimal Change { get; set; }
}

public class PrintNotaItem
{
    public int No { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public double Qty { get; set; }
    public string Unit { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public decimal Total { get; set; }
}

public class PrintNotaResult
{
    public bool Success { get; set; }
    public string? Message { get; set; }
}
