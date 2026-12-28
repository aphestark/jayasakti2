using JayaSakti.Contracts;

namespace Backend.Services;

/// <summary>
/// Validasi request simpan customer (tabel customer).
/// Mengembalikan string pesan error Indonesia; null = valid.
/// </summary>
public static class CustomerValidator
{
    public static string? Validate(CustomerRequest? request, bool isUpdate)
    {
        if (request == null)
            return "Data customer tidak valid.";

        var id = request.IdCustomer?.Trim() ?? string.Empty;
        // Saat tambah (create), kode kosong berarti otomatis dibuat server
        // (mis. CS20260002). Saat ubah, kode wajib diisi dan harus sama dengan URL.
        if (id.Length == 0)
        {
            if (isUpdate)
                return "Kode customer pada body tidak boleh kosong.";
        }
        else if (id.Length > 50)
            return "Kode customer maksimal 50 karakter.";

        // Kode customer dipakai di URL (/api/customer/{id}), jadi tidak boleh
        // mengandung garis miring atau spasi.
        if (id.Any(char.IsWhiteSpace) || id.Contains('/') || id.Contains('\\'))
            return "Kode customer tidak boleh mengandung spasi atau garis miring.";

        var nama = request.Nama?.Trim() ?? string.Empty;
        if (nama.Length == 0)
            return "Nama customer tidak boleh kosong.";
        if (nama.Length > 255)
            return "Nama customer maksimal 255 karakter.";

        if (TextLength(request.Alamat) > 255) return "Alamat maksimal 255 karakter.";
        if (TextLength(request.Telp) > 255) return "Telepon maksimal 255 karakter.";

        return null;
    }

    private static int TextLength(string? text) => text?.Trim().Length ?? 0;
}
