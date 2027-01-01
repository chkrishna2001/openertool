using System.Collections.Generic;
using System.CommandLine;
using System.Linq;
using System.Threading.Tasks;
using Moq;
using Opener.Commands;
using Opener.Models;
using Opener.Services;
using Spectre.Console.Testing;
using Xunit;

namespace Opener.Tests;

[Collection("ConsoleTests")]
public class ChangeTypeCommandTests
{
    private const string Secret = "not!base32!SECRETVALUE";

    private readonly Mock<IStorageService> _storage = new();
    private readonly Mock<IConfigService> _config = new();
    private readonly Mock<IGitSyncService> _sync = new();
    private readonly TestConsole _console = new();

    public ChangeTypeCommandTests()
    {
        _console.Profile.Width = 500;
        _config.Setup(c => c.GetConfig()).Returns(new OpenerConfig());
    }

    private async Task<OKey> Change(string type, string value = Secret, OKeyType from = OKeyType.Data, string name = "k")
    {
        var key = new OKey
        {
            Key = "k",
            KeyType = from,
            Value = value,
            Description = "kept",
            Elevated = true,
            UrlAliases = new() { ["env"] = new() { ["d"] = "-dev" } },
            DefaultParams = new() { ["user"] = "sam" }
        };
        _storage.Setup(s => s.GetKeys()).Returns(new List<OKey> { key });

        await new ChangeTypeCommand(_storage.Object, _console, _config.Object, _sync.Object).InvokeAsync(new[] { name, type });
        return key;
    }

    private void AssertSaved() => _storage.Verify(s => s.SaveKeys(It.IsAny<List<OKey>>()), Times.Once);

    private void AssertNotSaved() => _storage.Verify(s => s.SaveKeys(It.IsAny<List<OKey>>()), Times.Never);

    [Fact]
    public async Task DataToText_KeepsEverythingElse_AndSaysItIsNoLongerSecret()
    {
        var key = await Change("text");

        Assert.Equal(OKeyType.Text, key.KeyType);
        Assert.Equal(Secret, key.Value);
        Assert.Equal("kept", key.Description);
        Assert.True(key.Elevated);
        Assert.Equal("-dev", key.UrlAliases["env"]["d"]);
        Assert.Equal("sam", key.DefaultParams["user"]);
        Assert.Contains("no longer treated as a secret", _console.Output);
        Assert.DoesNotContain("SECRETVALUE", _console.Output);
        AssertSaved();
    }

    [Theory]
    [InlineData(OKeyType.Text, "Data")]
    [InlineData(OKeyType.Data, "JsonData")]
    [InlineData(OKeyType.WebPath, "Template")]
    public async Task ChangeThatExposesNothingNew_HasNoNote(OKeyType from, string to)
    {
        var key = await Change(to, "{}", from);

        Assert.Equal(to, key.KeyType.ToString());
        Assert.DoesNotContain("Note:", _console.Output);
        AssertSaved();
    }

    [Theory]
    [InlineData("JBSWY3DPEHPK3PXP")]
    [InlineData("otpauth://totp/x:sam?secret=JBSWY3DPEHPK3PXP&issuer=x")]
    public async Task ToTotp_StoresTheSecret_AsAddDoes(string value)
    {
        var key = await Change("Totp", value);

        Assert.Equal(OKeyType.Totp, key.KeyType);
        Assert.Equal("JBSWY3DPEHPK3PXP", key.Value);
        Assert.Contains("cannot change type back", _console.Output);
        Assert.DoesNotContain("JBSWY3DPEHPK3PXP", _console.Output);
        AssertSaved();
    }

    [Theory]
    [InlineData("Data")]
    [InlineData("Text")]
    [InlineData("Template")]
    [InlineData("WebPath")]
    public async Task FromTotp_IsRefused(string to)
    {
        var key = await Change(to, "JBSWY3DPEHPK3PXP", OKeyType.Totp);

        Assert.Equal(OKeyType.Totp, key.KeyType);
        Assert.Contains("never displays a TOTP seed", _console.Output);
        Assert.DoesNotContain("JBSWY3DPEHPK3PXP", _console.Output);
        Assert.True(CliOutput.Failed);
        AssertNotSaved();
    }

    [Theory]
    [InlineData("JsonData", """{"a":1}""")]
    [InlineData("Rest", """{"url":"https://h/u"}""")]
    [InlineData("Rest", "{'url':'https://h/u'}")]
    [InlineData("Rest", """{"steps":[{"url":"https://h/a"},{"url":"https://h/b"}]}""")]
    public async Task ToAJsonType_AcceptsAFittingValue(string type, string value)
    {
        var key = await Change(type, value);

        Assert.Equal(type, key.KeyType.ToString());
        Assert.Equal(value, key.Value);
        AssertSaved();
    }

    [Theory]
    [InlineData("Totp", Secret)]
    [InlineData("JsonData", Secret)]
    [InlineData("Rest", Secret)]
    [InlineData("Rest", "{}")]
    [InlineData("Rest", "null")]
    [InlineData("Rest", "\"SECRETVALUE\"")]
    [InlineData("Rest", """{"steps":[]}""")]
    [InlineData("Rest", """{"steps":[{"url":"https://h"},{"method":"SECRETVALUE"}]}""")]
    [InlineData("EmailTemplate", "-")]
    public async Task ValueThatDoesNotFit_ChangesNothing_AndIsNotQuoted(string type, string value)
    {
        var key = await Change(type, value);

        Assert.Equal(OKeyType.Data, key.KeyType);
        Assert.Equal(value, key.Value);
        Assert.Contains("Nothing was changed", _console.Output);
        Assert.DoesNotContain("SECRETVALUE", _console.Output);
        Assert.DoesNotContain("'!'", _console.Output);
        Assert.True(CliOutput.Failed);
        AssertNotSaved();
    }

    [Theory]
    [InlineData("Nope", "k")]
    [InlineData("99", "k")]
    [InlineData("4", "k")]
    [InlineData("Text", "missing")]
    public async Task UnknownTypeOrKey_Fails(string type, string name)
    {
        var key = await Change(type, name: name);

        Assert.Equal(OKeyType.Data, key.KeyType);
        Assert.Contains(name == "k" ? "Unknown type" : "not found", _console.Output);
        AssertNotSaved();
    }

    [Fact]
    public async Task SameType_SavesNothing()
    {
        await Change("data");

        Assert.Contains("already Data", _console.Output);
        AssertNotSaved();
    }

    [Fact]
    public async Task Change_TriggersAutoSync()
    {
        _config.Setup(c => c.GetConfig()).Returns(new OpenerConfig { AutoSyncEnabled = true });
        _sync.Setup(s => s.PushAsync()).ReturnsAsync(new SyncResult(true, string.Empty));

        await Change("Text");
        await AutoSyncCoordinator.WaitForPendingAsync(System.TimeSpan.FromSeconds(5));

        Assert.Contains(_sync.Invocations, i => i.Method.Name.StartsWith("Push"));
    }
}
