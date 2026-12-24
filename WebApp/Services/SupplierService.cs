using System.Net.Http.Json;
using JayaSakti.Contracts;

namespace WebApp.Services;

public class SupplierApiResult<T>
{
    public T? Data { get; init; }
    public string? Error { get; init; }
    public bool Success => Error == null;
}

/// <summary>
/// Client API master supplier untuk WebApp. Setiap request membawa Bearer token
/// sesi dari localStorage (AuthService.TokenKey); mutasi ditolak backend bila
/// token tidak valid.
/// </summary>
public class SupplierService
{
    private readonly HttpClient _http;
    private readonly BrowserStorage _storage;

    public SupplierService(BackendApiClient api, BrowserStorage storage)
    {
        _http = api.Http;
        _storage = storage;
    }

    public async Task<SupplierApiResult<PagedResult<SupplierDto>>> BrowseAsync(
        string? search, int page, int pageSize)
    {
        var query = new List<string> { $"page={page}", $"pageSize={pageSize}" };
        if (!string.IsNullOrWhiteSpace(search))
            query.Add($"search={Uri.EscapeDataString(search.Trim())}");

        return await SendAsync<object, PagedResult<SupplierDto>>(
            HttpMethod.Get, $"/api/supplier?{string.Join('&', query)}");
    }

    public Task<SupplierApiResult<SupplierDto>> GetByIdAsync(string idSupplier) =>
        SendAsync<object, SupplierDto>(HttpMethod.Get,
            $"/api/supplier/{Uri.EscapeDataString(idSupplier)}");

    public Task<SupplierApiResult<object>> CreateAsync(SupplierRequest request) =>
        SendAsync<SupplierRequest, object>(HttpMethod.Post, "/api/supplier", request);

    public Task<SupplierApiResult<object>> UpdateAsync(string idSupplier, SupplierRequest request) =>
        SendAsync<SupplierRequest, object>(HttpMethod.Put,
            $"/api/supplier/{Uri.EscapeDataString(idSupplier)}", request);

    public Task<SupplierApiResult<object>> DeleteAsync(string idSupplier) =>
        SendAsync<object, object>(HttpMethod.Delete,
            $"/api/supplier/{Uri.EscapeDataString(idSupplier)}");

    private async Task<SupplierApiResult<TResponse>> SendAsync<TRequest, TResponse>(
        HttpMethod method, string url, TRequest? body = default)
    {
        try
        {
            var token = await _storage.GetAsync(AuthService.TokenKey);
            if (string.IsNullOrWhiteSpace(token))
                return new SupplierApiResult<TResponse> { Error = "Sesi login tidak ditemukan. Silakan login ulang." };

            using var request = new HttpRequestMessage(method, url);
            request.Headers.Authorization =
                new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);

            if (body != null)
                request.Content = JsonContent.Create(body);

            var response = await _http.SendAsync(request);

            if (response.IsSuccessStatusCode)
            {
                if (typeof(TResponse) == typeof(object))
                    return new SupplierApiResult<TResponse> { Data = default };

                var data = await response.Content.ReadFromJsonAsync<TResponse>();
                return new SupplierApiResult<TResponse> { Data = data };
            }

            return new SupplierApiResult<TResponse> { Error = await ReadErrorAsync(response) };
        }
        catch (HttpRequestException)
        {
            return new SupplierApiResult<TResponse> { Error = "Tidak dapat terhubung ke server. Pastikan Backend berjalan." };
        }
        catch (TaskCanceledException)
        {
            return new SupplierApiResult<TResponse> { Error = "Koneksi ke server timeout. Coba lagi." };
        }
        catch (Exception ex)
        {
            return new SupplierApiResult<TResponse> { Error = $"Terjadi kesalahan: {ex.Message}" };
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
