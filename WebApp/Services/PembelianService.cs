using System.Net.Http.Json;
using JayaSakti.Contracts;

namespace WebApp.Services;

public class PembelianApiResult<T>
{
    public T? Data { get; init; }
    public string? Error { get; init; }
    public bool Success => Error == null;
}

/// <summary>
/// Client API pembelian untuk WebApp. Mutasi (POST) ditolak backend bila
/// cookie sesi tidak valid.
/// </summary>
public class PembelianService
{
    private readonly HttpClient _http;

    public PembelianService(BackendApiClient api)
    {
        _http = api.Http;
    }

    public async Task<PembelianApiResult<PagedResult<PembelianDto>>> BrowseAsync(
        string? search, int page, int pageSize)
    {
        var query = new List<string> { $"page={page}", $"pageSize={pageSize}" };
        if (!string.IsNullOrWhiteSpace(search))
            query.Add($"search={Uri.EscapeDataString(search.Trim())}");

        return await SendAsync<object, PagedResult<PembelianDto>>(
            HttpMethod.Get, $"/api/pembelian?{string.Join('&', query)}");
    }

    public Task<PembelianApiResult<PembelianDto>> GetByNoTranAsync(string noTran) =>
        SendAsync<object, PembelianDto>(HttpMethod.Get,
            $"/api/pembelian/{Uri.EscapeDataString(noTran)}");

    public Task<PembelianApiResult<PembelianDto>> CreateAsync(CreatePembelianRequest request) =>
        SendAsync<CreatePembelianRequest, PembelianDto>(HttpMethod.Post, "/api/pembelian", request);

    public Task<PembelianApiResult<PembelianDto>> UpdateAsync(string noTran, CreatePembelianRequest request) =>
        SendAsync<CreatePembelianRequest, PembelianDto>(HttpMethod.Put,
            $"/api/pembelian/{Uri.EscapeDataString(noTran)}", request);

    public Task<PembelianApiResult<object>> DeleteAsync(string noTran) =>
        SendAsync<object, object>(HttpMethod.Delete,
            $"/api/pembelian/{Uri.EscapeDataString(noTran)}");

    private async Task<PembelianApiResult<TResponse>> SendAsync<TRequest, TResponse>(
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
                var data = await response.Content.ReadFromJsonAsync<TResponse>();
                return new PembelianApiResult<TResponse> { Data = data };
            }

            return new PembelianApiResult<TResponse> { Error = await ReadErrorAsync(response) };
        }
        catch (HttpRequestException)
        {
            return new PembelianApiResult<TResponse> { Error = "Tidak dapat terhubung ke server. Pastikan Backend berjalan." };
        }
        catch (TaskCanceledException)
        {
            return new PembelianApiResult<TResponse> { Error = "Koneksi ke server timeout. Coba lagi." };
        }
        catch (Exception ex)
        {
            return new PembelianApiResult<TResponse> { Error = $"Terjadi kesalahan: {ex.Message}" };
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
