namespace JayaSakti.Contracts;

/// <summary>
/// Response detail item dalam transaksi penjualan.
/// </summary>
public class PenjualanDetailDto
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
/// Response header transaksi penjualan + detail items.
/// </summary>
public class PenjualanResult
{
    public string Invoice { get; set; } = string.Empty;
    public DateTime TglJual { get; set; }
    public DateTime? TglJatuhTempo { get; set; }
    public string UserId { get; set; } = string.Empty;
    public string IdCustomer { get; set; } = string.Empty;
    public string KodeSales { get; set; } = string.Empty;
    public decimal? TotalNota { get; set; }
    public decimal? DiskonNota { get; set; }
    public decimal? TotalGrand { get; set; }
    public decimal? TotalHpp { get; set; }
    public decimal? Bayar { get; set; }
    public sbyte? JenisTran { get; set; }
    public int? JenisBayar { get; set; }
    public sbyte? StatusLunas { get; set; }
    public sbyte? StatusData { get; set; }
    public DateTime? TglBayar { get; set; }
    public List<PenjualanDetailDto> Details { get; set; } = new();
}

/// <summary>
/// Request untuk membuat transaksi penjualan baru.
/// </summary>
public class CreatePenjualanRequest
{
    public string Invoice { get; set; } = string.Empty;
    public DateTime TglJual { get; set; }
    public DateTime? TglJatuhTempo { get; set; }
    public string UserId { get; set; } = string.Empty;
    public string IdCustomer { get; set; } = "C2007001";
    public string KodeSales { get; set; } = string.Empty;
    public decimal? TotalNota { get; set; }
    public decimal? DiskonNota { get; set; }
    public decimal? TotalGrand { get; set; }
    public decimal? TotalHpp { get; set; }
    public decimal? Bayar { get; set; }
    public sbyte? JenisTran { get; set; }
    public int? JenisBayar { get; set; }
    public sbyte? StatusLunas { get; set; }
    public sbyte? StatusData { get; set; }
    public DateTime? TglBayar { get; set; }
    public List<CreatePenjualanDetailRequest> Details { get; set; } = new();
}

/// <summary>
/// Request detail item untuk transaksi penjualan baru.
/// </summary>
public class CreatePenjualanDetailRequest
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

/// <summary>
/// Item omzet penjualan per jenis bayar (untuk grafik pie).
/// </summary>
public class OmzetPenjualanItem
{
    public int? JenisBayarId { get; set; }
    public string Nama { get; set; } = string.Empty;
    public decimal Total { get; set; }
    public int JumlahNota { get; set; }
}
