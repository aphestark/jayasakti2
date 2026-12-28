namespace JayaSakti.Contracts;

/// <summary>
/// Satu customer (pelanggan) pada tabel customer.
/// Kolom: idcustomer, nama, alamat, telp.
/// </summary>
public class CustomerDto
{
    /// <summary>Kode customer (kolom idcustomer), mis. "CS20260001".</summary>
    public string IdCustomer { get; set; } = string.Empty;

    /// <summary>Nama customer (kolom nama).</summary>
    public string Nama { get; set; } = string.Empty;

    /// <summary>Alamat customer (kolom alamat).</summary>
    public string Alamat { get; set; } = string.Empty;

    /// <summary>Telepon customer (kolom telp).</summary>
    public string Telp { get; set; } = string.Empty;
}

/// <summary>Request simpan (create/update) satu customer.</summary>
public class CustomerRequest
{
    /// <summary>
    /// Kode customer. Pada create, kosong berarti dibuat otomatis oleh
    /// server (mis. CS20260002). Pada update, wajib diisi dan sama dengan URL.
    /// </summary>
    public string IdCustomer { get; set; } = string.Empty;

    /// <summary>Nama customer (kolom nama), wajib diisi.</summary>
    public string Nama { get; set; } = string.Empty;

    /// <summary>Alamat customer (kolom alamat).</summary>
    public string Alamat { get; set; } = string.Empty;

    /// <summary>Telepon customer (kolom telp).</summary>
    public string Telp { get; set; } = string.Empty;
}
