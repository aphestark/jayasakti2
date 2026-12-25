using System.Net.Http.Json;
using JayaSakti.Contracts;

namespace WebApp.Services;

public class PenjualanApiResult<T>
{
    public T? Data { get; init; }
    public string? Error { get; init; }
    public bool Success => Error == null;
}

/// <summary>
/// Client API penjualan untuk WebApp (simpan transaksi baru).
/// </summary>
public class PenjualanService
{
    private readonly HttpClient _http;

    public PenjualanService(BackendApiClient api)
    {
        _http = api.Http;
    }

    public async Task<PenjualanApiResult<PenjualanResult>> CreateAsync(CreatePenjualanRequest request)
    {
        try
        {
            using var httpRequest = new HttpRequestMessage(HttpMethod.Post, "/api/penjualan")
            {
                Content = JsonContent.Create(request)
            };

            var response = await _http.SendAsync(httpRequest);
            if (response.IsSuccessStatusCode)
            {
                var data = await response.Content.ReadFromJsonAsync<PenjualanResult>();
                return new PenjualanApiResult<PenjualanResult> { Data = data };
            }

            return new PenjualanApiResult<PenjualanResult> { Error = await ReadErrorAsync(response) };
        }
        catch (HttpRequestException)
        {
            return new PenjualanApiResult<PenjualanResult> { Error = "Tidak dapat terhubung ke server. Pastikan Backend berjalan." };
        }
        catch (TaskCanceledException)
        {
            return new PenjualanApiResult<PenjualanResult> { Error = "Koneksi ke server timeout. Coba lagi." };
        }
        catch (Exception ex)
        {
            return new PenjualanApiResult<PenjualanResult> { Error = $"Terjadi kesalahan: {ex.Message}" };
        }
    }

    private static async Task<string> ReadErrorAsync(HttpResponseMessage response)
    {
        if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
            return "Sesi sudah kedaluwarsa. Silakan login ulang.";

        try
        {
            var body = await response.Content.ReadFromJsonAsync<ErrorResponse>();
            if (!string.IsNullOrWhiteSpace(body?.Error))
                return body!.Error!;
        }
        catch
        {
            // body bukan JSON: fallback di bawah
        }

        return "Gagal menyimpan transaksi. Coba lagi.";
    }

    private class ErrorResponse
    {
        public string? Error { get; set; }
    }
}
