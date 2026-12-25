namespace JayaSakti.Contracts;

/// <summary>
/// Generic paged result wrapper.
/// </summary>
/// <typeparam name="T">Tipe data item</typeparam>
public class PagedResult<T>
{
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalCount { get; set; }
    public int TotalPages => (int)Math.Ceiling(TotalCount / (double)PageSize);
    public bool HasPrevious => Page > 1;
    public bool HasNext => Page < TotalPages;
    public List<T> Items { get; set; } = new();
}

/// <summary>
/// Result pencarian barang beserta detail harga per satuan.
/// </summary>
public class BarangSearchResult
{
    public string KodeBrg { get; set; } = string.Empty;
    public string NamaBrg { get; set; } = string.Empty;
    public string Ukuran { get; set; } = string.Empty;
    public string Merk { get; set; } = string.Empty;
    public string Kelompok { get; set; } = string.Empty;
    public string Supplier { get; set; } = string.Empty;
    public double? Stok { get; set; }
    public string Catatan { get; set; } = string.Empty;

    /// <summary>Foto barang (Base64), null bila tidak ada foto.</summary>
    public string? Foto { get; set; }

    public List<BarangDetailDto> Details { get; set; } = new();
}

/// <summary>
/// Detail harga per satuan barang.
/// Hanya ada 1 harga jual per satuan, dengan opsi harga berdasarkan qty
/// (lihat <see cref="HargaQty"/> serta <see cref="HargaUntuk"/>).
/// </summary>
public class BarangDetailDto
{
    public int Id { get; set; }
    public string Satuan { get; set; } = string.Empty;
    public double? IsiSatuan { get; set; }

    /// <summary>1 = satuan dasar (isi_satuan terkecil / acuan stok).</summary>
    public sbyte? SatuanDasar { get; set; }

    public decimal? Hpp { get; set; }
    public decimal? PL { get; set; }
    public decimal? Sp { get; set; }
    public decimal? B1 { get; set; }
    public decimal? B2 { get; set; }
    public decimal? B3 { get; set; }
    public decimal? Ec { get; set; }

    /// <summary>Harga jual level 1 untuk satuan ini.</summary>
    public decimal? Harga { get; set; }

    /// <summary>Harga jual level 2 (grosir).</summary>
    public decimal? Harga2 { get; set; }

    /// <summary>Harga jual level 3 (distributor/borongan).</summary>
    public decimal? Harga3 { get; set; }

    /// <summary>1 = harga satuan ini mengikuti qty break di <see cref="HargaQty"/>.</summary>
    public sbyte? PakaiHargaQty { get; set; }

    /// <summary>Harga berdasarkan qty (qty break), urut dari MinQty terkecil.</summary>
    public List<BarangHargaQtyDto> HargaQty { get; set; } = new();

    /// <summary>
    /// Harga jual pada qty transaksi tertentu.
    /// Bila PakaiHargaQty = 1 dan ada baris qty break yang cocok (MinQty &lt;= qty),
    /// harga dari baris tersebut yang dipakai; selain itu jatuh kembali ke harga
    /// satuan (<see cref="Harga"/>).
    /// </summary>
    public decimal? HargaUntuk(double qty)
    {
        if (PakaiHargaQty == 1 && HargaQty.Count > 0)
        {
            var qtyCocok = HargaQty
                .Where(q => q.MinQty <= qty && q.Harga != null)
                .OrderByDescending(q => q.MinQty)
                .FirstOrDefault();

            if (qtyCocok != null)
                return qtyCocok.Harga;
        }

        return Harga;
    }
}

/// <summary>
/// Harga barang berdasarkan qty (qty break) untuk satu satuan.
/// Berlaku mulai <see cref="MinQty"/> (inklusif). Hanya ada 1 harga qty.
/// Nilai harga null berarti memakai harga pada <see cref="BarangDetailDto"/>.
/// </summary>
public class BarangHargaQtyDto
{
    public double MinQty { get; set; }
    public decimal? Harga { get; set; }
    public string Keterangan { get; set; } = string.Empty;
}

/// <summary>
/// Hasil daftar kategori (kelompok) barang.
/// </summary>
public class CategoryResult
{
    public string Name { get; set; } = string.Empty;
}
