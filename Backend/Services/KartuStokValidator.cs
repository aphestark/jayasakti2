using JayaSakti.Contracts;

namespace Backend.Services;

/// <summary>
/// Validasi request simpan kartu stok (tabel kartustok).
/// Mengembalikan string pesan error Indonesia; null = valid.
/// </summary>
public static class KartuStokValidator
{
    public static string? Validate(KartuStokRequest? request)
    {
        if (request == null)
            return "Data kartu stok tidak valid.";

        var referensi = request.NoReferensi?.Trim() ?? string.Empty;
        if (referensi.Length == 0)
            return "No referensi tidak boleh kosong.";
        if (referensi.Length > 50)
            return "No referensi maksimal 50 karakter.";

        var kode = request.KodeBrg?.Trim() ?? string.Empty;
        if (kode.Length == 0)
            return "Kode barang tidak boleh kosong.";
        if (kode.Length > 50)
            return "Kode barang maksimal 50 karakter.";

        if (request.Masuk < 0)
            return "Jumlah masuk tidak boleh negatif.";
        if (request.Keluar < 0)
            return "Jumlah keluar tidak boleh negatif.";
        if (request.SisaStok < 0)
            return "Sisa stok tidak boleh negatif.";

        return null;
    }
}
