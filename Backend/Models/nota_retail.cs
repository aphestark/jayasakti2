// Ditambahkan manual di luar scaffold EF Core Power Tools agar tidak hilang
// saat regenerasi model. Struktur mengikuti tabel nota_retail di database.
#nullable disable
using System;
using System.Collections.Generic;

namespace Backend.Models;

/// <summary>
/// Header nota retail. Salinan tabel rapi_notar dengan nama table baru.
/// Nomer nota :/R.
/// </summary>
public partial class nota_retail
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

    // Database column is VARCHAR in existing installations, although the API
    // exposes the payment method as its integer master ID.
    public string jenis_bayar { get; set; }

    public sbyte? status_lunas { get; set; }

    public sbyte? status_data { get; set; }
}
