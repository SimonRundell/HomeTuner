using System.Security.Cryptography;
using System.Text.Json;
using HomeTuner.Core.Xtream;

namespace HomeTuner.App;

/// <summary>Keeps accounts in a file encrypted for the current Windows user.</summary>
internal static class AccountStore
{
    /// <summary>Loads the accounts.</summary>
    /// <param name="path">The accounts.dat file.</param>
    /// <param name="problem">Set if the file could not be read; it is then kept as .bad.</param>
    public static List<XtreamAccount> Load(string path, out string? problem)
    {
        problem = null;
        if (!File.Exists(path)) return [];
        try
        {
            var plain = ProtectedData.Unprotect(File.ReadAllBytes(path), null, DataProtectionScope.CurrentUser);
            return JsonSerializer.Deserialize<List<XtreamAccount>>(plain) ?? [];
        }
        catch (Exception ex) when (ex is CryptographicException or JsonException or IOException or UnauthorizedAccessException)
        {
            problem = "Saved accounts could not be read. Please add them again.";
            try
            {
                File.Move(path, path + ".bad", overwrite: true);
            }
            catch (Exception move) when (move is IOException or UnauthorizedAccessException)
            {
                // The message above is all that can be done.
            }
            return [];
        }
    }

    /// <summary>Saves the accounts, encrypted.</summary>
    public static void Save(string path, List<XtreamAccount> accounts)
    {
        var data = ProtectedData.Protect(JsonSerializer.SerializeToUtf8Bytes(accounts), null, DataProtectionScope.CurrentUser);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path + ".tmp", data);
        File.Move(path + ".tmp", path, overwrite: true);
    }
}
