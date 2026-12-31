using System;
using System.IO;
using Opener.Models;
using Opener.Services;
using Xunit;

namespace Opener.Tests;

[Collection("ConsoleTests")]
public sealed class LocalCommandTests : IDisposable
{
    private readonly string _dir;
    private readonly string _script;

    public LocalCommandTests()
    {
        _dir = Path.Combine(Path.GetTempPath(), "opener cmd " + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_dir);
        _script = Path.Combine(_dir, "run me.ps1");
        File.WriteAllText(_script, "");
    }

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private static ActionService.LocalCommand Resolve(string value, string[] args, params (string, string)[] defaults)
    {
        var key = new OKey { Key = "k", KeyType = OKeyType.LocalPath, Value = value };
        foreach (var (name, v) in defaults) key.DefaultParams[name] = v;
        return ActionService.ResolveLocalCommand(key, args, null);
    }

    [Fact]
    public void Split_ExistingPathWithSpaces_StaysWhole()
        => Assert.Equal(new[] { _script }, CommandLineParser.Split(_script));

    [Fact]
    public void Split_UnquotedExistingPathFollowedByArgs_SplitsAfterTheFile()
        => Assert.Equal(
            new[] { _script, "--remote-debugging-port", "9339" },
            CommandLineParser.Split(_script + "  --remote-debugging-port 9339"));

    [Fact]
    public void Split_QuotedPathAndQuotedArg_KeepsSpacesInside()
        => Assert.Equal(
            new[] { @"C:\Missing Dir\a.exe", "--name", "two words", "say \"hi\"" },
            CommandLineParser.Split("\"C:\\Missing Dir\\a.exe\" --name \"two words\" \"say \"\"hi\"\"\""));

    [Fact]
    public void Split_CommandOnPath_SplitsArgs()
        => Assert.Equal(new[] { "code", "--new-window" }, CommandLineParser.Split("code --new-window"));

    [Fact]
    public void Split_MissingPathWithSpaces_StaysWhole()
        => Assert.Equal(new[] { @"C:\No Such Dir\a.exe" }, CommandLineParser.Split(@"C:\No Such Dir\a.exe"));

    [Fact]
    public void Resolve_NoPlaceholders_PassesEveryArgThrough()
    {
        var command = Resolve(_script + " -Env dev", new[] { "-Verbose", "a=b" });

        Assert.Equal(new[] { _script, "-Env", "dev" }, command.Parts);
        Assert.Equal(new[] { "-Verbose", "a=b" }, command.PassThrough);
    }

    [Fact]
    public void Resolve_DefaultsUsed_WhenNothingPassed()
    {
        var command = Resolve(_script + " -Env <env> -Port <port>", Array.Empty<string>(), ("env", "dev"), ("port", "80"));

        Assert.Equal(new[] { _script, "-Env", "dev", "-Port", "80" }, command.Parts);
        Assert.Empty(command.Warnings);
    }

    [Fact]
    public void Resolve_PassedValuesOverrideDefaults_AndExtrasPassThrough()
    {
        var command = Resolve(_script + " -Env <env> -Port <port>", new[] { "prod", "port=90", "x=1", "-Verbose" }, ("env", "dev"), ("port", "80"));

        Assert.Equal(new[] { _script, "-Env", "prod", "-Port", "90" }, command.Parts);
        Assert.Equal(new[] { "x=1", "-Verbose" }, command.PassThrough);
    }

    [Fact]
    public void Resolve_OptionAndItsValue_DoNotFillPlaceholders()
    {
        var command = Resolve(_script + " -Env <env>", new[] { "-Name", "bob" }, ("env", "dev"));

        Assert.Equal(new[] { _script, "-Env", "dev" }, command.Parts);
        Assert.Equal(new[] { "-Name", "bob" }, command.PassThrough);
    }

    [Fact]
    public void Resolve_ValueWithSpaces_StaysOneArgument()
    {
        var command = Resolve(_script + " {0}", new[] { "two words", "rest" });

        Assert.Equal(new[] { _script, "two words" }, command.Parts);
        Assert.Equal(new[] { "rest" }, command.PassThrough);
    }
}
