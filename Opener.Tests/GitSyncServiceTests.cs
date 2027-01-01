using System.Collections.Generic;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Moq;
using Opener.Models;
using Opener.Services;
using Xunit;

namespace Opener.Tests;

public class GitSyncServiceTests : IDisposable
{
    private readonly string _tempRoot;
    private readonly string _syncRepoDir;
    private readonly string _dataFile;
    private readonly Mock<IConfigService> _configMock = new();
    private readonly Mock<IProcessRunner> _runnerMock = new();
    private readonly Mock<ICredentialService> _gitCredMock = new();

    public GitSyncServiceTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), "opener-gitsync-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempRoot);
        _syncRepoDir = Path.Combine(_tempRoot, "sync-repo");
        _dataFile = Path.Combine(_tempRoot, "opener.dat");
        File.WriteAllText(_dataFile, "mock-encrypted-vault-content");

        _configMock.Setup(c => c.GetDataFilePath()).Returns(_dataFile);
        _runnerMock.Setup(r => r.CommandExists("git")).Returns(true);
        _runnerMock.Setup(r => r.Run("git", It.IsAny<string[]>(), null, It.IsAny<TimeSpan?>(), It.IsAny<IReadOnlyDictionary<string, string>?>())).Returns(new ProcessRunResult(0, "", ""));
    }

    private GitSyncService CreateService() =>
        new GitSyncService(_configMock.Object, _runnerMock.Object, _syncRepoDir, _gitCredMock.Object);

    [Fact]
    public async Task PushAsync_NoRemoteConfigured_ReturnsFailureWithoutCallingGit()
    {
        _configMock.Setup(c => c.GetConfig()).Returns(new OpenerConfig());
        var service = CreateService();

        var result = await service.PushAsync();

        Assert.False(result.Success);
        Assert.Contains("no sync remote", result.Message, StringComparison.OrdinalIgnoreCase);
        _runnerMock.Verify(r => r.Run(It.IsAny<string>(), It.IsAny<string[]>(), It.IsAny<string?>(), It.IsAny<TimeSpan?>(), It.IsAny<IReadOnlyDictionary<string, string>?>()), Times.Never);
    }

    [Fact]
    public async Task PushAsync_GitNotOnPath_ReturnsFailure()
    {
        _configMock.Setup(c => c.GetConfig()).Returns(new OpenerConfig { GitSyncRemote = "git@github.com:me/vault.git" });
        _runnerMock.Setup(r => r.CommandExists("git")).Returns(false);
        var service = CreateService();

        var result = await service.PushAsync();

        Assert.False(result.Success);
        Assert.Contains("git", result.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task PushAsync_NoVaultFileYet_ReturnsFailure()
    {
        File.Delete(_dataFile);
        _configMock.Setup(c => c.GetConfig()).Returns(new OpenerConfig { GitSyncRemote = "git@github.com:me/vault.git" });
        var service = CreateService();

        var result = await service.PushAsync();

        Assert.False(result.Success);
        Assert.Contains("no vault file", result.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task PushAsync_SshRemote_InitializesRepoAndPushesWithoutAuthHeader()
    {
        _configMock.Setup(c => c.GetConfig()).Returns(new OpenerConfig { GitSyncRemote = "git@github.com:me/vault.git" });
        var service = CreateService();

        var result = await service.PushAsync();

        Assert.True(result.Success);
        _runnerMock.Verify(r => r.Run("git", It.Is<string[]>(a => a.Contains("init")), null, It.IsAny<TimeSpan?>(), It.IsAny<IReadOnlyDictionary<string, string>?>()), Times.Once);
        _runnerMock.Verify(r => r.Run("git", It.Is<string[]>(a =>
            a.Contains("push") && !a.Any(x => x.Contains("extraheader"))), null, It.IsAny<TimeSpan?>(), null), Times.Once);
        Assert.True(File.Exists(Path.Combine(_syncRepoDir, "opener.dat")));
    }

    [Fact]
    public async Task PushAsync_HttpsRemoteWithStoredToken_InjectsAuthHeaderPerInvocationOnlyAndNeverPersistsIt()
    {
        _configMock.Setup(c => c.GetConfig()).Returns(new OpenerConfig { GitSyncRemote = "https://github.com/me/vault.git" });
        _gitCredMock.Setup(c => c.GetPassword()).Returns("ghp_supersecrettoken");
        var service = CreateService();

        var result = await service.PushAsync();

        Assert.True(result.Success);
        _runnerMock.Verify(r => r.Run("git", It.Is<string[]>(a =>
            a.Contains("push") && !a.Any(x => x.Contains("extraheader"))), null, It.IsAny<TimeSpan?>(),
            It.Is<IReadOnlyDictionary<string, string>>(e => e.Values.Contains("http.extraheader") && e.Values.Any(v => v.StartsWith("AUTHORIZATION: basic ")))), Times.Once);

        // The token must only ever appear in the in-memory process arguments for that one
        // call - never written into any file under the sync repo (e.g. via git config).
        foreach (var file in Directory.GetFiles(_syncRepoDir, "*", SearchOption.AllDirectories))
        {
            Assert.DoesNotContain("ghp_supersecrettoken", File.ReadAllText(file));
        }
    }

    [Fact]
    public async Task PushAsync_HttpsRemoteWithoutStoredToken_PushesWithoutAuthHeader()
    {
        _configMock.Setup(c => c.GetConfig()).Returns(new OpenerConfig { GitSyncRemote = "https://github.com/me/vault.git" });
        _gitCredMock.Setup(c => c.GetPassword()).Returns((string?)null);
        var service = CreateService();

        var result = await service.PushAsync();

        Assert.True(result.Success);
        _runnerMock.Verify(r => r.Run("git", It.Is<string[]>(a =>
            a.Contains("push") && !a.Any(x => x.Contains("extraheader"))), null, It.IsAny<TimeSpan?>(), null), Times.Once);
    }

    [Fact]
    public async Task PullAsync_ConflictOrFailure_AbortsMergeAndDoesNotTouchLocalVault()
    {
        _configMock.Setup(c => c.GetConfig()).Returns(new OpenerConfig { GitSyncRemote = "git@github.com:me/vault.git" });
        _runnerMock.Setup(r => r.Run("git", It.Is<string[]>(a => a.Contains("pull")), null, It.IsAny<TimeSpan?>(), It.IsAny<IReadOnlyDictionary<string, string>?>()))
            .Returns(new ProcessRunResult(1, "", "CONFLICT (add/add): merge conflict in opener.dat"));
        var originalContent = File.ReadAllText(_dataFile);
        var service = CreateService();

        var result = await service.PullAsync();

        Assert.False(result.Success);
        _runnerMock.Verify(r => r.Run("git", It.Is<string[]>(a => a.Contains("merge") && a.Contains("--abort")), null, It.IsAny<TimeSpan?>(), It.IsAny<IReadOnlyDictionary<string, string>?>()), Times.Once);
        Assert.Equal(originalContent, File.ReadAllText(_dataFile));
    }

    [Fact]
    public async Task PullAsync_Success_BacksUpCurrentVaultBeforeOverwriting()
    {
        _configMock.Setup(c => c.GetConfig()).Returns(new OpenerConfig { GitSyncRemote = "git@github.com:me/vault.git" });
        _runnerMock.Setup(r => r.Run("git", It.Is<string[]>(a => a.Contains("pull")), null, It.IsAny<TimeSpan?>(), It.IsAny<IReadOnlyDictionary<string, string>?>()))
            .Returns<string, string[], string?, TimeSpan?, IReadOnlyDictionary<string, string>?>((_, _, _, _, _) =>
            {
                Directory.CreateDirectory(_syncRepoDir);
                File.WriteAllText(Path.Combine(_syncRepoDir, "opener.dat"), "pulled-content-from-remote");
                return new ProcessRunResult(0, "", "");
            });

        var service = CreateService();
        var result = await service.PullAsync();

        Assert.True(result.Success);
        Assert.Equal("pulled-content-from-remote", File.ReadAllText(_dataFile));

        var backupDir = Path.Combine(_tempRoot, ".backup");
        Assert.True(Directory.Exists(backupDir));
        var backups = Directory.GetFiles(backupDir, "opener_backup_*.dat");
        Assert.Single(backups);
        Assert.Equal("mock-encrypted-vault-content", File.ReadAllText(backups[0]));
    }

    [Fact]
    public async Task PullAsync_NoRemoteConfigured_ReturnsFailureWithoutCallingGit()
    {
        _configMock.Setup(c => c.GetConfig()).Returns(new OpenerConfig());
        var service = CreateService();

        var result = await service.PullAsync();

        Assert.False(result.Success);
        _runnerMock.Verify(r => r.Run(It.IsAny<string>(), It.IsAny<string[]>(), It.IsAny<string?>(), It.IsAny<TimeSpan?>(), It.IsAny<IReadOnlyDictionary<string, string>?>()), Times.Never);
    }

    [Fact]
    public void IsConfigured_RequiresBothRemoteAndGitOnPath()
    {
        _configMock.Setup(c => c.GetConfig()).Returns(new OpenerConfig { GitSyncRemote = "git@github.com:me/vault.git" });
        var service = CreateService();

        Assert.True(service.IsConfigured());

        _runnerMock.Setup(r => r.CommandExists("git")).Returns(false);
        Assert.False(service.IsConfigured());
    }

    // ---- GetStatusAsync ----

    private const string Remote = "git@github.com:me/vault.git";

    /// <summary>What `git rev-parse origin/main:opener.dat` returns; null = remote has no vault.</summary>
    private void SetRemoteVaultHash(string? hash) =>
        _runnerMock.Setup(r => r.Run("git", It.Is<string[]>(a => a.Contains("rev-parse")), null, It.IsAny<TimeSpan?>(), It.IsAny<IReadOnlyDictionary<string, string>?>()))
            .Returns(hash == null ? new ProcessRunResult(128, "", "unknown revision") : new ProcessRunResult(0, hash + "\n", ""));

    private static string BlobHash(string content)
    {
        var bytes = System.Text.Encoding.UTF8.GetBytes(content);
        using var sha = System.Security.Cryptography.IncrementalHash.CreateHash(System.Security.Cryptography.HashAlgorithmName.SHA1);
        sha.AppendData(System.Text.Encoding.ASCII.GetBytes($"blob {bytes.Length}\0"));
        sha.AppendData(bytes);
        return Convert.ToHexString(sha.GetHashAndReset()).ToLowerInvariant();
    }

    private const string OriginalContent = "mock-encrypted-vault-content";

    [Fact]
    public async Task GetStatusAsync_NoRemote_IsNotConfigured()
    {
        _configMock.Setup(c => c.GetConfig()).Returns(new OpenerConfig());

        var status = await CreateService().GetStatusAsync();

        Assert.Equal(SyncState.NotConfigured, status.State);
    }

    [Fact]
    public async Task GetStatusAsync_LocalMatchesRemote_IsInSync()
    {
        _configMock.Setup(c => c.GetConfig()).Returns(new OpenerConfig { GitSyncRemote = Remote });
        SetRemoteVaultHash(BlobHash(OriginalContent));

        var status = await CreateService().GetStatusAsync();

        Assert.Equal(SyncState.InSync, status.State);
    }

    [Fact]
    public async Task GetStatusAsync_RemoteHasNoVault_NeedsPush()
    {
        _configMock.Setup(c => c.GetConfig()).Returns(new OpenerConfig { GitSyncRemote = Remote });
        SetRemoteVaultHash(null);

        var status = await CreateService().GetStatusAsync();

        Assert.Equal(SyncState.PushNeeded, status.State);
    }

    [Fact]
    public async Task GetStatusAsync_AfterPush_RecordsLastSuccess()
    {
        _configMock.Setup(c => c.GetConfig()).Returns(new OpenerConfig { GitSyncRemote = Remote });
        var service = CreateService();
        await service.PushAsync();
        SetRemoteVaultHash(BlobHash(OriginalContent));

        var status = await service.GetStatusAsync();

        Assert.Equal(SyncState.InSync, status.State);
        Assert.NotNull(status.LastSuccessUtc);
        Assert.Null(status.LastError);
    }

    [Fact]
    public async Task GetStatusAsync_VaultEditedAfterPush_NeedsPush()
    {
        _configMock.Setup(c => c.GetConfig()).Returns(new OpenerConfig { GitSyncRemote = Remote });
        var service = CreateService();
        await service.PushAsync();
        File.WriteAllText(_dataFile, "edited-vault");
        SetRemoteVaultHash(BlobHash(OriginalContent));

        var status = await service.GetStatusAsync();

        Assert.Equal(SyncState.PushNeeded, status.State);
    }

    [Fact]
    public async Task GetStatusAsync_RemoteChangedAfterPush_NeedsPull()
    {
        _configMock.Setup(c => c.GetConfig()).Returns(new OpenerConfig { GitSyncRemote = Remote });
        var service = CreateService();
        await service.PushAsync();
        SetRemoteVaultHash(BlobHash("vault-from-another-machine"));

        var status = await service.GetStatusAsync();

        Assert.Equal(SyncState.PullNeeded, status.State);
    }

    [Fact]
    public async Task GetStatusAsync_BothChangedAfterPush_IsDiverged()
    {
        _configMock.Setup(c => c.GetConfig()).Returns(new OpenerConfig { GitSyncRemote = Remote });
        var service = CreateService();
        await service.PushAsync();
        File.WriteAllText(_dataFile, "edited-vault");
        SetRemoteVaultHash(BlobHash("vault-from-another-machine"));

        var status = await service.GetStatusAsync();

        Assert.Equal(SyncState.Diverged, status.State);
    }

    [Fact]
    public async Task GetStatusAsync_NeverSyncedAndVaultsDiffer_IsDiverged()
    {
        _configMock.Setup(c => c.GetConfig()).Returns(new OpenerConfig { GitSyncRemote = Remote });
        SetRemoteVaultHash(BlobHash("vault-from-another-machine"));

        var status = await CreateService().GetStatusAsync();

        Assert.Equal(SyncState.Diverged, status.State);
    }

    [Fact]
    public async Task GetStatusAsync_FetchFails_IsRemoteUnreachable()
    {
        _configMock.Setup(c => c.GetConfig()).Returns(new OpenerConfig { GitSyncRemote = Remote });
        _runnerMock.Setup(r => r.Run("git", It.Is<string[]>(a => a.Contains("fetch")), null, It.IsAny<TimeSpan?>(), It.IsAny<IReadOnlyDictionary<string, string>?>()))
            .Returns(new ProcessRunResult(128, "", "fatal: unable to access remote"));

        var status = await CreateService().GetStatusAsync();

        Assert.Equal(SyncState.RemoteUnreachable, status.State);
        Assert.Contains("unable to access", status.Detail);
    }

    [Fact]
    public async Task GetStatusAsync_FailedPushIsReportedUntilNextSuccess()
    {
        _configMock.Setup(c => c.GetConfig()).Returns(new OpenerConfig { GitSyncRemote = Remote });
        var service = CreateService();
        _runnerMock.Setup(r => r.Run("git", It.Is<string[]>(a => a.Contains("push")), null, It.IsAny<TimeSpan?>(), It.IsAny<IReadOnlyDictionary<string, string>?>()))
            .Returns(new ProcessRunResult(1, "", "denied"));
        await service.PushAsync();
        SetRemoteVaultHash(null);

        var failed = await service.GetStatusAsync();
        Assert.Contains("denied", failed.LastError);
        Assert.NotNull(failed.LastAttemptUtc);
        Assert.Null(failed.LastSuccessUtc);

        _runnerMock.Setup(r => r.Run("git", It.Is<string[]>(a => a.Contains("push")), null, It.IsAny<TimeSpan?>(), It.IsAny<IReadOnlyDictionary<string, string>?>()))
            .Returns(new ProcessRunResult(0, "", ""));
        await service.PushAsync();
        var ok = await service.GetStatusAsync();
        Assert.Null(ok.LastError);
        Assert.NotNull(ok.LastSuccessUtc);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
        {
            try { Directory.Delete(_tempRoot, recursive: true); } catch { /* best-effort cleanup */ }
        }
    }

    [Theory]
    [InlineData("http://git.example.test/vault.git")]
    [InlineData("HTTP://192.168.1.10:3000/me/vault.git")]
    public async Task PlainHttpRemoteWithToken_IsRefusedAndNothingIsSent(string remote)
    {
        _configMock.Setup(c => c.GetConfig()).Returns(new OpenerConfig { GitSyncRemote = remote });
        _gitCredMock.Setup(c => c.GetPassword()).Returns("token");
        var service = CreateService();

        var push = await service.PushAsync();
        var pull = await service.PullAsync();
        var status = await service.GetStatusAsync();

        Assert.False(push.Success);
        Assert.False(pull.Success);
        Assert.Contains("clear-sync-token", push.Message);
        Assert.Equal(SyncState.RemoteUnreachable, status.State);
        _runnerMock.Verify(r => r.Run(It.IsAny<string>(), It.IsAny<string[]>(), It.IsAny<string?>(), It.IsAny<TimeSpan?>(), It.IsAny<IReadOnlyDictionary<string, string>?>()), Times.Never);
    }

    [Theory]
    [InlineData("http://localhost:3000/vault.git", "token")]
    [InlineData("http://127.0.0.1:3000/vault.git", "token")]
    [InlineData("http://git.example.test/vault.git", null)]
    public async Task PlainHttpRemote_OnThisMachineOrWithoutToken_StillPushes(string remote, string? token)
    {
        _configMock.Setup(c => c.GetConfig()).Returns(new OpenerConfig { GitSyncRemote = remote });
        _gitCredMock.Setup(c => c.GetPassword()).Returns(token);

        var result = await CreateService().PushAsync();

        Assert.True(result.Success, result.Message);
    }
}
