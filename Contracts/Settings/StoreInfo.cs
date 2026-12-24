namespace JayaSakti.Contracts;

/// <summary>
/// Identitas toko/aplikasi yang dipakai WebApp (judul, brand, halaman login).
/// Sumber data: tabel app_setting di database.
/// </summary>
public class StoreInfo
{
    public string StoreName { get; set; } = string.Empty;
    public string Tagline { get; set; } = string.Empty;

    /// <summary>Waktu terakhir diubah (UTC), null bila masih nilai default.</summary>
    public DateTimeOffset? UpdatedAt { get; set; }
}

/// <summary>
/// Request untuk menyimpan identitas toko.
/// </summary>
public class UpdateStoreRequest
{
    public string StoreName { get; set; } = string.Empty;
    public string Tagline { get; set; } = string.Empty;
}
