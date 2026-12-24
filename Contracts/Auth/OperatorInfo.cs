namespace JayaSakti.Contracts;

/// <summary>
/// Informasi operator/sales yang berhasil login (tanpa password).
/// </summary>
public class OperatorInfo
{
    public string UserId { get; set; } = string.Empty;

    /// <summary>Nama sales (dari kolom customer) atau userid untuk operator.</summary>
    public string Nama { get; set; } = string.Empty;
    public int? Hak { get; set; }
    public sbyte? AreaTran { get; set; }

    /// <summary>Label area transaksi: 1=Grosir, 2=Retail, 3=Semua.</summary>
    public string AreaLabel => AreaTran switch
    {
        1 => "Grosir",
        2 => "Retail",
        3 => "Semua",
        _ => "-"
    };
}
