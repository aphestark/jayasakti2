using System.Net.Http.Json;
using JayaSakti.Contracts;

namespace WebApp.Services;

public class CustomerApiResult<T>
{
    public T? Data { get; init; }
    public string? Error { get; init; }
    public bool Success => Error == null;
}

/// <summary>
/// Client API master customer untuk WebApp. Setiap request membawa
/// cookie sesi HttpOnly; mutasi ditolak backend bila token tidak valid.
/// </summary>
public class CustomerService
{
    private readonly HttpClient _http;

    public CustomerService(BackendApiClient api)
    {
        _http = api.Http;
    }

    public async Task<CustomerApiResult<PagedResult<CustomerDto>>> BrowseAsync(
        string? search, int page, int pageSize)
    {
        var query = new List<string> { $"page={page}", $"pageSize={pageSize}" };
        if (!string.IsNullOrWhiteSpace(search))
            query.Add($"search={Uri.EscapeDataString(search.Trim())}");

        return await SendAsync<object, PagedResult<CustomerDto>>(
            HttpMethod.Get, $"/api/customer?{string.Join('&', query)}");
    }

    public Task<CustomerApiResult<CustomerDto>> GetByIdAsync(string idCustomer) =>
        SendAsync<object, CustomerDto>(HttpMethod.Get,
            $"/api/customer/{Uri.EscapeDataString(idCustomer)}");

    public Task<CustomerApiResult<object>> CreateAsync(CustomerRequest request) =>
        SendAsync<CustomerRequest, object>(HttpMethod.Post, "/api/customer", request);

    public Task<CustomerApiResult<object>> UpdateAsync(string idCustomer, CustomerRequest request) =>
        SendAsync<CustomerRequest, object>(HttpMethod.Put,
            $"/api/customer/{Uri.EscapeDataString(idCustomer)}", request);

    public Task<CustomerApiResult<object>> DeleteAsync(string idCustomer) =>
        SendAsync<object, object>(HttpMethod.Delete,
            $"/api/customer/{Uri.EscapeDataString(idCustomer)}");

    private async Task<CustomerApiResult<TResponse>> SendAsync<TRequest, TResponse>(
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
                    return new CustomerApiResult<TResponse> { Data = default };

                var data = await response.Content.ReadFromJsonAsync<TResponse>();
                return new CustomerApiResult<TResponse> { Data = data };
            }

            return new CustomerApiResult<TResponse> { Error = await ReadErrorAsync(response) };
        }
        catch (HttpRequestException)
        {
            return new CustomerApiResult<TResponse> { Error = "Tidak dapat terhubung ke server. Pastikan Backend berjalan." };
        }
        catch (TaskCanceledException)
        {
            return new CustomerApiResult<TResponse> { Error = "Koneksi ke server timeout. Coba lagi." };
        }
        catch (Exception ex)
        {
            return new CustomerApiResult<TResponse> { Error = $"Terjadi kesalahan: {ex.Message}" };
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
            _ => "Gagal memuat data customer. Coba lagi."
        };
    }

    private class ErrorResponse
    {
        public string? Error { get; set; }
    }
}
