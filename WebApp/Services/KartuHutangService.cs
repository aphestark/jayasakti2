using System.Net.Http.Json;
using JayaSakti.Contracts;

namespace WebApp.Services;

public class KartuHutangApiResult<T>
{
    public T? Data { get; init; }
    public string? Error { get; init; }
    public bool Success => Error == null;
}

/// <summary>
/// Client API kartu hutang untuk WebApp. Mutasi (POST) ditolak backend bila
/// cookie sesi tidak valid.
/// </summary>
public class KartuHutangService
{
    private readonly HttpClient _http;

    public KartuHutangService(BackendApiClient api)
    {
        _http = api.Http;
    }

    public async Task<KartuHutangApiResult<PagedResult<KartuHutangDto>>> BrowseAsync(
        string? search, int page, int pageSize)
    {
        var query = new List<string> { $"page={page}", $"pageSize={pageSize}" };
        if (!string.IsNullOrWhiteSpace(search))
            query.Add($"search={Uri.EscapeDataString(search.Trim())}");

        return await SendAsync<object, PagedResult<KartuHutangDto>>(
            HttpMethod.Get, $"/api/kartuhutang?{string.Join('&', query)}");
    }

    public Task<KartuHutangApiResult<KartuHutangDto>> GetByNoBuktiAsync(string noBukti) =>
        SendAsync<object, KartuHutangDto>(HttpMethod.Get,
            $"/api/kartuhutang/{Uri.EscapeDataString(noBukti)}");

    public Task<KartuHutangApiResult<List<NotaHutangDto>>> GetNotaBelumLunasAsync(string kodeSupplier) =>
        SendAsync<object, List<NotaHutangDto>>(HttpMethod.Get,
            $"/api/kartuhutang/nota?kodeSupplier={Uri.EscapeDataString(kodeSupplier)}");

    public Task<KartuHutangApiResult<KartuHutangDto>> CreateAsync(CreateKartuHutangRequest request) =>
        SendAsync<CreateKartuHutangRequest, KartuHutangDto>(HttpMethod.Post, "/api/kartuhutang", request);

    private async Task<KartuHutangApiResult<TResponse>> SendAsync<TRequest, TResponse>(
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
                return new KartuHutangApiResult<TResponse> { Data = data };
            }

            return new KartuHutangApiResult<TResponse> { Error = await ReadErrorAsync(response) };
        }
        catch (HttpRequestException)
        {
            return new KartuHutangApiResult<TResponse> { Error = "Tidak dapat terhubung ke server. Pastikan Backend berjalan." };
        }
        catch (TaskCanceledException)
        {
            return new KartuHutangApiResult<TResponse> { Error = "Koneksi ke server timeout. Coba lagi." };
        }
        catch (Exception ex)
        {
            return new KartuHutangApiResult<TResponse> { Error = $"Terjadi kesalahan: {ex.Message}" };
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
