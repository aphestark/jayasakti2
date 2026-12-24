#nullable disable
namespace Backend.Models;

/// <summary>
/// Harga barang berdasarkan qty (qty break) untuk satu satuan.
/// Satu baris = satu batas qty: baris berlaku mulai <see cref="min_qty"/> (inklusif),
/// sehingga baris dengan qty terbesar yang masih &lt;= qty transaksi yang dipakai.
/// Nilai harga yang NULL berarti memakai harga level yang sama di rapi_brg_detail.
/// Ditambahkan manual (di luar scaffold EF Core Power Tools).
/// </summary>
public partial class rapi_brg_harga_qty
{
    public int id { get; set; }

    public string kode_brg { get; set; }

    public string satuan { get; set; }

    /// <summary>Harga berlaku mulai qty ini (inklusif).</summary>
    public double min_qty { get; set; }

    /// <summary>Harga jual level 1 (umum/retail).</summary>
    public decimal? harga1 { get; set; }

    /// <summary>Harga jual level 2 (grosir).</summary>
    public decimal? harga2 { get; set; }

    /// <summary>Harga jual level 3 (distributor/borongan).</summary>
    public decimal? harga3 { get; set; }

    public string keterangan { get; set; }

    public virtual rapi_brg rapi_brg { get; set; }
}
