using JayaSakti.Contracts;

namespace Backend.Services;

/// <summary>
/// Validasi request simpan operator (tabel rapi_operator).
/// Mengembalikan string pesan error Indonesia; null = valid.
/// </summary>
public static class OperatorValidator
{
    public static string? Validate(OperatorRequest? request, bool isUpdate)
    {
        if (request == null)
            return "Data operator tidak valid.";

        var userId = request.UserId?.Trim() ?? string.Empty;
        if (userId.Length == 0)
            return "User id tidak boleh kosong.";
        if (userId.Length > 20)
            return "User id maksimal 20 karakter.";
        if (userId.Any(char.IsWhiteSpace) || userId.Contains('/') || userId.Contains('\\'))
            return "User id tidak boleh mengandung spasi atau garis miring.";

        if (request.Hak != 100 && request.Hak != 50)
            return "Hak harus 100 (Admin) atau 50 (Kasir).";

        var sandi = request.Sandi?.Trim() ?? string.Empty;
        if (!isUpdate && sandi.Length == 0)
            return "Sandi tidak boleh kosong.";
        if (sandi.Length > 50)
            return "Sandi maksimal 50 karakter.";

        return null;
    }
}
