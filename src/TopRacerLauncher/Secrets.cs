using System.Security.Cryptography;
using System.Text;

namespace TopRacerLauncher;

/// <summary>
/// Шифрует секреты (токены GitHub/Яндекса) средствами Windows (DPAPI, текущий пользователь).
/// В config.json попадает только зашифрованная строка — скопировать на другой ПК её бесполезно.
/// </summary>
public static class Secrets
{
    /// <summary>Зашифровать строку. Пусто → пусто.</summary>
    public static string Protect(string? plain)
    {
        if (string.IsNullOrEmpty(plain)) return "";

        try
        {
            var bytes = ProtectedData.Protect(
                Encoding.UTF8.GetBytes(plain), null, DataProtectionScope.CurrentUser);
            return Convert.ToBase64String(bytes);
        }
        catch
        {
            return "plain:" + plain;   // крайний случай: DPAPI недоступен
        }
    }

    /// <summary>Расшифровать строку. Ошибка → пусто (лучше попросить токен заново).</summary>
    public static string Unprotect(string? stored)
    {
        if (string.IsNullOrEmpty(stored)) return "";

        if (stored.StartsWith("plain:", StringComparison.Ordinal))
            return stored[6..];

        try
        {
            var bytes = ProtectedData.Unprotect(
                Convert.FromBase64String(stored), null, DataProtectionScope.CurrentUser);
            return Encoding.UTF8.GetString(bytes);
        }
        catch
        {
            return "";
        }
    }
}