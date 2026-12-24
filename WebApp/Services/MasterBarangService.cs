using System.Net.Http.Json;
using System.Text.Json;
using JayaSakti.Contracts;

namespace WebApp.Services;

public class MasterBarangApiResult<T>
{
    public T? Data { get; init; }
    public string? Error { get; init; }
    public bool Success => Error == null;
}

/// <summary>
/// Client API master barang untuk WebApp. Setiap request mutasi membawa
/// Bearer token sesi dari localStorage (AuthService.TokenKey).
/// </summary>
public class MasterBarangService
{
    private readonly HttpClient _http;
    private readonly BrowserStorage _storage;

    public MasterBarangService(BackendApiClient api, BrowserStorage storage)
    {
        _http = api.Http;
        _storage = storage;
    }

    public async Task<MasterBarangApiResult<PagedResult<MasterBarangDto>>> BrowseAsync(
        string? search, int page, int pageSize)
    {
        var query = new List<string> { $"page={page}", $"pageSize={pageSize}" };
        if (!string.IsNullOrWhiteSpace(search))
            query.Add($"search={Uri.EscapeDataString(search.Trim())}");

        return await SendAsync<object, PagedResult<MasterBarangDto>>(
            HttpMethod.Get, $"/api/master-barang?{string.Join('&', query)}");
    }

    public Task<MasterBarangApiResult<MasterBarangDto>> GetByKodeAsync(string kode) =>
        SendAsync<object, MasterBarangDto>(HttpMethod.Get,
            $"/api/master-barang/{Uri.EscapeDataString(kode)}");

    public Task<MasterBarangApiResult<object>> CreateAsync(MasterBarangRequest request) =>
        SendAsync<MasterBarangRequest, object>(HttpMethod.Post, "/api/master-barang", request);

    public Task<MasterBarangApiResult<object>> UpdateAsync(string kode, MasterBarangRequest request) =>
        SendAsync<MasterBarangRequest, object>(HttpMethod.Put,
            $"/api/master-barang/{Uri.EscapeDataString(kode)}", request);

    public Task<MasterBarangApiResult<object>> DeleteAsync(string kode) =>
        SendAsync<object, object>(HttpMethod.Delete,
            $"/api/master-barang/{Uri.EscapeDataString(kode)}");

    /// <summary>Menghapus cache browse/pencarian master barang di backend.</summary>
    public Task<MasterBarangApiResult<object>> InvalidateCacheAsync() =>
        SendAsync<object, object>(HttpMethod.Post, "/api/master-barang/cache/invalidate");

    /// <summary>Mengunduh file template Excel import master barang.</summary>
    public async Task<MasterBarangApiResult<byte[]>> DownloadTemplateAsync()
    {
        try
        {
            var token = await _storage.GetAsync(AuthService.TokenKey);
            if (string.IsNullOrWhiteSpace(token))
                return new MasterBarangApiResult<byte[]> { Error = "Sesi login tidak ditemukan. Silakan login ulang." };

            using var request = new HttpRequestMessage(HttpMethod.Get, "/api/master-barang/template");
            request.Headers.Authorization =
                new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);

            var response = await _http.SendAsync(request);
            if (!response.IsSuccessStatusCode)
                return new MasterBarangApiResult<byte[]> { Error = await ReadErrorAsync(response) };

            var bytes = await response.Content.ReadAsByteArrayAsync();
            return new MasterBarangApiResult<byte[]> { Data = bytes };
        }
        catch (Exception ex)
        {
            return FromException<byte[]>(ex);
        }
    }

    /// <summary>Mengunggah file Excel template untuk import master barang.</summary>
    public async Task<MasterBarangApiResult<MasterBarangImportResult>> ImportAsync(byte[] content, string fileName)
    {
        try
        {
            var token = await _storage.GetAsync(AuthService.TokenKey);
            if (string.IsNullOrWhiteSpace(token))
                return new MasterBarangApiResult<MasterBarangImportResult>
                {
                    Error = "Sesi login tidak ditemukan. Silakan login ulang."
                };

            using var form = new MultipartFormDataContent();
            var fileContent = new ByteArrayContent(content);
            fileContent.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
            form.Add(fileContent, "file", fileName);

            using var request = new HttpRequestMessage(HttpMethod.Post, "/api/master-barang/import")
            {
                Content = form
            };
            request.Headers.Authorization =
                new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);

            var response = await _http.SendAsync(request);
            if (!response.IsSuccessStatusCode)
                return new MasterBarangApiResult<MasterBarangImportResult>
                {
                    Error = await ReadErrorAsync(response)
                };

            var data = await response.Content.ReadFromJsonAsync<MasterBarangImportResult>();
            return new MasterBarangApiResult<MasterBarangImportResult> { Data = data };
        }
        catch (Exception ex)
        {
            return FromException<MasterBarangImportResult>(ex);
        }
    }

    private static MasterBarangApiResult<T> FromException<T>(Exception ex) => ex switch
    {
        HttpRequestException => new() { Error = "Tidak dapat terhubung ke server. Pastikan Backend berjalan." },
        TaskCanceledException => new() { Error = "Koneksi ke server timeout. Coba lagi." },
        _ => new() { Error = $"Terjadi kesalahan: {ex.Message}" }
    };

    private async Task<MasterBarangApiResult<TResponse>> SendAsync<TRequest, TResponse>(
        HttpMethod method, string url, TRequest? body = default)
    {
        try
        {
            var token = await _storage.GetAsync(AuthService.TokenKey);
            if (string.IsNullOrWhiteSpace(token))
                return new MasterBarangApiResult<TResponse> { Error = "Sesi login tidak ditemukan. Silakan login ulang." };

            using var request = new HttpRequestMessage(method, url);
            request.Headers.Authorization =
                new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);

            if (body != null)
                request.Content = JsonContent.Create(body);

            var response = await _http.SendAsync(request);

            if (response.IsSuccessStatusCode)
            {
                if (typeof(TResponse) == typeof(object))
                    return new MasterBarangApiResult<TResponse> { Data = default };

                var data = await response.Content.ReadFromJsonAsync<TResponse>();
                return new MasterBarangApiResult<TResponse> { Data = data };
            }

            return new MasterBarangApiResult<TResponse> { Error = await ReadErrorAsync(response) };
        }
        catch (HttpRequestException)
        {
            return new MasterBarangApiResult<TResponse> { Error = "Tidak dapat terhubung ke server. Pastikan Backend berjalan." };
        }
        catch (TaskCanceledException)
        {
            return new MasterBarangApiResult<TResponse> { Error = "Koneksi ke server timeout. Coba lagi." };
        }
        catch (Exception ex)
        {
            return new MasterBarangApiResult<TResponse> { Error = $"Terjadi kesalahan: {ex.Message}" };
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
