using Microsoft.JSInterop;

namespace WebApp.Services;

/// <summary>
/// Akses tipis ke localStorage browser untuk menyimpan sesi login.
/// Dibungkus try/catch karena JS interop bisa gagal (mis. mode prerender
/// atau penyimpanan diblokir), dan kegagalan itu tidak boleh mematikan UI.
/// </summary>
public class BrowserStorage
{
    private readonly IJSRuntime _js;

    public BrowserStorage(IJSRuntime js)
    {
        _js = js;
    }

    public async Task<string?> GetAsync(string key)
    {
        try
        {
            return await _js.InvokeAsync<string?>("localStorage.getItem", key);
        }
        catch
        {
            return null;
        }
    }

    public async Task SetAsync(string key, string value)
    {
        try
        {
            await _js.InvokeVoidAsync("localStorage.setItem", key, value);
        }
        catch
        {
            // best-effort: sesi tetap hidup di memori selama tab terbuka
        }
    }

    public async Task RemoveAsync(string key)
    {
        try
        {
            await _js.InvokeVoidAsync("localStorage.removeItem", key);
        }
        catch
        {
            // abaikan
        }
    }
}
