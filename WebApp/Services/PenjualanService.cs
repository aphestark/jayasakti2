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
/// Client API penjualan untuk WebApp (simpan, ubah, browse, dan ambil per
/// invoice). Mutasi (POST/PUT) ditolak backend bila cookie sesi tidak valid.
/// </summary>
public class PenjualanService
{
    private readonly HttpClient _http;

    public PenjualanService(BackendApiClient api)
    {
        _http = api.Http;
    }

    public Task<PenjualanApiResult<PagedResult<PenjualanResult>>> BrowseAsync(int page, int pageSize) =>
        SendAsync<object, PagedResult<PenjualanResult>>(HttpMethod.Get,
            $"/api/penjualan?page={page}&pageSize={pageSize}");

    public Task<PenjualanApiResult<PenjualanResult>> GetByInvoiceAsync(string invoice) =>
        SendAsync<object, PenjualanResult>(HttpMethod.Get,
            $"/api/penjualan/{Uri.EscapeDataString(invoice)}");

    public Task<PenjualanApiResult<PenjualanResult>> CreateAsync(CreatePenjualanRequest request) =>
        SendAsync<CreatePenjualanRequest, PenjualanResult>(HttpMethod.Post, "/api/penjualan", request);

    public Task<PenjualanApiResult<PenjualanResult>> UpdateAsync(string invoice, CreatePenjualanRequest request) =>
        SendAsync<CreatePenjualanRequest, PenjualanResult>(HttpMethod.Put,
            $"/api/penjualan/{Uri.EscapeDataString(invoice)}", request);

    public Task<PenjualanApiResult<List<OmzetPenjualanItem>>> BrowseOmzetAsync(DateTime? from, DateTime? to)
    {
        var query = new List<string>();
        if (from.HasValue) query.Add($"from={Uri.EscapeDataString(from.Value.ToString("yyyy-MM-dd"))}");
        if (to.HasValue) query.Add($"to={Uri.EscapeDataString(to.Value.ToString("yyyy-MM-dd"))}");
        var url = "/api/penjualan/omzet" + (query.Count > 0 ? "?" + string.Join("&", query) : string.Empty);
        return SendAsync<object, List<OmzetPenjualanItem>>(HttpMethod.Get, url);
    }

    private async Task<PenjualanApiResult<TResponse>> SendAsync<TRequest, TResponse>(
        HttpMethod method, string url, TRequest? body = default)
    {
        try
        {
            using var httpRequest = new HttpRequestMessage(method, url);
            if (body != null)
                httpRequest.Content = JsonContent.Create(body);

            var response = await _http.SendAsync(httpRequest);
            if (response.IsSuccessStatusCode)
            {
                var data = await response.Content.ReadFromJsonAsync<TResponse>();
                return new PenjualanApiResult<TResponse> { Data = data };
            }

            return new PenjualanApiResult<TResponse> { Error = await ReadErrorAsync(response) };
        }
        catch (HttpRequestException)
        {
            return new PenjualanApiResult<TResponse> { Error = "Tidak dapat terhubung ke server. Pastikan Backend berjalan." };
        }
        catch (TaskCanceledException)
        {
            return new PenjualanApiResult<TResponse> { Error = "Koneksi ke server timeout. Coba lagi." };
        }
        catch (Exception ex)
        {
            return new PenjualanApiResult<TResponse> { Error = $"Terjadi kesalahan: {ex.Message}" };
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
            _ => "Gagal menyimpan transaksi. Coba lagi."
        };
    }

    private class ErrorResponse
    {
        public string? Error { get; set; }
    }
}
