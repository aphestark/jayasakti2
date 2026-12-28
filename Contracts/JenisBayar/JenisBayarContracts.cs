namespace JayaSakti.Contracts;

/// <summary>
/// Satu jenis bayar pada halaman Jenis Bayar (tabel jenis_bayar).
/// Kolom: id, create_time, name, photo.
/// </summary>
public class JenisBayarDto
{
    public int Id { get; set; }

    /// <summary>Nama jenis bayar (kolom name). Contoh: Cash, Qris BCA.</summary>
    public string Nama { get; set; } = string.Empty;

    /// <summary>
    /// Foto jenis bayar (kolom photo). Bisa Base64 atau URL gambar.
    /// Null/kosong bila tidak ada foto.
    /// </summary>
    public string? Photo { get; set; }

    /// <summary>Waktu pembuatan data (kolom create_time).</summary>
    public DateTime? CreateTime { get; set; }
}

/// <summary>Request simpan (create/update) satu jenis bayar.</summary>
public class JenisBayarRequest
{
    /// <summary>Nama jenis bayar (kolom name), wajib diisi.</summary>
    public string Nama { get; set; } = string.Empty;

    /// <summary>
    /// Foto jenis bayar (kolom photo). Kosong/null = tidak ada foto.
    /// Bisa Base64 (hasil upload) atau URL gambar (http/https).
    /// </summary>
    public string? Photo { get; set; }
}
