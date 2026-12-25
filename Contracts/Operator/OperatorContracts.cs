namespace JayaSakti.Contracts;

/// <summary>
/// Satu operator pada halaman Operator (tabel rapi_operator).
/// Sandi tidak pernah dikirim ke client.
/// </summary>
public class OperatorDto
{
    public string UserId { get; set; } = string.Empty;

    /// <summary>100 = Admin, 50 = Kasir.</summary>
    public int? Hak { get; set; }

    public string HakLabel => Hak switch
    {
        100 => "Admin",
        50 => "Kasir",
        _ => "-"
    };
}

/// <summary>Request simpan (create/update) satu operator.</summary>
public class OperatorRequest
{
    public string UserId { get; set; } = string.Empty;

    /// <summary>100 = Admin, 50 = Kasir.</summary>
    public int Hak { get; set; } = 50;

    /// <summary>
    /// Sandi plaintext. Server menyimpan hash MD5 (kolom sandi).
    /// Pada update, kosong berarti sandi lama tidak diubah.
    /// </summary>
    public string Sandi { get; set; } = string.Empty;
}
