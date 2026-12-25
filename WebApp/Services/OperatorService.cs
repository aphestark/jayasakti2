using System.Net.Http.Json;
using JayaSakti.Contracts;

namespace WebApp.Services;

public class OperatorApiResult<T>
{
    public T? Data { get; init; }
    public string? Error { get; init; }
    public bool Success => Error == null;
}

/// <summary>
/// Client API master operator (tabel rapi_operator) untuk WebApp. Setiap
/// request membawa cookie sesi HttpOnly yang dikelola Backend;
/// mutasi ditolak backend bila token tidak valid.
/// </summary>
public class OperatorService
{
    private readonly HttpClient _http;
    
    public OperatorService(BackendApiClient api)
    {
        _http = api.Http;
    }

    public async Task<OperatorApiResult<PagedResult<OperatorDto>>> BrowseAsync(
        string? search, int page, int pageSize)
    {
        var query = new List<string> { $"page={page}", $"pageSize={pageSize}" };
        if (!string.IsNullOrWhiteSpace(search))
            query.Add($"search={Uri.EscapeDataString(search.Trim())}");

        return await SendAsync<object, PagedResult<OperatorDto>>(
            HttpMethod.Get, $"/api/operator?{string.Join('&', query)}");
    }

    public Task<OperatorApiResult<OperatorDto>> GetByIdAsync(string userId) =>
        SendAsync<object, OperatorDto>(HttpMethod.Get,
            $"/api/operator/{Uri.EscapeDataString(userId)}");

    public Task<OperatorApiResult<object>> CreateAsync(OperatorRequest request) =>
        SendAsync<OperatorRequest, object>(HttpMethod.Post, "/api/operator", request);

    public Task<OperatorApiResult<object>> UpdateAsync(string userId, OperatorRequest request) =>
        SendAsync<OperatorRequest, object>(HttpMethod.Put,
            $"/api/operator/{Uri.EscapeDataString(userId)}", request);

    public Task<OperatorApiResult<object>> DeleteAsync(string userId) =>
        SendAsync<object, object>(HttpMethod.Delete,
            $"/api/operator/{Uri.EscapeDataString(userId)}");

    private async Task<OperatorApiResult<TResponse>> SendAsync<TRequest, TResponse>(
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
                    return new OperatorApiResult<TResponse> { Data = default };

                var data = await response.Content.ReadFromJsonAsync<TResponse>();
                return new OperatorApiResult<TResponse> { Data = data };
            }

            return new OperatorApiResult<TResponse> { Error = await ReadErrorAsync(response) };
        }
        catch (HttpRequestException)
        {
            return new OperatorApiResult<TResponse> { Error = "Tidak dapat terhubung ke server. Pastikan Backend berjalan." };
        }
        catch (TaskCanceledException)
        {
            return new OperatorApiResult<TResponse> { Error = "Koneksi ke server timeout. Coba lagi." };
        }
        catch (Exception ex)
        {
            return new OperatorApiResult<TResponse> { Error = $"Terjadi kesalahan: {ex.Message}" };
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
