using JayaSakti.Contracts;

namespace Backend.Services;

/// <summary>
/// Validasi request simpan supplier (tabel rapi_supplier).
/// Mengembalikan string pesan error Indonesia; null = valid.
/// </summary>
public static class SupplierValidator
{
    public static string? Validate(SupplierRequest? request, bool isUpdate)
    {
        if (request == null)
            return "Data supplier tidak valid.";

        var id = request.IdSupplier?.Trim() ?? string.Empty;
        // Saat tambah (create), kode kosong berarti otomatis dibuat server
        // (mis. S00003). Saat ubah, kode wajib diisi dan harus sama dengan URL.
        if (id.Length == 0)
        {
            if (isUpdate)
                return "Kode supplier pada body tidak boleh kosong.";
        }
        else if (id.Length > 50)
            return "Kode supplier maksimal 50 karakter.";

        // Kode supplier dipakai di URL (/api/supplier/{id}), jadi tidak boleh
        // mengandung garis miring atau spasi.
        if (id.Any(char.IsWhiteSpace) || id.Contains('/') || id.Contains('\\'))
            return "Kode supplier tidak boleh mengandung spasi atau garis miring.";

        var nama = request.Supplier?.Trim() ?? string.Empty;
        if (nama.Length == 0)
            return "Nama supplier tidak boleh kosong.";
        if (nama.Length > 255)
            return "Nama supplier maksimal 255 karakter.";

        if (TextLength(request.NoHp) > 255) return "No HP maksimal 255 karakter.";
        if (TextLength(request.Alamat) > 255) return "Alamat maksimal 255 karakter.";
        if (TextLength(request.Kota) > 255) return "Kota maksimal 255 karakter.";
        if (TextLength(request.Norek) > 255) return "No rekening maksimal 255 karakter.";
        if (TextLength(request.Bank) > 255) return "Bank maksimal 255 karakter.";
        if (TextLength(request.AtasNama) > 255) return "Atas nama maksimal 255 karakter.";

        if (request.Tampil != 0 && request.Tampil != 1)
            return "Nilai tampil harus 0 atau 1.";

        return null;
    }

    private static int TextLength(string? text) => text?.Trim().Length ?? 0;
}
