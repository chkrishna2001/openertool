using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;

namespace Opener.Services;

public record SyncResult(bool Success, string Message);

/// <summary>
/// Pushes/pulls the already-encrypted vault file through a git remote instead of
/// relying on a cloud-storage client's local sync agent (which the project's own
/// CLOUD_SYNC_RESEARCH.md documents as unreliable for direct file I/O, e.g. OneDrive
/// Files-On-Demand). Git only ever sees ciphertext - it's used purely as a versioned
/// transport for a binary blob, not as a place to diff/merge secrets.
/// </summary>
public enum SyncState
{
    NotConfigured,
    GitMissing,
    /// <summary>Neither this machine nor the remote has a vault yet.</summary>
    NothingToSync,
    InSync,
    /// <summary>Local vault changed since the last sync; remote did not.</summary>
    PushNeeded,
    /// <summary>Remote vault changed since the last sync; local did not.</summary>
    PullNeeded,
    /// <summary>Both changed (or the two never synced and differ): a human must pick a side.</summary>
    Diverged,
    /// <summary>The remote could not be contacted, so remote state is unknown.</summary>
    RemoteUnreachable,
}

/// <param name="State">Where the vault stands relative to the remote.</param>
/// <param name="Detail">One-line human explanation, including the command to run when action is needed.</param>
/// <param name="LastSuccessUtc">Last successful push or pull recorded on this machine, if any.</param>
/// <param name="LastAttemptUtc">Last push attempt (successful or not) recorded on this machine, if any.</param>
/// <param name="LastError">Error of the last failed attempt; null once a later attempt succeeded.</param>
public record SyncStatusInfo(SyncState State, string Detail, DateTime? LastSuccessUtc, DateTime? LastAttemptUtc, string? LastError);

public interface IGitSyncService
{
    bool IsConfigured();
    Task<SyncResult> PushAsync();
    Task<SyncResult> PullAsync();

    /// <summary>
    /// Fetches the remote and compares it with the local vault, so the answer reflects what is
    /// actually on both sides rather than just what is configured.
    /// </summary>
    Task<SyncStatusInfo> GetStatusAsync();
}

public class GitSyncService : IGitSyncService
{
    private const string CommandName = "git";
    private const string VaultFileName = "opener.dat";
    private const string Branch = "main";

    private readonly IConfigService _configService;
    private readonly IProcessRunner _runner;
    private readonly ICredentialService _gitCredentialService;
    private readonly string _syncRepoDir;

    public GitSyncService(IConfigService configService, IProcessRunner? runner = null, string? syncRepoDirOverride = null, ICredentialService? gitCredentialService = null)
    {
        _configService = configService;
        _runner = runner ?? new SystemProcessRunner();
        _gitCredentialService = gitCredentialService ?? CredentialServiceFactory.Create("git-sync");
        var home = ExecutionContextHelper.GetExecutionContextPath();
        _syncRepoDir = syncRepoDirOverride ?? Path.Combine(home, ".opener", "sync-repo");
    }

    public bool IsConfigured()
    {
        var conf = _configService.GetConfig();
        return !string.IsNullOrWhiteSpace(conf.GitSyncRemote) && _runner.CommandExists(CommandName);
    }

    public async Task<SyncResult> PushAsync()
    {
        var conf = _configService.GetConfig();
        if (string.IsNullOrWhiteSpace(conf.GitSyncRemote))
        {
            return new SyncResult(false, "No sync remote configured. Run 'o config set-sync-remote <url>' first.");
        }
        if (!_runner.CommandExists(CommandName))
        {
            return new SyncResult(false, "git is not installed or not on PATH.");
        }

        if (PlainHttpTokenRefusal(conf.GitSyncRemote) is { } refusal)
        {
            return new SyncResult(false, refusal);
        }

        return await Task.Run(() =>
        {
            try
            {
                var dataFile = _configService.GetDataFilePath();
                if (!File.Exists(dataFile))
                {
                    return new SyncResult(false, "No vault file to sync yet.");
                }

                EnsureRepo(conf.GitSyncRemote);

                File.Copy(dataFile, Path.Combine(_syncRepoDir, VaultFileName), true);

                RunGit(new[] { "add", "." });
                // A "nothing to commit" exit is expected and not an error - fall through to push
                // in case earlier commits are still unpushed (e.g. a prior push attempt failed).
                RunGit(new[] { "commit", "-m", $"sync {DateTime.UtcNow:yyyy-MM-ddTHH:mm:ssZ}" });

                var pushResult = RunGitWithAuth(new[] { "push", "-u", "origin", Branch }, conf.GitSyncRemote);
                if (pushResult.ExitCode != 0)
                {
                    var error = $"Push failed: {FirstLine(pushResult.StandardError)}";
                    RecordFailure(error);
                    return new SyncResult(false, error);
                }

                RecordSuccess(GitBlobHash(dataFile));
                return new SyncResult(true, "Pushed to sync remote.");
            }
            catch (Exception ex)
            {
                var error = $"Push failed: {ex.Message}";
                RecordFailure(error);
                return new SyncResult(false, error);
            }
        });
    }

    public async Task<SyncResult> PullAsync()
    {
        var conf = _configService.GetConfig();
        if (string.IsNullOrWhiteSpace(conf.GitSyncRemote))
        {
            return new SyncResult(false, "No sync remote configured. Run 'o config set-sync-remote <url>' first.");
        }
        if (!_runner.CommandExists(CommandName))
        {
            return new SyncResult(false, "git is not installed or not on PATH.");
        }

        if (PlainHttpTokenRefusal(conf.GitSyncRemote) is { } refusal)
        {
            return new SyncResult(false, refusal);
        }

        return await Task.Run(() =>
        {
            try
            {
                EnsureRepo(conf.GitSyncRemote);

                var pullResult = RunGitWithAuth(new[] { "pull", "--no-rebase", "origin", Branch }, conf.GitSyncRemote);
                if (pullResult.ExitCode != 0)
                {
                    // Leave the sync repo in a clean state for the next attempt instead of
                    // stuck mid-merge. This is a best-effort cleanup, not a resolution.
                    RunGit(new[] { "merge", "--abort" });
                    return new SyncResult(false,
                        "Pull failed or conflicted - this can happen if two machines changed the vault before syncing. " +
                        $"No local changes were made. Details: {FirstLine(pullResult.StandardError)}");
                }

                // Rewrite the working copy straight from the committed blob, so a copy left behind by an
                // older version (with CRLF conversion applied) cannot be mistaken for the remote's vault.
                RunGit(new[] { "checkout", "HEAD", "--", VaultFileName });

                var pulledFile = Path.Combine(_syncRepoDir, VaultFileName);
                if (!File.Exists(pulledFile))
                {
                    return new SyncResult(false, "Sync remote has no vault file yet - nothing to pull.");
                }

                var dataFile = _configService.GetDataFilePath();
                if (File.Exists(dataFile))
                {
                    SnapshotBeforeOverwrite(dataFile);
                }

                var destDir = Path.GetDirectoryName(dataFile);
                if (!string.IsNullOrEmpty(destDir) && !Directory.Exists(destDir))
                {
                    Directory.CreateDirectory(destDir);
                }

                File.Copy(pulledFile, dataFile, true);

                RecordSuccess(GitBlobHash(dataFile));
                return new SyncResult(true, "Pulled from sync remote. Your previous vault was backed up to .backup/ first.");
            }
            catch (Exception ex)
            {
                return new SyncResult(false, $"Pull failed: {ex.Message}");
            }
        });
    }

    public async Task<SyncStatusInfo> GetStatusAsync()
    {
        var conf = _configService.GetConfig();
        var state = LoadState();
        var lastSuccess = ParseTime(state, "lastSuccess");
        var lastAttempt = ParseTime(state, "lastAttempt");
        var lastError = state.TryGetValue("lastError", out var e) && !string.IsNullOrEmpty(e) ? e : null;

        SyncStatusInfo Make(SyncState s, string detail) => new(s, detail, lastSuccess, lastAttempt, lastError);

        if (string.IsNullOrWhiteSpace(conf.GitSyncRemote))
        {
            return Make(SyncState.NotConfigured, "No sync remote configured.");
        }
        if (!_runner.CommandExists(CommandName))
        {
            return Make(SyncState.GitMissing, "git is not installed or not on PATH.");
        }
        if (PlainHttpTokenRefusal(conf.GitSyncRemote) is { } refusal)
        {
            return Make(SyncState.RemoteUnreachable, refusal);
        }

        return await Task.Run(() =>
        {
            try
            {
                var dataFile = _configService.GetDataFilePath();
                var localHash = File.Exists(dataFile) ? GitBlobHash(dataFile) : null;
                state.TryGetValue("syncedHash", out var syncedHash);
                if (string.IsNullOrEmpty(syncedHash)) syncedHash = null;

                EnsureRepo(conf.GitSyncRemote);

                string? remoteHash = null;
                var fetch = RunGitWithAuth(new[] { "fetch", "origin", Branch }, conf.GitSyncRemote);
                if (fetch.ExitCode != 0)
                {
                    // A brand-new empty remote has no branch yet: that is "nothing pushed", not an outage.
                    if (!fetch.StandardError.Contains("couldn't find remote ref", StringComparison.OrdinalIgnoreCase))
                    {
                        var local = localHash == null ? "no local vault"
                            : localHash == syncedHash ? "your vault is unchanged since the last sync"
                            : "your vault has changes since the last sync";
                        return Make(SyncState.RemoteUnreachable,
                            $"Could not reach the sync remote ({FirstLine(fetch.StandardError)}); {local}.");
                    }
                }
                else
                {
                    var rev = RunGit(new[] { "rev-parse", $"origin/{Branch}:{VaultFileName}" });
                    if (rev.ExitCode == 0 && !string.IsNullOrWhiteSpace(rev.StandardOutput))
                    {
                        remoteHash = rev.StandardOutput.Trim();
                    }
                }

                if (localHash == null && remoteHash == null)
                {
                    return Make(SyncState.NothingToSync, "No vault on this machine or on the remote yet.");
                }
                if (localHash == remoteHash)
                {
                    // Self-heal the baseline (e.g. synced by an older version that kept no record).
                    if (syncedHash != localHash) SaveState(state, s => s["syncedHash"] = localHash!);
                    return Make(SyncState.InSync, "Local vault matches the remote.");
                }
                if (remoteHash == null)
                {
                    return Make(SyncState.PushNeeded, "The remote has no vault yet. Run 'o sync push'.");
                }
                if (localHash == null)
                {
                    return Make(SyncState.PullNeeded, "No local vault, but the remote has one. Run 'o sync pull'.");
                }
                if (syncedHash == null)
                {
                    return Make(SyncState.Diverged,
                        "This machine has never synced with this remote and the two vaults differ. " +
                        "'o sync pull' takes the remote's (your current vault is backed up first); " +
                        "'o sync push' overwrites the remote with yours.");
                }

                var localChanged = localHash != syncedHash;
                var remoteChanged = remoteHash != syncedHash;
                if (localChanged && remoteChanged)
                {
                    return Make(SyncState.Diverged,
                        "Both this machine and the remote changed since the last sync. " +
                        "'o sync pull' takes the remote's (your current vault is backed up first); " +
                        "'o sync push' overwrites the remote with yours.");
                }
                return localChanged
                    ? Make(SyncState.PushNeeded, "Local changes are not on the remote yet. Run 'o sync push'.")
                    : Make(SyncState.PullNeeded, "The remote has a newer vault. Run 'o sync pull'.");
            }
            catch (Exception ex)
            {
                return Make(SyncState.RemoteUnreachable, $"Could not check the sync remote: {ex.Message}");
            }
        });
    }

    // Sync bookkeeping lives beside the sync repo (not inside it, so it is never committed or pushed).
    private string StateFile => _syncRepoDir.TrimEnd('/', '\\') + ".state";

    private Dictionary<string, string> LoadState()
    {
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        try
        {
            if (!File.Exists(StateFile)) return map;
            foreach (var line in File.ReadAllLines(StateFile))
            {
                var idx = line.IndexOf('=');
                if (idx > 0) map[line[..idx]] = line[(idx + 1)..];
            }
        }
        catch
        {
            // Bookkeeping only: a corrupt or unreadable file just means "no history".
        }
        return map;
    }

    private void SaveState(Dictionary<string, string> state, Action<Dictionary<string, string>> change)
    {
        try
        {
            change(state);
            var lines = new List<string>();
            foreach (var kv in state) lines.Add($"{kv.Key}={kv.Value.Replace('\r', ' ').Replace('\n', ' ')}");
            File.WriteAllLines(StateFile, lines);
        }
        catch
        {
            // Never let bookkeeping fail a sync.
        }
    }

    private void RecordSuccess(string syncedHash)
    {
        var now = DateTime.UtcNow.ToString("O", System.Globalization.CultureInfo.InvariantCulture);
        SaveState(LoadState(), s =>
        {
            s["lastSuccess"] = now;
            s["lastAttempt"] = now;
            s["lastError"] = string.Empty;
            s["syncedHash"] = syncedHash;
        });
    }

    private void RecordFailure(string error)
    {
        var now = DateTime.UtcNow.ToString("O", System.Globalization.CultureInfo.InvariantCulture);
        SaveState(LoadState(), s =>
        {
            s["lastAttempt"] = now;
            s["lastError"] = error;
        });
    }

    private static DateTime? ParseTime(Dictionary<string, string> state, string key) =>
        state.TryGetValue(key, out var v) &&
        DateTime.TryParse(v, System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.RoundtripKind, out var t)
            ? t.ToUniversalTime()
            : null;

    /// <summary>Same value `git hash-object` gives, so it can be compared with `git rev-parse ref:path`.</summary>
    private static string GitBlobHash(string path)
    {
        var content = File.ReadAllBytes(path);
        var header = Encoding.ASCII.GetBytes($"blob {content.Length}\0");
        using var sha = System.Security.Cryptography.IncrementalHash.CreateHash(System.Security.Cryptography.HashAlgorithmName.SHA1);
        sha.AppendData(header);
        sha.AppendData(content);
        return Convert.ToHexString(sha.GetHashAndReset()).ToLowerInvariant();
    }

    private void EnsureRepo(string remote)
    {
        Directory.CreateDirectory(_syncRepoDir);

        if (!Directory.Exists(Path.Combine(_syncRepoDir, ".git")))
        {
            RunGit(new[] { "init" });
            RunGit(new[] { "checkout", "-b", Branch });
        }

        // A local-only identity so commits never fail on a machine with no global git
        // user.email/user.name configured - this repo is never inspected by a human.
        RunGit(new[] { "config", "user.email", "opener-cli@local" });
        RunGit(new[] { "config", "user.name", "Opener CLI" });
        // The vault is an opaque binary blob: never let a global core.autocrlf (the Windows default)
        // rewrite its line endings, or the checked-out file stops matching what git stores.
        RunGit(new[] { "config", "core.autocrlf", "false" });

        var addResult = RunGit(new[] { "remote", "add", "origin", remote });
        if (addResult.ExitCode != 0)
        {
            RunGit(new[] { "remote", "set-url", "origin", remote });
        }
    }

    /// <summary>
    /// Snapshots the current vault into the same .backup/ folder/naming convention
    /// BackupCommand uses, before a pull overwrites it.
    /// </summary>
    private void SnapshotBeforeOverwrite(string dataFile)
    {
        var backupDir = Path.Combine(Path.GetDirectoryName(dataFile) ?? ".", ".backup");
        Directory.CreateDirectory(backupDir);
        var backupFile = Path.Combine(backupDir, $"opener_backup_{DateTime.Now:yyyyMMdd_HHmmss}.dat");
        File.Copy(dataFile, backupFile, true);
    }

    private ProcessRunResult RunGit(string[] args)
    {
        var full = new List<string> { "-C", _syncRepoDir };
        full.AddRange(args);
        return _runner.Run(CommandName, full.ToArray());
    }

    private ProcessRunResult RunGitWithAuth(string[] args, string remote)
    {
        var full = new List<string> { "-C", _syncRepoDir };
        full.AddRange(args);
        return _runner.Run(CommandName, full.ToArray(), environment: BuildAuthEnvironment(remote));
    }

    /// <summary>
    /// A token must never cross the network unencrypted. Returns why the remote is refused,
    /// or null when it is fine: not plain http, on this machine, or no token stored.
    /// </summary>
    private string? PlainHttpTokenRefusal(string remote)
    {
        if (!remote.StartsWith("http://", StringComparison.OrdinalIgnoreCase)) return null;
        if (Uri.TryCreate(remote, UriKind.Absolute, out var uri) && uri.IsLoopback) return null;
        if (string.IsNullOrEmpty(_gitCredentialService.GetPassword())) return null;

        return "The sync token is not sent over plain http. Use an https:// or SSH remote, " +
               "or remove the token with 'o config clear-sync-token'.";
    }

    /// <summary>
    /// SSH remotes need no help here - they use the user's existing SSH agent/keys like
    /// any other git operation. HTTPS remotes get a token (if one is stored) injected as
    /// a one-off header for this single invocation only - never written to git config or
    /// disk, and never appearing in the remote URL. It is handed over in GIT_CONFIG_*
    /// environment variables (git 2.31+), because a command line is visible in process lists.
    /// </summary>
    private Dictionary<string, string>? BuildAuthEnvironment(string remote)
    {
        if (!remote.StartsWith("http", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var token = _gitCredentialService.GetPassword();
        if (string.IsNullOrEmpty(token))
        {
            return null;
        }

        var basicAuth = Convert.ToBase64String(Encoding.UTF8.GetBytes($"x-access-token:{token}"));
        // Add to any entries the user's environment already holds instead of replacing them.
        int.TryParse(Environment.GetEnvironmentVariable("GIT_CONFIG_COUNT"), out var count);
        return new Dictionary<string, string>
        {
            ["GIT_CONFIG_COUNT"] = (count + 1).ToString(System.Globalization.CultureInfo.InvariantCulture),
            [$"GIT_CONFIG_KEY_{count}"] = "http.extraheader",
            [$"GIT_CONFIG_VALUE_{count}"] = $"AUTHORIZATION: basic {basicAuth}",
        };
    }

    private static string FirstLine(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return "(no error output)";
        var idx = text.IndexOfAny(new[] { '\r', '\n' });
        return idx >= 0 ? text[..idx] : text;
    }
}
