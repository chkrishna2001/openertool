using System.Diagnostics;
using Opener.Services;

namespace Opener.Tests;

/// <summary>Runs the built CLI as a process: exit codes and stdout/stderr only exist there.</summary>
public sealed class ExitCodeTests : IDisposable
{
    private readonly string _sandbox = Directory.CreateTempSubdirectory("opener-exit-").FullName;

    public void Dispose() => Directory.Delete(_sandbox, true);

    private (int Code, string Out, string Err) Run(params string[] args) => RunIn(_sandbox, null, args);

    private (int Code, string Out, string Err) RunIn(string workingDirectory, string? home, params string[] args)
    {
        var psi = new ProcessStartInfo("dotnet")
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            WorkingDirectory = workingDirectory
        };
        psi.ArgumentList.Add("exec");
        // The test host's runtime may be newer than the CLI's target framework.
        psi.ArgumentList.Add("--roll-forward");
        psi.ArgumentList.Add("Major");
        psi.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "Opener.dll"));
        foreach (var arg in args) psi.ArgumentList.Add(arg);
        psi.Environment["OPENER_HOME"] = _sandbox;
        psi.Environment["OPENER_DATA_DIR"] = _sandbox;
        if (home != null) psi.Environment["HOME"] = home;

        using var process = Process.Start(psi)!;
        process.StandardInput.Close();
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        process.WaitForExit();
        return (process.ExitCode, stdout.Result, stderr.Result);
    }

    [Theory]
    [InlineData("nope", "-r")]
    [InlineData("view", "nope")]
    [InlineData("delete", "nope")]
    [InlineData("change-type", "nope", "Text")]
    [InlineData("update", "nope", "x")]
    [InlineData("import", "missing.dat")]
    [InlineData("zzz", "-s", "-r")]
    public void Failure_ExitsNonZero_AndKeepsStdoutEmpty(params string[] args)
    {
        var (code, stdout, stderr) = Run(args);

        Assert.NotEqual(0, code);
        Assert.Equal(string.Empty, stdout.Trim());
        Assert.NotEqual(string.Empty, stderr.Trim());
    }

    [Fact]
    public void Success_ExitsZero_AndPrintsOnlyTheValue()
    {
        Assert.Equal(0, Run("add", "greeting", "hello").Code);

        var (code, stdout, _) = Run("greeting", "-r");

        Assert.Equal(0, code);
        Assert.Equal("hello", stdout.Trim());
    }

    [Fact]
    public void SetLocation_SavesARelativePathAsAFullPath()
    {
        Assert.Equal(0, Run("config", "set-location", Path.Combine("vault", "opener.dat")).Code);

        var config = File.ReadAllText(Path.Combine(_sandbox, ".opener", "config.json"));
        using var json = System.Text.Json.JsonDocument.Parse(config);
        var saved = json.RootElement.EnumerateObject()
            .Single(p => p.Name.Equals("StorageLocation", StringComparison.OrdinalIgnoreCase))
            .Value.GetString()!;

        Assert.True(Path.IsPathFullyQualified(saved), saved);
        Assert.EndsWith(Path.Combine("vault", "opener.dat"), saved);
    }

    // OPENER_HOME gives this its own keychain slot, so the real saved password is never touched.
    [Fact]
    public void SetPortable_OnAVaultFromAnotherMachine_KeepsItsKeys()
    {
        Assert.Equal(0, Run("add", "old", "local-value").Code);
        var vault = Directory.GetFiles(_sandbox, "opener.dat", SearchOption.AllDirectories).Single();
        var pulled = new PortableEncryptionService("pw-from-elsewhere")
            .Encrypt("[{\"Key\":\"greeting\",\"Value\":\"hello\",\"KeyType\":2}]");
        File.WriteAllText(vault, pulled);

        try
        {
            Assert.NotEqual(0, Run("config", "set-encryption", "portable", "-p", "wrong", "-y").Code);
            Assert.Equal(pulled, File.ReadAllText(vault));

            Assert.Equal(0, Run("config", "set-encryption", "portable", "-p", "pw-from-elsewhere", "-y").Code);
            Assert.Equal(pulled, File.ReadAllText(vault));
        }
        finally
        {
            Run("config", "set-encryption", "local", "-y"); // also removes the sandbox's saved password
        }
    }

    [Theory]
    [InlineData("config", "show")]
    [InlineData("list")]
    [InlineData("view", "nope")]
    [InlineData("nope", "-r")]
    [InlineData("export", "out.dat", "-p", "pw")]
    [InlineData("backup")]
    [InlineData("delete", "nope")]
    [InlineData("sync", "status")]
    [InlineData("--version")]
    public void ReadingWithNoVault_CreatesNeitherFileNorFolder(params string[] args)
    {
        Run(args);

        Assert.False(Directory.Exists(Path.Combine(_sandbox, "Opener")));
    }

    [Fact]
    public void ConfigShow_ReportsACustomLocation_WithoutCreatingIt()
    {
        var folder = Path.Combine(_sandbox, "custom");
        Assert.Equal(0, Run("config", "set-location", Path.Combine(folder, "opener.dat")).Code);
        if (Directory.Exists(folder)) Directory.Delete(folder, true);

        var (code, stdout, _) = Run("config", "show");

        Assert.Equal(0, code);
        Assert.Contains("custom", stdout.ReplaceLineEndings(""));
        Assert.False(Directory.Exists(folder));

        Assert.Equal(0, Run("add", "greeting", "hello").Code);
        Assert.True(File.Exists(Path.Combine(folder, "opener.dat")));
    }

    [Fact]
    public void SearchWithSeveralMatches_DoesNotPrintATableAsTheValue()
    {
        Run("add", "api-dev", "a");
        Run("add", "api-uat", "b");

        var (code, stdout, stderr) = Run("api", "-s", "-r");

        Assert.NotEqual(0, code);
        Assert.Equal(string.Empty, stdout.Trim());
        Assert.Contains("api-dev", stderr);
    }

    [Fact]
    public void TextKey_IsStored_Listed_AndSurvivesExportAndImport()
    {
        Assert.Equal(0, Run("add", "note", "room-4", "-t", "Text").Code);
        var export = Path.Combine(_sandbox, "out.dat");
        Assert.Equal(0, Run("export", export, "-p", "pw").Code);
        Assert.Equal(0, Run("delete", "note", "-y").Code);
        Assert.Equal(0, Run("import", export, "-p", "pw").Code);

        var (code, stdout, _) = Run("list");

        Assert.Equal(0, code);
        Assert.Contains("Text", stdout);
        Assert.Contains("room-4", stdout);
        Assert.Equal("room-4", Run("note", "-r").Out.Trim());
    }

    [Fact]
    public void FailedRun_NamesTheKeysUsed_ButNotTheirValues()
    {
        Run("add", "api-token", "s3cr3t-value");
        // Port 9 has no listener, so the request fails.
        Run("add", "ticket", """{"url":"http://127.0.0.1:9/{0}","headers":{"Authorization":"Bearer {{key:api-token}}"}}""", "-t", "Rest");

        var (code, stdout, stderr) = Run("ticket", "PROJ-1");

        Assert.NotEqual(0, code);
        Assert.Contains("Keys used: ticket -> api-token", stderr);
        Assert.DoesNotContain("s3cr3t-value", stdout + stderr);
    }

    [Fact]
    public void SuccessfulRun_PrintsNoKeyList()
    {
        Run("add", "api-token", "s3cr3t-value");
        Run("add", "line", "token={{key:api-token}}", "-t", "Template");

        var (code, stdout, stderr) = Run("line", "-r");

        Assert.Equal(0, code);
        Assert.Equal("token=s3cr3t-value", stdout.Trim());
        Assert.DoesNotContain("Keys used", stderr);
    }

    // Windows does not take the home directory from HOME.
    [Fact]
    public void MissingHome_KeepsTheMachineKeyThere_NotInTheCurrentDirectory()
    {
        if (OperatingSystem.IsWindows()) return;

        var home = Path.Combine(_sandbox, "missing-home");
        var a = Directory.CreateDirectory(Path.Combine(_sandbox, "a")).FullName;
        var b = Directory.CreateDirectory(Path.Combine(_sandbox, "b")).FullName;

        var added = RunIn(a, home, "add", "greeting", "hello");
        Assert.True(added.Code == 0, added.Err);

        var (code, stdout, stderr) = RunIn(b, home, "greeting", "-r");

        Assert.True(code == 0, stderr);
        Assert.Equal("hello", stdout.Trim());
        Assert.False(Directory.Exists(Path.Combine(a, ".opener")));
        Assert.False(Directory.Exists(Path.Combine(b, ".opener")));
        Assert.True(File.Exists(Path.Combine(home, ".opener", ".machine_key")));
    }

    [Theory]
    [InlineData("relative-home", "home directory")]
    [InlineData("a-file/home", "a-file")] // cannot be created, even by root
    public void UnusableHome_IsAnOrdinaryError(string home, string expected)
    {
        if (OperatingSystem.IsWindows()) return;

        File.WriteAllText(Path.Combine(_sandbox, "a-file"), string.Empty);
        if (home.Contains('/')) home = Path.Combine(_sandbox, home);

        var (code, stdout, stderr) = RunIn(_sandbox, home, "add", "greeting", "hello");

        Assert.Equal(1, code);
        Assert.Equal(string.Empty, stdout.Trim());
        // The console wraps long lines.
        Assert.Contains(expected, stderr.ReplaceLineEndings(""));
        Assert.DoesNotContain("Unhandled exception", stderr);
    }

    [Fact]
    public void DefaultDataRoot_IsAbsolute() =>
        Assert.True(Path.IsPathFullyQualified(ConfigService.GetDefaultDataRoot()));
}
