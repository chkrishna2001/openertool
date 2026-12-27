using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.IO;

namespace Opener.Services;

public interface IEncryptionService
{
    string Encrypt(string plainText);
    string Decrypt(string cipherText);
}

public class DpapiEncryptionService : IEncryptionService
{
    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("OpenerTool_Entropy_2026");

    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    public string Encrypt(string plainText)
    {
        if (string.IsNullOrEmpty(plainText)) return plainText;

        byte[] plainBytes = Encoding.UTF8.GetBytes(plainText);
        byte[] cipherBytes = ProtectedData.Protect(plainBytes, Entropy, DataProtectionScope.CurrentUser);
        return Convert.ToBase64String(cipherBytes);
    }

    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    public string Decrypt(string cipherText)
    {
        if (string.IsNullOrEmpty(cipherText)) return cipherText;

        try
        {
            byte[] cipherBytes = Convert.FromBase64String(cipherText);
            byte[] plainBytes = ProtectedData.Unprotect(cipherBytes, Entropy, DataProtectionScope.CurrentUser);
            return Encoding.UTF8.GetString(plainBytes);
        }
        catch
        {
            throw new InvalidOperationException("Failed to decrypt data. Ensure you are running as the same user who created the key.");
        }
    }
}

/// <summary>
/// AES-256-GCM encryption with password-derived key (PBKDF2).
/// Portable across machines - requires password.
/// </summary>
public class PortableEncryptionService : IEncryptionService
{
    private readonly string _password;
    private const int SaltSize = 16;
    private const int KeySize = 32; // 256 bits
    private const int NonceSize = 12;
    private const int TagSize = 16;
    private const int Iterations = 100000;

    public PortableEncryptionService(string password)
    {
        _password = password ?? throw new ArgumentNullException(nameof(password));
    }

    public string Encrypt(string plainText)
    {
        if (string.IsNullOrEmpty(plainText)) return plainText;

        byte[] salt = RandomNumberGenerator.GetBytes(SaltSize);
        byte[] key = DeriveKey(_password, salt);
        byte[] nonce = RandomNumberGenerator.GetBytes(NonceSize);
        byte[] plainBytes = Encoding.UTF8.GetBytes(plainText);
        byte[] cipherBytes = new byte[plainBytes.Length];
        byte[] tag = new byte[TagSize];

        using var aes = new AesGcm(key, TagSize);
        aes.Encrypt(nonce, plainBytes, cipherBytes, tag);

        // Format: salt + nonce + tag + ciphertext
        byte[] result = new byte[SaltSize + NonceSize + TagSize + cipherBytes.Length];
        Buffer.BlockCopy(salt, 0, result, 0, SaltSize);
        Buffer.BlockCopy(nonce, 0, result, SaltSize, NonceSize);
        Buffer.BlockCopy(tag, 0, result, SaltSize + NonceSize, TagSize);
        Buffer.BlockCopy(cipherBytes, 0, result, SaltSize + NonceSize + TagSize, cipherBytes.Length);

        return Convert.ToBase64String(result);
    }

    public string Decrypt(string cipherText)
    {
        if (string.IsNullOrEmpty(cipherText)) return cipherText;

        try
        {
            byte[] data = Convert.FromBase64String(cipherText);
            
            byte[] salt = new byte[SaltSize];
            byte[] nonce = new byte[NonceSize];
            byte[] tag = new byte[TagSize];
            int cipherLen = data.Length - SaltSize - NonceSize - TagSize;
            byte[] cipherBytes = new byte[cipherLen];
            byte[] plainBytes = new byte[cipherLen];

            Buffer.BlockCopy(data, 0, salt, 0, SaltSize);
            Buffer.BlockCopy(data, SaltSize, nonce, 0, NonceSize);
            Buffer.BlockCopy(data, SaltSize + NonceSize, tag, 0, TagSize);
            Buffer.BlockCopy(data, SaltSize + NonceSize + TagSize, cipherBytes, 0, cipherLen);

            byte[] key = DeriveKey(_password, salt);

            using var aes = new AesGcm(key, TagSize);
            aes.Decrypt(nonce, cipherBytes, tag, plainBytes);

            return Encoding.UTF8.GetString(plainBytes);
        }
        catch (CryptographicException)
        {
            throw new InvalidOperationException("Failed to decrypt. Invalid password or corrupted data.");
        }
    }

    private static byte[] DeriveKey(string password, byte[] salt)
    {
        using var pbkdf2 = new Rfc2898DeriveBytes(password, salt, Iterations, HashAlgorithmName.SHA256);
        return pbkdf2.GetBytes(KeySize);
    }
}

/// <summary>
/// Portable-mode encryption that asks for the password only when the vault is actually read,
/// and saves it only once it has opened the vault. A saved password that no longer works is
/// replaced the same way, so a typo or an overwritten keychain entry cannot lock the user out.
/// </summary>
public class UnlockingEncryptionService : IEncryptionService
{
    private const int Attempts = 3;
    private const string Locked =
        "Run 'o list' in your own terminal and enter the vault password.";

    private readonly ICredentialService _credentials;
    private readonly Func<string, string?> _ask;
    private string? _password;

    /// <param name="ask">Shows a prompt and returns what was typed, or null when nobody can be asked.</param>
    public UnlockingEncryptionService(ICredentialService credentials, Func<string, string?> ask)
    {
        _credentials = credentials;
        _ask = ask;
    }

    public string Decrypt(string cipherText)
    {
        var saved = _password ?? _credentials.GetPassword();
        if (!string.IsNullOrEmpty(saved) && TryDecrypt(saved, cipherText, out var plain))
        {
            _password = saved;
            return plain;
        }

        var prompt = string.IsNullOrEmpty(saved)
            ? "Vault password:"
            : "The saved password does not open this vault. Vault password:";

        for (var attempt = 0; attempt < Attempts; attempt++)
        {
            var typed = _ask(prompt);
            if (typed == null) break;
            if (typed.Length > 0 && TryDecrypt(typed, cipherText, out plain))
            {
                _password = typed;
                _credentials.SetPassword(typed);
                return plain;
            }
            prompt = "Wrong password. Vault password:";
        }

        throw new InvalidOperationException((string.IsNullOrEmpty(saved)
            ? "The vault is locked. "
            : "The saved password does not open this vault. ") + Locked);
    }

    public string Encrypt(string plainText)
    {
        _password ??= _credentials.GetPassword();
        if (string.IsNullOrEmpty(_password))
        {
            // No vault to check against: a new one, so ask twice.
            var first = _ask("New vault password:");
            if (string.IsNullOrEmpty(first) || _ask("Confirm password:") != first)
            {
                throw new InvalidOperationException("No vault password was set. " + Locked);
            }
            _password = first;
            _credentials.SetPassword(first);
        }
        return new PortableEncryptionService(_password).Encrypt(plainText);
    }

    private static bool TryDecrypt(string password, string cipherText, out string plainText)
    {
        try
        {
            plainText = new PortableEncryptionService(password).Decrypt(cipherText);
            return true;
        }
        catch (InvalidOperationException)
        {
            plainText = string.Empty;
            return false;
        }
    }
}

/// <summary>
/// Factory to create appropriate encryption service based on config.
/// </summary>
public static class EncryptionServiceFactory
{
    public static IEncryptionService Create(IConfigService configService, ICredentialService credentialService)
    {
        if (configService.IsPortableMode())
        {
            string? password = credentialService.GetPassword();
            if (string.IsNullOrEmpty(password))
            {
                throw new InvalidOperationException("Portable mode requires a password. Run 'o config set encryption portable' to set one.");
            }
            return new PortableEncryptionService(password);
        }
        
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            return new DpapiEncryptionService();
        }

        // Cross-platform 'Local' fallback: Use a persistent generated machine key
        return new MachineLocalEncryptionService();
    }
}

/// <summary>
/// Provides 'Local' encryption on non-Windows platforms by generating and storing
/// a unique machine/user key in the home directory.
/// </summary>
public class MachineLocalEncryptionService : IEncryptionService
{
    private readonly string _keyPath;
    private readonly PortableEncryptionService _aesService;

    public MachineLocalEncryptionService()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var dir = Path.Combine(home, ".opener");
        if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
        _keyPath = Path.Combine(dir, ".machine_key");

        string key = GetOrCreateKey();
        _aesService = new PortableEncryptionService(key);
    }

    private string GetOrCreateKey() => MachineKeyStore.GetOrCreateKey(_keyPath);

    public string Encrypt(string plainText) => _aesService.Encrypt(plainText);
    public string Decrypt(string cipherText) => _aesService.Decrypt(cipherText);
}

/// <summary>
/// Shared helper for generating/reading a persistent machine-local key file used to derive
/// encryption keys for local (non-portable) storage of secrets - e.g. the 'Local' encryption
/// mode key and the encrypted fallback credential file on non-Windows platforms.
/// </summary>
public static class MachineKeyStore
{
    /// <summary>
    /// Reads the key at <paramref name="keyPath"/>, creating it (and its parent directory)
    /// with a new random key if it doesn't already exist.
    /// </summary>
    public static string GetOrCreateKey(string keyPath)
    {
        var dir = Path.GetDirectoryName(keyPath);
        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
        {
            Directory.CreateDirectory(dir);
        }

        if (File.Exists(keyPath))
        {
            return File.ReadAllText(keyPath);
        }

        string newKey = Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N");
        File.WriteAllText(keyPath, newKey);
        SecureFilePermissions(keyPath);

        return newKey;
    }

    /// <summary>
    /// Restricts a sensitive file to owner read/write on Linux/macOS. No-op on Windows
    /// (ACLs are already scoped to the current user's profile there).
    /// Any failure is logged as a non-fatal warning rather than silently swallowed.
    /// </summary>
    public static void SecureFilePermissions(string path)
    {
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            return;
        }

        try
        {
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Warning: Could not restrict permissions on '{path}': {ex.Message}");
        }
    }
}

