using System;
using System.Collections.Generic;
using System.CommandLine;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Moq;
using Opener.Commands;
using Opener.Models;
using Opener.Services;
using Spectre.Console.Testing;
using Xunit;

namespace Opener.Tests;

[Collection("ConsoleTests")]
public class ReservedKeyNameTests
{
    private readonly Mock<IStorageService> _storage = new();
    private readonly Mock<IActionService> _action = new();
    private readonly Mock<IConfigService> _config = new();
    private readonly TestConsole _console = new();
    private readonly List<OKey> _keys = new();
    private readonly OpenerRootCommand _root;

    public ReservedKeyNameTests()
    {
        _console.Profile.Width = 500;
        _config.Setup(c => c.GetConfig()).Returns(new OpenerConfig());
        _storage.Setup(s => s.GetKeys()).Returns(_keys);
        _root = new OpenerRootCommand(
            _config.Object,
            _storage.Object,
            _action.Object,
            new Mock<ICredentialService>().Object,
            new Mock<IGraphAuthService>().Object,
            new Mock<IGitSyncService>().Object,
            _console);
    }

    private void AssertNotSaved() => _storage.Verify(s => s.SaveKeys(It.IsAny<List<OKey>>()), Times.Never);

    private OKey Store(string name)
    {
        var key = new OKey { Key = name, Value = "stored", KeyType = OKeyType.Text };
        _keys.Add(key);
        return key;
    }

    [Fact]
    public async Task Add_RefusesEveryRegisteredCommandName_InAnyCase()
    {
        var names = _root.Subcommands.SelectMany(c => c.Aliases).ToList();
        Assert.Contains("list", names);
        Assert.Contains("change-type", names);

        foreach (var name in names.Concat(names.Select(n => n.ToUpperInvariant())))
        {
            await _root.InvokeAsync(new[] { "add", name, "value" });
            Assert.Contains($"'{name}' is reserved", _console.Output);
        }

        Assert.Empty(_keys);
        AssertNotSaved();
    }

    [Fact]
    public async Task Add_AcceptsAnOrdinaryName()
    {
        await _root.InvokeAsync(new[] { "add", "listing", "value" });

        Assert.Equal("listing", Assert.Single(_keys).Key);
    }

    [Theory]
    [InlineData("list")]
    [InlineData("add")]
    [InlineData("config")]
    public async Task ExistingKey_RunsAfterDoubleDash(string name)
    {
        var key = Store(name);

        await _root.InvokeAsync(new[] { "--", name });

        _action.Verify(a => a.ExecuteAsync(key, It.IsAny<string[]>(), false, false, false), Times.Once);
    }

    [Fact]
    public async Task ExistingKey_CanBeViewedUpdatedRetypedAndDeleted()
    {
        var key = Store("list");

        await _root.InvokeAsync(new[] { "view", "list" });
        Assert.Contains("stored", _console.Output);

        await _root.InvokeAsync(new[] { "update", "list", "newer" });
        Assert.Equal("newer", key.Value);

        await _root.InvokeAsync(new[] { "change-type", "list", "Data" });
        Assert.Equal(OKeyType.Data, key.KeyType);

        await _root.InvokeAsync(new[] { "delete", "list", "-y" });
        Assert.Empty(_keys);
    }

    [Fact]
    public async Task Import_KeepsAReservedName_AndWarns()
    {
        var file = Path.GetTempFileName();
        try
        {
            var imported = new List<OKey>
            {
                new() { Key = "Sync", Value = "a", KeyType = OKeyType.Text },
                new() { Key = "jira", Value = "b", KeyType = OKeyType.Text }
            };
            var json = JsonSerializer.Serialize(imported, OpenerJsonContext.Default.ListOKey);
            File.WriteAllText(file, new PortableEncryptionService("pw").Encrypt(json));

            await _root.InvokeAsync(new[] { "import", file, "--password", "pw" });

            Assert.Equal(new[] { "Sync", "jira" }, _keys.Select(k => k.Key));
            Assert.Contains("'o -- Sync'", _console.Output);
            Assert.DoesNotContain("'o -- jira'", _console.Output);
        }
        finally
        {
            File.Delete(file);
        }
    }
}
