// Ditambahkan manual di luar scaffold EF Core Power Tools agar tidak hilang
// saat regenerasi model. Struktur mengikuti tabel nota_grosir di database.
#nullable disable
using System;
using System.Collections.Generic;

namespace Backend.Models;

/// <summary>
/// Header nota grosir. Salinan tabel rapi_notar dengan nama table baru.
/// </summary>
public partial class nota_grosir
{
    public string invoice { get; set; }

    public DateTime tgl_jual { get; set; }

    public byte[] tgljatuhtempo { get; set; }

    public string user_id { get; set; }

    public string id_customer { get; set; }

    public string kode_sales { get; set; }

    public decimal? total_nota { get; set; }

    public decimal? diskon_nota { get; set; }

    public decimal? total_grand { get; set; }

    public decimal? total_hpp { get; set; }

    public decimal? bayar { get; set; }

    public sbyte? jenis_tran { get; set; }

    public sbyte? status_lunas { get; set; }

    public sbyte? status_data { get; set; }
}
