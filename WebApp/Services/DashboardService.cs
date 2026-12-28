using System.Net.Http.Json;
using JayaSakti.Contracts;

namespace WebApp.Services;

public class DashboardApiResult<T>
{
    public T? Data { get; init; }
    public string? Error { get; init; }
    public bool Success => Error == null;
}

/// <summary>
/// Client API ringkasan dashboard untuk WebApp. Data dihitung backend dari
/// tabel transaksi dan stok sebenarnya.
/// </summary>
public class DashboardService
{
    private readonly HttpClient _http;

    public DashboardService(BackendApiClient api)
    {
        _http = api.Http;
    }

    public async Task<DashboardApiResult<DashboardSummary>> GetSummaryAsync()
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "/api/dashboard");
            var response = await _http.SendAsync(request);

            if (response.IsSuccessStatusCode)
            {
                var data = await response.Content.ReadFromJsonAsync<DashboardSummary>();
                return new DashboardApiResult<DashboardSummary> { Data = data };
            }

            return new DashboardApiResult<DashboardSummary>
            {
                Error = response.StatusCode == System.Net.HttpStatusCode.Unauthorized
                    ? "Sesi sudah kedaluwarsa. Silakan login ulang."
                    : "Gagal memuat data dashboard. Coba lagi."
            };
        }
        catch (HttpRequestException)
        {
            return new DashboardApiResult<DashboardSummary> { Error = "Tidak dapat terhubung ke server. Pastikan Backend berjalan." };
        }
        catch (TaskCanceledException)
        {
            return new DashboardApiResult<DashboardSummary> { Error = "Koneksi ke server timeout. Coba lagi." };
        }
        catch (Exception ex)
        {
            return new DashboardApiResult<DashboardSummary> { Error = $"Terjadi kesalahan: {ex.Message}" };
        }
    }
}
