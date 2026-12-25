// Ditambahkan manual di luar scaffold EF Core Power Tools agar tidak hilang
// saat regenerasi model. Struktur mengikuti tabel nota_detail di database.
#nullable disable
using System;
using System.Collections.Generic;

namespace Backend.Models;

/// <summary>
/// Detail item nota (retail dan grosir). Primary key: id (auto increment).
/// Relasi ke nota_retail / nota_grosir melalui kolom invoice.
/// </summary>
public partial class nota_detail
{
    public long id { get; set; }

    public short? nourut { get; set; }

    public string invoice { get; set; }

    public string kodebrg { get; set; }

    public double? qty { get; set; }

    public string satuan { get; set; }

    public double? isi_satuan { get; set; }

    public decimal? harga { get; set; }

    public decimal? jumlah { get; set; }

    public decimal? hpp { get; set; }

    public double? coli { get; set; }

    public string catatan_sj { get; set; }
}
