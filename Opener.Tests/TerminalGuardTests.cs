using System;
using System.Collections.Generic;
using System.CommandLine.Builder;
using System.CommandLine.Parsing;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using Moq;
using Opener.Commands;
using Opener.Models;
using Opener.Services;
using Spectre.Console;
using Spectre.Console.Testing;
using Xunit;

namespace Opener.Tests;

/// <summary>Secrets are not printed when stdout is a terminal, and are when it is not.</summary>
[Collection("ConsoleTests")]
public class TerminalGuardTests
{
    private const string Secret = "SECRETVALUE";
    private const string Seed = "JBSWY3DPEHPK3PXP";

    private static readonly List<OKey> Vault = new()
    {
        new() { Key = "token", KeyType = OKeyType.Data, Value = Secret },
        new() { Key = "note", KeyType = OKeyType.Text, Value = "Daily at 10, room 4" },
        new() { Key = "quote", KeyType = OKeyType.Template, Value = "> {{key:note}}" },
        new() { Key = "call", KeyType = OKeyType.Template, Value = "{{key:api}}" },
        new() { Key = "settings", KeyType = OKeyType.JsonData, Value = """{"password":"SECRETVALUE"}""" },
        new() { Key = "otp", KeyType = OKeyType.Totp, Value = Seed },
        new() { Key = "site", KeyType = OKeyType.WebPath, Value = "https://example.com/{0}" },
        new() { Key = "tool", KeyType = OKeyType.LocalPath, Value = "mytool --flag" },
        new() { Key = "greet", KeyType = OKeyType.Template, Value = "Hello {0}" },
        new() { Key = "header", KeyType = OKeyType.Template, Value = "Bearer {{key:token}}" },
        new() { Key = "link", KeyType = OKeyType.Template, Value = "see {{key:site}}" },
        new() { Key = "api", KeyType = OKeyType.Rest, Value = """{"url":"https://h/u","headers":{"Authorization":"Bearer SECRETVALUE"}}""" },
        new() { Key = "mail", KeyType = OKeyType.EmailTemplate, Value = """{"to":"a@b.c","subject":"s","body":"mail body"}""" },
    };

    private sealed record Result(string Output, List<string> Copied);

    /// <summary>Everything written to stdout or stderr, by either route.</summary>
    private static async Task<string> Capture(Func<TestConsole, Task> run)
    {
        var console = new TestConsole();
        console.Profile.Width = 500;
        var originalConsole = AnsiConsole.Console;
        var originalOut = Console.Out;
        var originalError = Console.Error;
        var plain = new StringWriter();
        AnsiConsole.Console = console;
        Console.SetOut(plain);
        Console.SetError(plain);
        try
        {
            await run(console);
        }
        finally
        {
            AnsiConsole.Console = originalConsole;
            Console.SetOut(originalOut);
            Console.SetError(originalError);
        }

        return console.Output + plain;
    }

    private static Mock<IStorageService> Storage()
    {
        var storage = new Mock<IStorageService>();
        storage.Setup(s => s.GetKeys()).Returns(Vault);
        return storage;
    }

    private static async Task<Result> Run(string key, bool terminal, bool returnValue = true, bool force = false, string[]? args = null, string response = """{"access_token":"SECRETRESPONSE"}""")
    {
        var sender = new Mock<IHttpRequestSender>();
        sender.Setup(s => s.SendAsync(It.IsAny<HttpRequestMessage>()))
            .ReturnsAsync(new HttpCallResult(200, true, response));
        var copied = new List<string>();
        var guard = new TerminalGuard(() => terminal) { ForcePrint = force };

        var output = await Capture(_ => new ActionService(storageService: Storage().Object, emailService: new Mock<IEmailService>().Object, httpRequestSender: sender.Object, guard: guard, setClipboard: copied.Add)
            .ExecuteAsync(Vault.Single(k => k.Key == key), args ?? Array.Empty<string>(), returnValue));

        return new Result(output, copied);
    }

    [Theory]
    [InlineData("token")]
    [InlineData("settings")]
    [InlineData("header")]
    public async Task Return_OfASecret_IsRefusedInATerminal(string key)
    {
        var result = await Run(key, terminal: true);

        Assert.DoesNotContain(Secret, result.Output);
        Assert.Contains("Not printed:", result.Output);
        Assert.Contains($"$(o {key} -r)", result.Output);
        Assert.Contains("--force-print", result.Output);
        Assert.DoesNotContain("Keys used", result.Output);
        Assert.True(CliOutput.Failed);
    }

    [Theory]
    [InlineData("token", false, false)]
    [InlineData("token", true, true)]
    [InlineData("settings", false, false)]
    [InlineData("settings", true, true)]
    [InlineData("header", false, false)]
    [InlineData("header", true, true)]
    public async Task Return_OfASecret_PrintsWhenRedirectedOrForced(string key, bool terminal, bool force)
    {
        var result = await Run(key, terminal, force: force);

        Assert.Contains(Secret, result.Output);
        Assert.DoesNotContain("Not printed", result.Output);
    }

    [Fact]
    public async Task ReferenceTypedAsAnArgument_IsGuardedToo()
    {
        var result = await Run("greet", terminal: true, args: new[] { "{{key:token}}" });

        Assert.DoesNotContain(Secret, result.Output);
        Assert.Contains("Not printed:", result.Output);
    }

    [Theory]
    [InlineData("note", "Daily at 10, room 4")]
    [InlineData("quote", "> Daily at 10, room 4")]
    [InlineData("site", "https://example.com/")]
    [InlineData("tool", "mytool --flag")]
    [InlineData("greet", "Hello")]
    [InlineData("link", "see https://example.com/{0}")]
    [InlineData("mail", "mail body")]
    public async Task Return_OfANonSecret_PrintsInATerminal(string key, string expected)
    {
        var result = await Run(key, terminal: true);

        Assert.Contains(expected, result.Output);
        Assert.DoesNotContain("Not printed", result.Output);
    }

    [Fact]
    public async Task TotpCode_PrintsInATerminal()
    {
        var result = await Run("otp", terminal: true);

        Assert.Matches(@"^\d{6}\s*$", result.Output);
    }

    [Fact]
    public async Task JsonData_Run_InATerminal_CopiesButDoesNotPrint()
    {
        var result = await Run("settings", terminal: true, returnValue: false);

        Assert.Contains(Secret, Assert.Single(result.Copied));
        Assert.DoesNotContain(Secret, result.Output);
        Assert.Contains("copied to clipboard", result.Output);
        Assert.Contains("--force-print", result.Output);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public async Task JsonData_Run_CopiesAndPrintsWhenRedirectedOrForced(bool terminal, bool force)
    {
        var result = await Run("settings", terminal, returnValue: false, force: force);

        Assert.Single(result.Copied);
        Assert.Contains(Secret, result.Output);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public async Task RestResponse_IsPrintedEverywhere(bool terminal, bool returnValue)
    {
        var result = await Run("api", terminal, returnValue: returnValue);

        Assert.Contains("SECRETRESPONSE", result.Output);
        Assert.DoesNotContain("Not printed", result.Output);
    }

    [Fact]
    public async Task ReferenceToARestKey_GivesItsDefinition_AndIsNotGuarded()
    {
        var result = await Run("call", terminal: true);

        Assert.Contains(Vault.Single(k => k.Key == "api").Value, result.Output);
        Assert.DoesNotContain("Not printed", result.Output);
    }

    private static Task<string> Command(bool terminal, params string[] args) => Capture(async console =>
    {
        var config = new Mock<IConfigService>();
        config.Setup(c => c.GetConfig()).Returns(new OpenerConfig());
        var guard = new TerminalGuard(() => terminal);
        var root = new OpenerRootCommand(config.Object, Storage().Object,
            new ActionService(storageService: Storage().Object, guard: guard), new Mock<ICredentialService>().Object,
            new Mock<IGraphAuthService>().Object, new Mock<IGitSyncService>().Object, console, guard: guard);

        Assert.Equal(0, await new CommandLineBuilder(root).UseDefaults().Build().InvokeAsync(args));
    });

    public static IEnumerable<object[]> ViewForms(string key) => new[]
    {
        new object[] { new[] { "view", key } },
        new object[] { new[] { key, "-v" } },
        new object[] { new[] { key, "--view" } },
    };

    [Theory]
    [MemberData(nameof(ViewForms), "token")]
    [MemberData(nameof(ViewForms), "settings")]
    public async Task View_OfASecret_IsRefusedInATerminal(string[] args)
    {
        var output = await Command(terminal: true, args);

        Assert.DoesNotContain(Secret, output);
        Assert.Contains("Not printed:", output);
        Assert.Contains("--force-print", output);
    }

    [Theory]
    [MemberData(nameof(ViewForms), "token")]
    public async Task View_OfASecret_PrintsWhenRedirected(string[] args)
    {
        Assert.Contains(Secret, await Command(terminal: false, args));
    }

    [Theory]
    [InlineData("view", "token", "--force-print")]
    [InlineData("--force-print", "view", "token")]
    [InlineData("token", "-v", "--force-print")]
    [InlineData("--force-print", "token", "-r")]
    [InlineData("token", "-r", "--force-print")]
    public async Task ForcePrint_Overrides(params string[] args)
    {
        Assert.Contains(Secret, await Command(terminal: true, args));
    }

    [Theory]
    [MemberData(nameof(ViewForms), "note")]
    [MemberData(nameof(ViewForms), "api")]
    public async Task View_OfTextAndRest_ShowsTheValueInATerminal(string[] args)
    {
        var output = await Command(terminal: true, args);

        Assert.DoesNotContain("Not printed", output);
        Assert.Contains(args.Contains("api") ? Secret : "Daily at 10", output);
    }

    [Fact]
    public async Task List_PreviewsText_AndMasksData()
    {
        var output = await Command(terminal: true, "list");

        Assert.Contains("Daily at 10, room 4", output);
        Assert.Contains("********", output);
    }

    [Theory]
    [MemberData(nameof(ViewForms), "site")]
    [MemberData(nameof(ViewForms), "header")]
    public async Task View_OfANonSecret_PrintsInATerminal(string[] args)
    {
        var output = await Command(terminal: true, args);

        Assert.DoesNotContain("Not printed", output);
        Assert.DoesNotContain(Secret, output);
        Assert.Contains("Value", output);
    }

    [Theory]
    [InlineData(true, "view", "otp")]
    [InlineData(false, "view", "otp")]
    [InlineData(true, "view", "otp", "--force-print")]
    [InlineData(false, "--force-print", "view", "otp")]
    [InlineData(true, "otp", "-v")]
    [InlineData(false, "otp", "--view")]
    [InlineData(false, "otp", "-v", "--force-print")]
    [InlineData(true, "-s", "otp", "-v", "--force-print")]
    public async Task View_OfTotp_NeverShowsTheSeed(bool terminal, params string[] args)
    {
        var output = await Command(terminal, args);

        Assert.DoesNotContain(Seed, output);
        Assert.Contains("never displays a TOTP seed", output);
        Assert.Contains("current code, run: o otp -r", output);
        Assert.DoesNotContain("add --force-print", output);
        Assert.True(CliOutput.Failed);
    }

    [Theory]
    [InlineData("otpText", true)]
    [InlineData("otpText", false)]
    [InlineData("otpRest", true)]
    [InlineData("otpHeader", true)]
    [InlineData("otpBody", true)]
    [InlineData("otpChain", true)]
    public async Task ReferenceToATotpKey_IsRefused_AndNothingIsSentOrCopied(string name, bool returnValue)
    {
        var key = name switch
        {
            "otpText" => new OKey { Key = name, KeyType = OKeyType.Template, Value = "seed={{key:OTP}}" },
            "otpRest" => new OKey { Key = name, KeyType = OKeyType.Rest, Value = """{"url":"https://h/u?s={{key:otp}}"}""" },
            "otpHeader" => new OKey { Key = name, KeyType = OKeyType.Rest, Value = """{"url":"https://h/u","headers":{"X":"{{key:otp}}"}}""" },
            "otpBody" => new OKey { Key = name, KeyType = OKeyType.Rest, Value = """{"url":"https://h/u","method":"POST","body":"{{key:a{{key:otp}}"}""" },
            _ => new OKey { Key = name, KeyType = OKeyType.Rest, Value = """{"steps":[{"url":"https://h/a"},{"url":"https://h/b","headers":{"X":"{{key:otp}}"}}]}""" },
        };
        await AssertTotpReferenceRefused(key, returnValue, Array.Empty<string>());
    }

    [Fact]
    public async Task TotpReferenceTypedAsATemplateArgument_IsRefused()
    {
        var key = Vault.Single(k => k.Key == "greet");

        await AssertTotpReferenceRefused(key, true, new[] { "{{key:otp}}" });
    }

    private static async Task AssertTotpReferenceRefused(OKey key, bool returnValue, string[] args)
    {
        var sender = new Mock<IHttpRequestSender>();
        var copied = new List<string>();
        var guard = new TerminalGuard(() => false) { ForcePrint = true };

        var output = await Capture(_ => new ActionService(storageService: Storage().Object, httpRequestSender: sender.Object, guard: guard, setClipboard: copied.Add)
            .ExecuteAsync(key, args, returnValue));

        Assert.DoesNotContain(Seed, output);
        Assert.Contains("never displays a TOTP seed", output);
        Assert.Contains($"Keys used: {key.Key} -> otp", output);
        Assert.Empty(copied);
        Assert.Empty(sender.Invocations);
        Assert.True(CliOutput.Failed);
    }

    [Fact]
    public async Task CorruptTotpSeed_IsNotQuotedInTheError()
    {
        var key = new OKey { Key = "bad", KeyType = OKeyType.Totp, Value = "ABC!DEF" };

        var output = await Capture(_ => new ActionService().ExecuteAsync(key, Array.Empty<string>(), true));

        Assert.Contains("is not valid base32", output);
        Assert.DoesNotContain("!", output);
        Assert.True(CliOutput.Failed);
    }
}
