using JayaSakti.Contracts;

namespace Backend.Services;

/// <summary>
/// Membaca ringkasan dashboard dari data transaksi dan stok sebenarnya.
/// </summary>
public interface IDashboardService
{
    Task<DashboardSummary> GetSummaryAsync();
}
