namespace JayaSakti.Contracts;

/// <summary>
/// Response detail item dalam transaksi retail.
/// </summary>
public class JualRetailDetailDto
{
    public long Id { get; set; }
    public short? NoUrut { get; set; }
    public string KodeBrg { get; set; } = string.Empty;
    public double? Qty { get; set; }
    public string Satuan { get; set; } = string.Empty;
    public double? IsiSatuan { get; set; }
    public decimal? Harga { get; set; }
    public decimal? Jumlah { get; set; }
    public decimal? Hpp { get; set; }
    public double? Coli { get; set; }
    public string CatatanSj { get; set; } = string.Empty;
}

/// <summary>
/// Response header transaksi retail (rapi_notar) + detail items.
/// </summary>
public class JualRetailResult
{
    public string Invoice { get; set; } = string.Empty;
    public DateTime TglJual { get; set; }
    public string UserId { get; set; } = string.Empty;
    public string IdCustomer { get; set; } = string.Empty;
    public string KodeSales { get; set; } = string.Empty;
    public decimal? TotalNota { get; set; }
    public decimal? DiskonNota { get; set; }
    public decimal? TotalGrand { get; set; }
    public decimal? TotalHpp { get; set; }
    public decimal? Bayar { get; set; }
    public sbyte? JenisTran { get; set; }
    public sbyte? StatusLunas { get; set; }
    public sbyte? StatusData { get; set; }
    public List<JualRetailDetailDto> Details { get; set; } = new();
}

/// <summary>
/// Request untuk membuat transaksi retail baru.
/// </summary>
public class CreateJualRetailRequest
{
    public string Invoice { get; set; } = string.Empty;
    public DateTime TglJual { get; set; }
    public string UserId { get; set; } = string.Empty;
    public string IdCustomer { get; set; } = "C2007001";
    public string KodeSales { get; set; } = "SL009";
    public decimal? TotalNota { get; set; }
    public decimal? DiskonNota { get; set; }
    public decimal? TotalGrand { get; set; }
    public decimal? TotalHpp { get; set; }
    public decimal? Bayar { get; set; }
    public sbyte? JenisTran { get; set; }
    public sbyte? StatusLunas { get; set; }
    public sbyte? StatusData { get; set; }
    public List<CreateJualRetailDetailRequest> Details { get; set; } = new();
}

/// <summary>
/// Request detail item untuk transaksi retail baru.
/// </summary>
public class CreateJualRetailDetailRequest
{
    public string KodeBrg { get; set; } = string.Empty;
    public double? Qty { get; set; }
    public string Satuan { get; set; } = string.Empty;
    public double? IsiSatuan { get; set; }
    public decimal? Harga { get; set; }
    public decimal? Jumlah { get; set; }
    public decimal? Hpp { get; set; }
    public double? Coli { get; set; }
    public string CatatanSj { get; set; } = string.Empty;
}
