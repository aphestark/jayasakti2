namespace JayaSakti.Contracts;

/// <summary>
/// Satu barang pada halaman Master Barang (header rapi_brg + detail per satuan).
/// Mendukung multi satuan, 1 harga per satuan, dan qty break.
/// </summary>
public class MasterBarangDto
{
    public string KodeBrg { get; set; } = string.Empty;
    public string NamaBrg { get; set; } = string.Empty;
    public string Ukuran { get; set; } = string.Empty;
    public string Supplier { get; set; } = string.Empty;
    public string Merk { get; set; } = string.Empty;
    public string Kelompok { get; set; } = string.Empty;
    public double? Stok { get; set; }
    public DateOnly? TglAwal { get; set; }
    public double? StokAwal { get; set; }

    /// <summary>1 = dijual (tampil di kasir).</summary>
    public sbyte Dijual { get; set; } = 1;

    public string Catatan { get; set; } = string.Empty;

    /// <summary>Gambar barang sebagai Base64 tanpa prefix data URI.</summary>
    public string? Foto { get; set; }

    public List<BarangDetailDto> Details { get; set; } = new();
}

/// <summary>Detail satu satuan barang pada request simpan master barang.</summary>
public class MasterBarangDetailRequest
{
    public string Satuan { get; set; } = string.Empty;
    public double? IsiSatuan { get; set; }

    /// <summary>1 = satuan dasar (acuan stok).</summary>
    public sbyte SatuanDasar { get; set; }

    public decimal? Hpp { get; set; }
    public decimal? PL { get; set; }
    public decimal? Sp { get; set; }
    public decimal? B1 { get; set; }
    public decimal? B2 { get; set; }
    public decimal? B3 { get; set; }
    public decimal? Ec { get; set; }
    public decimal? Harga { get; set; }

    /// <summary>Harga jual level 2 (grosir).</summary>
    public decimal? Harga2 { get; set; }

    /// <summary>Harga jual level 3 (distributor/borongan).</summary>
    public decimal? Harga3 { get; set; }

    /// <summary>1 = pakai harga sesuai qty (qty break) di HargaQty.</summary>
    public sbyte PakaiHargaQty { get; set; }

    public List<BarangHargaQtyDto> HargaQty { get; set; } = new();
}

/// <summary>Request simpan (create/update) satu barang master.</summary>
public class MasterBarangRequest
{
    public string KodeBrg { get; set; } = string.Empty;
    public string NamaBrg { get; set; } = string.Empty;
    public string Ukuran { get; set; } = string.Empty;
    public string Supplier { get; set; } = string.Empty;
    public string Merk { get; set; } = string.Empty;
    public string Kelompok { get; set; } = string.Empty;
    public double? Stok { get; set; }
    public DateOnly? TglAwal { get; set; }
    public double? StokAwal { get; set; }
    public sbyte Dijual { get; set; } = 1;
    public string Catatan { get; set; } = string.Empty;

    /// <summary>Gambar barang sebagai Base64 tanpa prefix data URI.</summary>
    public string? Foto { get; set; }

    public List<MasterBarangDetailRequest> Details { get; set; } = new();
}

/// <summary>Hasil import master barang dari file Excel template.</summary>
public class MasterBarangImportResult
{
    public int TotalBarang { get; set; }
    public int Created { get; set; }
    public int Updated { get; set; }
    public List<MasterBarangImportError> Errors { get; set; } = new();
}

/// <summary>Satu kesalahan pada import master barang (mis. validasi / baris tidak valid).</summary>
public class MasterBarangImportError
{
    public int Row { get; set; }
    public string KodeBrg { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
}
