using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Net.Sockets;
using System.Threading.Tasks;
using Moq;
using Opener.Models;
using Opener.Services;
using Spectre.Console;
using Spectre.Console.Testing;
using Xunit;

namespace Opener.Tests;

/// <summary>What a Rest run prints must not contain values taken from the vault or from a response.</summary>
[Collection("ConsoleTests")]
public class RestSecretOutputTests
{
    private const string Hook = "https://hooks.example.com/services/SECRETPATH";

    private sealed record Run(List<string> Urls, string Output);

    private static async Task<Run> Execute(string value, string[]? args = null, bool returnValue = false, Exception? failure = null, string response = "{}")
    {
        var urls = new List<string>();
        var sender = new Mock<IHttpRequestSender>();
        sender.Setup(s => s.SendAsync(It.IsAny<HttpRequestMessage>()))
            .Returns<HttpRequestMessage>(r =>
            {
                urls.Add(r.RequestUri!.ToString());
                return failure != null
                    ? Task.FromException<HttpCallResult>(failure)
                    : Task.FromResult(new HttpCallResult(200, true, urls.Count == 1 ? response : "{}"));
            });

        var storage = new Mock<IStorageService>();
        storage.Setup(s => s.GetKeys()).Returns(new List<OKey>
        {
            new() { Key = "hook", KeyType = OKeyType.Data, Value = Hook },
            new() { Key = "token", KeyType = OKeyType.Data, Value = "SECRETTOKEN" },
        });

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
            var service = new ActionService(storageService: storage.Object, httpRequestSender: sender.Object);
            await service.ExecuteAsync(new OKey { Key = "api", KeyType = OKeyType.Rest, Value = value }, args ?? Array.Empty<string>(), returnValue);
        }
        finally
        {
            AnsiConsole.Console = originalConsole;
            Console.SetOut(originalOut);
            Console.SetError(originalError);
        }

        return new Run(urls, console.Output + plain);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task WholeUrlReference_IsPrintedAsWritten(bool returnValue)
    {
        var run = await Execute("""{"url":"{{key:hook}}","method":"POST"}""", returnValue: returnValue);

        Assert.Equal(Hook, Assert.Single(run.Urls));
        Assert.Contains("POST {{key:hook}}", run.Output);
        Assert.DoesNotContain("SECRETPATH", run.Output);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TypedArgsAreShown_ReferencesAreNot(bool returnValue)
    {
        var run = await Execute("""{"url":"https://h/{{key:token}}/users/{0}/<id>"}""", new[] { "42", "a b" }, returnValue);

        Assert.Equal("https://h/SECRETTOKEN/users/42/a%20b", new Uri(Assert.Single(run.Urls)).AbsoluteUri);
        Assert.Contains("GET https://h/{{key:token}}/users/42/a%20b", run.Output);
        Assert.DoesNotContain("SECRETTOKEN", run.Output);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ExtractedValueInLaterUrl_IsPrintedAsWritten(bool returnValue)
    {
        var run = await Execute(
            """{"steps":[{"url":"https://h/login","extract":{"session":"t"}},{"url":"https://h/s/{{session}}"}]}""",
            returnValue: returnValue,
            response: """{"t":"SECRETSESSION"}""");

        Assert.Equal("https://h/s/SECRETSESSION", run.Urls[1]);
        Assert.Contains("GET https://h/s/{{session}}", run.Output);
        Assert.DoesNotContain("SECRETSESSION", run.Output);
    }

    public static IEnumerable<object[]> Failures() => new[]
    {
        // The messages HttpClient builds end in the host and port, or quote the scheme.
        new object[] { new HttpRequestException("No such host is known. (SECRETHOST:443)", new SocketException((int)SocketError.HostNotFound)) },
        new object[] { new NotSupportedException("The 'SECRETHOST' scheme is not supported.") },
        new object[] { new InvalidOperationException("Cannot send to https://SECRETHOST/SECRETPATH") },
    };

    [Theory]
    [MemberData(nameof(Failures))]
    public async Task FailedRequest_DoesNotPrintTheUrl(Exception failure)
    {
        foreach (var returnValue in new[] { false, true })
        {
            var run = await Execute("""{"url":"{{key:hook}}"}""", returnValue: returnValue, failure: failure);

            Assert.Contains("Rest Error:", run.Output);
            Assert.DoesNotContain("SECRET", run.Output);
        }
    }

    [Fact]
    public async Task UnusableStoredUrl_DoesNotPrintIt()
    {
        var run = await Execute("""{"url":"http://{{key:token}}:port/"}""");

        Assert.Empty(run.Urls);
        Assert.Contains("Rest Error:", run.Output);
        Assert.DoesNotContain("SECRETTOKEN", run.Output);
    }

    [Fact]
    public async Task FailedRequest_WithoutReferences_KeepsTheExceptionText()
    {
        var run = await Execute("""{"url":"https://h/u"}""", failure: new HttpRequestException("No such host is known. (h:443)"));

        Assert.Contains("No such host is known. (h:443)", run.Output);
    }
}
