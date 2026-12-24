namespace JayaSakti.Contracts;

/// <summary>
/// Satu supplier pada halaman Supplier (tabel rapi_supplier).
/// </summary>
public class SupplierDto
{
    public string IdSupplier { get; set; } = string.Empty;

    public string Supplier { get; set; } = string.Empty;

    public string NoHp { get; set; } = string.Empty;

    public string Alamat { get; set; } = string.Empty;

    public string Kota { get; set; } = string.Empty;

    public string Norek { get; set; } = string.Empty;

    public string Bank { get; set; } = string.Empty;

    public string AtasNama { get; set; } = string.Empty;

    /// <summary>1 = tampil di daftar pilihan supplier.</summary>
    public sbyte Tampil { get; set; } = 1;
}

/// <summary>Request simpan (create/update) satu supplier.</summary>
public class SupplierRequest
{
    /// <summary>
    /// Kode supplier. Pada create, kosong berarti dibuat otomatis oleh
    /// server (mis. S00003). Pada update, wajib diisi dan sama dengan URL.
    /// </summary>
    public string IdSupplier { get; set; } = string.Empty;

    public string Supplier { get; set; } = string.Empty;

    public string NoHp { get; set; } = string.Empty;

    public string Alamat { get; set; } = string.Empty;

    public string Kota { get; set; } = string.Empty;

    public string Norek { get; set; } = string.Empty;

    public string Bank { get; set; } = string.Empty;

    public string AtasNama { get; set; } = string.Empty;

    /// <summary>1 = tampil di daftar pilihan supplier.</summary>
    public sbyte Tampil { get; set; } = 1;
}
