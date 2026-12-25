using System.Net.Http.Json;
using JayaSakti.Contracts;

namespace WebApp.Services;

public class BarangApiResult<T>
{
    public T? Data { get; init; }
    public string? Error { get; init; }
    public bool Success => Error == null;
}

/// <summary>
/// Client API barang untuk WebApp (pencarian & browse kartu barang di
/// halaman Penjualan). Data di backend dibaca lewat BarangService yang
/// memakai IMemoryCache, jadi request berulang tidak mengulang query DB.
/// </summary>
public class BarangService
{
    private readonly HttpClient _http;

    public BarangService(BackendApiClient api)
    {
        _http = api.Http;
    }

    public async Task<BarangApiResult<List<BarangSearchResult>>> SearchAsync(string keyword, int maxResults = 50)
    {
        try
        {
            var data = await _http.GetFromJsonAsync<List<BarangSearchResult>>(
                $"/api/barang/search?keyword={Uri.EscapeDataString(keyword)}&maxResults={maxResults}");
            return new BarangApiResult<List<BarangSearchResult>> { Data = data ?? [] };
        }
        catch (HttpRequestException)
        {
            return new BarangApiResult<List<BarangSearchResult>> { Error = "Tidak dapat terhubung ke server. Pastikan Backend berjalan." };
        }
        catch (TaskCanceledException)
        {
            return new BarangApiResult<List<BarangSearchResult>> { Error = "Koneksi ke server timeout. Coba lagi." };
        }
        catch (Exception ex)
        {
            return new BarangApiResult<List<BarangSearchResult>> { Error = $"Terjadi kesalahan: {ex.Message}" };
        }
    }

    public async Task<BarangApiResult<PagedResult<BarangSearchResult>>> BrowseAsync(int page, int pageSize)
    {
        try
        {
            var data = await _http.GetFromJsonAsync<PagedResult<BarangSearchResult>>(
                $"/api/barang?page={page}&pageSize={pageSize}");
            return new BarangApiResult<PagedResult<BarangSearchResult>> { Data = data };
        }
        catch (HttpRequestException)
        {
            return new BarangApiResult<PagedResult<BarangSearchResult>> { Error = "Tidak dapat terhubung ke server. Pastikan Backend berjalan." };
        }
        catch (TaskCanceledException)
        {
            return new BarangApiResult<PagedResult<BarangSearchResult>> { Error = "Koneksi ke server timeout. Coba lagi." };
        }
        catch (Exception ex)
        {
            return new BarangApiResult<PagedResult<BarangSearchResult>> { Error = $"Terjadi kesalahan: {ex.Message}" };
        }
    }
}
