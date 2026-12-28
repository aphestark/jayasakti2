using System.Net.Http.Json;
using JayaSakti.Contracts;

namespace WebApp.Services;

public class JenisBayarApiResult<T>
{
    public T? Data { get; init; }
    public string? Error { get; init; }
    public bool Success => Error == null;
}

/// <summary>
/// Client API master jenis bayar untuk WebApp. Setiap request membawa
/// cookie sesi HttpOnly; mutasi ditolak backend bila token tidak valid.
/// </summary>
public class JenisBayarService
{
    private readonly HttpClient _http;

    public JenisBayarService(BackendApiClient api)
    {
        _http = api.Http;
    }

    public async Task<JenisBayarApiResult<PagedResult<JenisBayarDto>>> BrowseAsync(
        string? search, int page, int pageSize)
    {
        var query = new List<string> { $"page={page}", $"pageSize={pageSize}" };
        if (!string.IsNullOrWhiteSpace(search))
            query.Add($"search={Uri.EscapeDataString(search.Trim())}");

        return await SendAsync<object, PagedResult<JenisBayarDto>>(
            HttpMethod.Get, $"/api/jenis-bayar?{string.Join('&', query)}");
    }

    public Task<JenisBayarApiResult<JenisBayarDto>> GetByIdAsync(int id) =>
        SendAsync<object, JenisBayarDto>(HttpMethod.Get,
            $"/api/jenis-bayar/{id}");

    public Task<JenisBayarApiResult<object>> CreateAsync(JenisBayarRequest request) =>
        SendAsync<JenisBayarRequest, object>(HttpMethod.Post, "/api/jenis-bayar", request);

    public Task<JenisBayarApiResult<object>> UpdateAsync(int id, JenisBayarRequest request) =>
        SendAsync<JenisBayarRequest, object>(HttpMethod.Put,
            $"/api/jenis-bayar/{id}", request);

    public Task<JenisBayarApiResult<object>> DeleteAsync(int id) =>
        SendAsync<object, object>(HttpMethod.Delete,
            $"/api/jenis-bayar/{id}");

    private async Task<JenisBayarApiResult<TResponse>> SendAsync<TRequest, TResponse>(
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
                    return new JenisBayarApiResult<TResponse> { Data = default };

                var data = await response.Content.ReadFromJsonAsync<TResponse>();
                return new JenisBayarApiResult<TResponse> { Data = data };
            }

            return new JenisBayarApiResult<TResponse> { Error = await ReadErrorAsync(response) };
        }
        catch (HttpRequestException)
        {
            return new JenisBayarApiResult<TResponse> { Error = "Tidak dapat terhubung ke server. Pastikan Backend berjalan." };
        }
        catch (TaskCanceledException)
        {
            return new JenisBayarApiResult<TResponse> { Error = "Koneksi ke server timeout. Coba lagi." };
        }
        catch (Exception ex)
        {
            return new JenisBayarApiResult<TResponse> { Error = $"Terjadi kesalahan: {ex.Message}" };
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
