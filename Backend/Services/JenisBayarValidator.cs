using JayaSakti.Contracts;

namespace Backend.Services;

/// <summary>
/// Validasi request simpan jenis bayar (tabel jenis_bayar).
/// Mengembalikan string pesan error Indonesia; null = valid.
/// </summary>
public static class JenisBayarValidator
{
    public static string? Validate(JenisBayarRequest? request)
    {
        if (request == null)
            return "Data jenis bayar tidak valid.";

        var nama = request.Nama?.Trim() ?? string.Empty;
        if (nama.Length == 0)
            return "Nama jenis bayar tidak boleh kosong.";
        if (nama.Length > 255)
            return "Nama jenis bayar maksimal 255 karakter.";

        var photo = request.Photo?.Trim() ?? string.Empty;
        if (photo.Length > 0)
        {
            // URL gambar boleh langsung disimpan; selain itu harus Base64 valid.
            if (!photo.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                !photo.StartsWith("https://", StringComparison.OrdinalIgnoreCase) &&
                !photo.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    _ = Convert.FromBase64String(photo);
                }
                catch (FormatException)
                {
                    return "Format foto Base64 tidak valid.";
                }
            }

            if (photo.Length > 7_000_000)
                return "Ukuran foto maksimal 5 MB.";
        }

        return null;
    }
}
