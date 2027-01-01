using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;

namespace Opener.Services;

public interface ICredentialService
{
    string? GetPassword();
    void SetPassword(string password);
    void ClearPassword();
}

public static class CredentialServiceFactory
{
    /// <summary>
    /// Creates a credential store. <paramref name="purpose"/> selects which credential
    /// slot to address (e.g. "vault" for the portable-mode unlock password, "git-sync"
    /// for a git remote's access token) so unrelated secrets never share a slot.
    /// </summary>
    public static ICredentialService Create(string purpose = "vault")
    {
        var scope = ScopeFor(
            ExecutionContextHelper.GetExecutionContextPath(),
            ExecutionContextHelper.GetHomeDirectory());
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            return new WindowsCredentialService(purpose, scope);
        }
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
        {
            return new SecretToolCredentialService(purpose: purpose, scope: scope);
        }
        if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
        {
            return new MacKeychainCredentialService(purpose: purpose, scope: scope);
        }
        return new FileCredentialService(purpose: purpose);
    }

    /// <summary>
    /// The OS keychain is one per user, whatever OPENER_HOME says. Without a suffix per home, a
    /// sandbox, test or dev build overwrites or deletes the real vault's saved password.
    /// Empty for the normal home, so existing saved passwords are still found.
    /// </summary>
    internal static string ScopeFor(string home, string userProfile)
    {
        static string Normalize(string path)
        {
            var full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
            return OperatingSystem.IsWindows() ? full.ToUpperInvariant() : full;
        }

        var normalized = Normalize(home);
        if (!string.IsNullOrEmpty(userProfile) && normalized == Normalize(userProfile)) return string.Empty;

        var hash = System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(normalized));
        return "_" + Convert.ToHexString(hash, 0, 6);
    }
}

/// <summary>
/// Fallback for platforms/environments where no OS keychain integration is available
/// (e.g. secret-tool/security missing, or an unrecognized OS).
/// Stores the password encrypted (AES-256-GCM, via the same machine-derived-key pattern
/// used by <see cref="MachineLocalEncryptionService"/>) in a file in the user's home
/// directory - never in plain text.
/// </summary>
public class FileCredentialService : ICredentialService
{
    private readonly string _path;
    private readonly string _keyPath;

    public FileCredentialService(string? basePathOverride = null, string purpose = "vault")
    {
        var home = basePathOverride ?? ExecutionContextHelper.GetExecutionContextPath();
        var dir = Path.Combine(home, ".opener");
        var suffix = purpose == "vault" ? string.Empty : $"_{purpose}";
        _path = Path.Combine(dir, $".internal_pass{suffix}");
        _keyPath = Path.Combine(dir, $".cred_key{suffix}");
    }

    public string? GetPassword()
    {
        if (!File.Exists(_path)) return null;
        try
        {
            var key = MachineKeyStore.GetOrCreateKey(_keyPath);
            var encryptor = new PortableEncryptionService(key);
            var cipherText = File.ReadAllText(_path);
            return encryptor.Decrypt(cipherText);
        }
        catch
        {
            return null;
        }
    }

    public void SetPassword(string password)
    {
        var dir = Path.GetDirectoryName(_path);
        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);

        var key = MachineKeyStore.GetOrCreateKey(_keyPath);
        var encryptor = new PortableEncryptionService(key);
        File.WriteAllText(_path, encryptor.Encrypt(password));
        MachineKeyStore.SecureFilePermissions(_path);
    }

    public void ClearPassword()
    {
        if (File.Exists(_path)) File.Delete(_path);
    }
}

/// <summary>
/// Linux credential store backed by the freedesktop.org Secret Service, via the
/// `secret-tool` CLI (part of libsecret; typically ships with GNOME Keyring/KWallet
/// integration). Falls back to the encrypted file-based store when `secret-tool`
/// is not present on PATH, or when a keychain call unexpectedly fails.
/// </summary>
public class SecretToolCredentialService : ICredentialService
{
    private const string CommandName = "secret-tool";

    private readonly IProcessRunner _runner;
    private readonly ICredentialService _fallback;
    private readonly string _account;
    private readonly string _serviceAttribute;

    public SecretToolCredentialService(IProcessRunner? runner = null, ICredentialService? fallback = null, string purpose = "vault", string scope = "")
    {
        _runner = runner ?? new SystemProcessRunner();
        _fallback = fallback ?? new FileCredentialService(purpose: purpose);
        _account = Environment.UserName;
        _serviceAttribute = (purpose == "vault" ? "opener" : $"opener-{purpose}") + scope;
    }

    private bool IsAvailable => _runner.CommandExists(CommandName);

    public string? GetPassword()
    {
        if (!IsAvailable) return _fallback.GetPassword();

        try
        {
            var result = _runner.Run(CommandName, new[] { "lookup", "service", _serviceAttribute, "username", _account });
            if (result.ExitCode == 0 && !string.IsNullOrEmpty(result.StandardOutput))
            {
                return result.StandardOutput.TrimEnd('\r', '\n');
            }
            // Not found in the keychain doesn't necessarily mean no password exists - if
            // SetPassword had to fall back to the file store (e.g. no keyring daemon
            // available), that's where it actually lives. Check there too before giving up.
            return _fallback.GetPassword();
        }
        catch
        {
            return _fallback.GetPassword();
        }
    }

    public void SetPassword(string password)
    {
        if (!IsAvailable)
        {
            _fallback.SetPassword(password);
            return;
        }

        try
        {
            var result = _runner.Run(
                CommandName,
                new[] { "store", "--label=Opener CLI", "service", _serviceAttribute, "username", _account },
                password);

            if (result.ExitCode != 0)
            {
                throw new InvalidOperationException($"secret-tool store failed: {result.StandardError}");
            }
        }
        catch
        {
            _fallback.SetPassword(password);
        }
    }

    public void ClearPassword()
    {
        if (IsAvailable)
        {
            try
            {
                _runner.Run(CommandName, new[] { "clear", "service", _serviceAttribute, "username", _account });
            }
            catch
            {
                // Best-effort; fall through to also clear any stale fallback file below.
            }
        }

        _fallback.ClearPassword();
    }
}

/// <summary>
/// macOS credential store backed by the login Keychain, via the `security` CLI.
/// Falls back to the encrypted file-based store when `security` is not present
/// on PATH, or when a keychain call unexpectedly fails.
/// </summary>
public class MacKeychainCredentialService : ICredentialService
{
    private const string CommandName = "security";

    private readonly IProcessRunner _runner;
    private readonly ICredentialService _fallback;
    private readonly string _account;
    private readonly string _serviceName;

    public MacKeychainCredentialService(IProcessRunner? runner = null, ICredentialService? fallback = null, string purpose = "vault", string scope = "")
    {
        _runner = runner ?? new SystemProcessRunner();
        _fallback = fallback ?? new FileCredentialService(purpose: purpose);
        _account = Environment.UserName;
        _serviceName = (purpose == "vault" ? "opener" : $"opener-{purpose}") + scope;
    }

    private bool IsAvailable => _runner.CommandExists(CommandName);

    public string? GetPassword()
    {
        if (!IsAvailable) return _fallback.GetPassword();

        try
        {
            var result = _runner.Run(CommandName, new[] { "find-generic-password", "-a", _account, "-s", _serviceName, "-w" });
            if (result.ExitCode == 0)
            {
                var value = result.StandardOutput.TrimEnd('\r', '\n');
                if (!string.IsNullOrEmpty(value))
                {
                    return value;
                }
            }
            // Not found in the keychain doesn't necessarily mean no password exists - if
            // SetPassword had to fall back to the file store (e.g. keychain access denied
            // in a headless environment), that's where it actually lives. Check there too
            // before giving up.
            return _fallback.GetPassword();
        }
        catch
        {
            return _fallback.GetPassword();
        }
    }

    public void SetPassword(string password)
    {
        if (!IsAvailable)
        {
            _fallback.SetPassword(password);
            return;
        }

        if (TryStoreInKeychain(password)) return;

        // An older item left in the keychain would be read ahead of the file.
        DeleteKeychainItem();
        _fallback.SetPassword(password);
    }

    // `security -i` reads one command per line into a 4096-byte buffer.
    private const int MaxCommandLength = 4000;

    /// <summary>
    /// Hands the password to `security -i` on stdin, because a command line is visible in
    /// process lists. Its exit code does not say enough, so the item is read back.
    /// </summary>
    private bool TryStoreInKeychain(string password)
    {
        if (password.IndexOfAny(new[] { '\r', '\n', '\0' }) >= 0) return false;

        // -U: update the item in place if one already exists for this account/service.
        var command = $"add-generic-password -a {Quote(_account)} -s {Quote(_serviceName)} -w {Quote(password)} -U\n";
        if (Encoding.UTF8.GetByteCount(command) > MaxCommandLength) return false;

        try
        {
            _runner.Run(CommandName, new[] { "-i" }, command);
            var check = _runner.Run(CommandName, new[] { "find-generic-password", "-a", _account, "-s", _serviceName, "-w" });
            return check.ExitCode == 0 && check.StandardOutput.TrimEnd('\r', '\n') == password;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>Quoting as `security -i` splits a line: inside quotes, a backslash escapes.</summary>
    private static string Quote(string value) =>
        "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";

    private void DeleteKeychainItem()
    {
        try
        {
            _runner.Run(CommandName, new[] { "delete-generic-password", "-a", _account, "-s", _serviceName });
        }
        catch
        {
            // Best-effort.
        }
    }

    public void ClearPassword()
    {
        if (IsAvailable) DeleteKeychainItem();

        _fallback.ClearPassword();
    }
}

[SupportedOSPlatform("windows")]
public class WindowsCredentialService : ICredentialService
{
    private readonly string _credentialTarget;

    public WindowsCredentialService(string purpose = "vault", string scope = "")
    {
        _credentialTarget = (purpose == "vault" ? "OpenerTool_PortableKey" : $"OpenerTool_{purpose}") + scope;
    }

    public string? GetPassword()
    {
        bool success = CredRead(_credentialTarget, CRED_TYPE_GENERIC, 0, out IntPtr credentialPtr);
        if (!success) return null;

        try
        {
            var credential = Marshal.PtrToStructure<CREDENTIAL>(credentialPtr);
            if (credential.CredentialBlob != IntPtr.Zero && credential.CredentialBlobSize > 0)
            {
                byte[] passwordBytes = new byte[credential.CredentialBlobSize];
                Marshal.Copy(credential.CredentialBlob, passwordBytes, 0, (int)credential.CredentialBlobSize);
                return Encoding.UTF8.GetString(passwordBytes);
            }
            return null;
        }
        finally
        {
            CredFree(credentialPtr);
        }
    }

    public void SetPassword(string password)
    {
        byte[] passwordBytes = Encoding.UTF8.GetBytes(password);

        var credential = new CREDENTIAL
        {
            Type = CRED_TYPE_GENERIC,
            TargetName = _credentialTarget,
            CredentialBlobSize = (uint)passwordBytes.Length,
            CredentialBlob = Marshal.AllocHGlobal(passwordBytes.Length),
            Persist = CRED_PERSIST_LOCAL_MACHINE,
            UserName = Environment.UserName
        };

        try
        {
            Marshal.Copy(passwordBytes, 0, credential.CredentialBlob, passwordBytes.Length);
            bool success = CredWrite(ref credential, 0);
            if (!success)
            {
                throw new Exception($"Failed to save credential. Error: {Marshal.GetLastWin32Error()}");
            }
        }
        finally
        {
            Marshal.FreeHGlobal(credential.CredentialBlob);
        }
    }

    public void ClearPassword()
    {
        CredDelete(_credentialTarget, CRED_TYPE_GENERIC, 0);
    }

    // P/Invoke declarations
    private const int CRED_TYPE_GENERIC = 1;
    private const int CRED_PERSIST_LOCAL_MACHINE = 2;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct CREDENTIAL
    {
        public uint Flags;
        public uint Type;
        public string TargetName;
        public string Comment;
        public System.Runtime.InteropServices.ComTypes.FILETIME LastWritten;
        public uint CredentialBlobSize;
        public IntPtr CredentialBlob;
        public uint Persist;
        public uint AttributeCount;
        public IntPtr Attributes;
        public string TargetAlias;
        public string UserName;
    }

    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool CredRead(string target, int type, int reservedFlag, out IntPtr credentialPtr);

    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool CredWrite([In] ref CREDENTIAL credential, uint flags);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool CredFree(IntPtr credential);

    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool CredDelete(string target, int type, int flags);
}
