#nullable disable
namespace Backend.Models;

/// <summary>
/// Label 3 level harga jual barang (1=harga1, 2=harga2, 3=harga3).
/// Dipakai agar nama level bisa diubah tanpa mengubah kode aplikasi.
/// Ditambahkan manual (di luar scaffold EF Core Power Tools).
/// </summary>
public partial class rapi_harga_level
{
    /// <summary>Nomor level 1..3, sama dengan rapi_brg.harga_default.</summary>
    public sbyte level { get; set; }

    public string nama { get; set; }

    public string keterangan { get; set; }
}
