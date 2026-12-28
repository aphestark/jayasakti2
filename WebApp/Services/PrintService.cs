using System.Net.Http.Json;
using JayaSakti.Contracts;

namespace WebApp.Services;

/// <summary>
/// Client API cetak nota langsung ke printer default mesin Backend.
/// </summary>
public class PrintService
{
    private readonly HttpClient _http;

    public PrintService(BackendApiClient api)
    {
        _http = api.Http;
    }

    /// <summary>Mengembalikan pesan error; null bila nota berhasil dicetak.</summary>
    public async Task<string?> PrintNotaAsync(PrintNotaRequest request)
    {
        try
        {
            using var httpRequest = new HttpRequestMessage(HttpMethod.Post, "/api/print/nota")
            {
                Content = JsonContent.Create(request)
            };

            var response = await _http.SendAsync(httpRequest);
            if (response.IsSuccessStatusCode)
                return null;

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

            return "Gagal mencetak nota.";
        }
        catch (HttpRequestException)
        {
            return "Tidak dapat terhubung ke server. Pastikan Backend berjalan.";
        }
        catch (TaskCanceledException)
        {
            return "Koneksi ke server timeout. Coba lagi.";
        }
        catch (Exception ex)
        {
            return $"Terjadi kesalahan: {ex.Message}";
        }
    }

    private class ErrorResponse
    {
        public string? Error { get; set; }
    }
}
