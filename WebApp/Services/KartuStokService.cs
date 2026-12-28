using System.Net.Http.Json;
using JayaSakti.Contracts;

namespace WebApp.Services;

public class KartuStokApiResult<T>
{
    public T? Data { get; init; }
    public string? Error { get; init; }
    public bool Success => Error == null;
}

/// <summary>
/// Client API kartu stok untuk WebApp. Setiap request membawa cookie sesi
/// HttpOnly; mutasi ditolak backend bila token tidak valid.
/// </summary>
public class KartuStokService
{
    private readonly HttpClient _http;

    public KartuStokService(BackendApiClient api)
    {
        _http = api.Http;
    }

    public async Task<KartuStokApiResult<PagedResult<KartuStokDto>>> BrowseAsync(
        string? search, int page, int pageSize, string? kode = null)
    {
        var query = new List<string> { $"page={page}", $"pageSize={pageSize}" };
        if (!string.IsNullOrWhiteSpace(search))
            query.Add($"search={Uri.EscapeDataString(search.Trim())}");
        if (!string.IsNullOrWhiteSpace(kode))
            query.Add($"kode={Uri.EscapeDataString(kode.Trim())}");

        return await SendAsync<object, PagedResult<KartuStokDto>>(
            HttpMethod.Get, $"/api/kartustok?{string.Join('&', query)}");
    }

    public Task<KartuStokApiResult<KartuStokDto>> GetByIdAsync(long id) =>
        SendAsync<object, KartuStokDto>(HttpMethod.Get, $"/api/kartustok/{id}");

    public Task<KartuStokApiResult<object>> CreateAsync(KartuStokRequest request) =>
        SendAsync<KartuStokRequest, object>(HttpMethod.Post, "/api/kartustok", request);

    public Task<KartuStokApiResult<object>> UpdateAsync(long id, KartuStokRequest request) =>
        SendAsync<KartuStokRequest, object>(HttpMethod.Put, $"/api/kartustok/{id}", request);

    public Task<KartuStokApiResult<object>> DeleteAsync(long id) =>
        SendAsync<object, object>(HttpMethod.Delete, $"/api/kartustok/{id}");

    private async Task<KartuStokApiResult<TResponse>> SendAsync<TRequest, TResponse>(
        HttpMethod method, string url, TRequest? body = default)
    {
        try
        {
            using var request = new HttpRequestMessage(method, url);

            if (body != null)
                request.Content = JsonContent.Create(body);

            var response = await _http.SendAsync(request);

            if (response.IsSuccessStatusCode)
            {
                if (typeof(TResponse) == typeof(object))
                    return new KartuStokApiResult<TResponse> { Data = default };

                var data = await response.Content.ReadFromJsonAsync<TResponse>();
                return new KartuStokApiResult<TResponse> { Data = data };
            }

            return new KartuStokApiResult<TResponse> { Error = await ReadErrorAsync(response) };
        }
        catch (HttpRequestException)
        {
            return new KartuStokApiResult<TResponse> { Error = "Tidak dapat terhubung ke server. Pastikan Backend berjalan." };
        }
        catch (TaskCanceledException)
        {
            return new KartuStokApiResult<TResponse> { Error = "Koneksi ke server timeout. Coba lagi." };
        }
        catch (Exception ex)
        {
            return new KartuStokApiResult<TResponse> { Error = $"Terjadi kesalahan: {ex.Message}" };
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

        return response.StatusCode switch
        {
            System.Net.HttpStatusCode.NotFound => "Data tidak ditemukan.",
            System.Net.HttpStatusCode.Conflict => "Data bentrok dengan data lain.",
            System.Net.HttpStatusCode.BadRequest => "Data tidak valid.",
            _ => "Terjadi kesalahan di server. Coba lagi."
        };
    }

    private class ErrorResponse
    {
        public string? Error { get; set; }
    }
}
