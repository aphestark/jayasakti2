using JayaSakti.Contracts;

namespace Backend.Services;

/// <summary>
/// Membaca dan menyimpan identitas toko pada tabel app_setting.
/// </summary>
public interface IAppSettingService
{
    /// <summary>
    /// Mengambil identitas toko. Selalu mengembalikan nilai (fallback bila
    /// baris di DB belum ada).
    /// </summary>
    Task<StoreInfo> GetStoreAsync();

    /// <summary>
    /// Menyimpan identitas toko. Mengembalikan false bila nama toko kosong.
    /// </summary>
    Task<bool> UpdateStoreAsync(string storeName, string tagline);
}
