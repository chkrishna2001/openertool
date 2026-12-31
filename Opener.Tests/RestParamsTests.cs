using System;
using System.Collections.Generic;
using System.CommandLine.Builder;
using System.CommandLine.Parsing;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using Moq;
using Opener.Commands;
using Opener.Models;
using Opener.Services;
using Spectre.Console.Testing;
using Xunit;

namespace Opener.Tests;

[Collection("ConsoleTests")]
public class RestParamsTests
{
    private sealed record Sent(string Url, string? Header, string Body);

    private static async Task<List<Sent>> Run(string value, params string[] args)
    {
        var sent = new List<Sent>();
        var sender = new Mock<IHttpRequestSender>();
        sender.Setup(s => s.SendAsync(It.IsAny<HttpRequestMessage>()))
            .Returns<HttpRequestMessage>(async r =>
            {
                var header = r.Headers.TryGetValues("X-Test", out var v) ? v.First() : null;
                var body = r.Content == null ? string.Empty : await r.Content.ReadAsStringAsync();
                sent.Add(new Sent(r.RequestUri!.ToString(), header, body));
                return new HttpCallResult(200, true, "{}");
            });

        var service = new ActionService(httpRequestSender: sender.Object);
        await service.ExecuteAsync(new OKey { Key = "api", KeyType = OKeyType.Rest, Value = value }, args);
        return sent;
    }

    private const string Indexed =
        """{"url":"https://h/u/{0}","method":"POST","headers":{"X-Test":"{1}"},"body":"{\"n\":\"{2}\",\"c\":{3}}","params":true}""";

    private const string Named =
        """{"url":"https://h/u/<id>","method":"POST","headers":{"X-Test":"<token>"},"body":"{\"n\":\"<name>\"}","params":true}""";

    [Fact]
    public async Task Params_FillsIndexedPlaceholders_InUrlHeadersAndBody()
    {
        var sent = Assert.Single(await Run(Indexed, "42", "hdr", "bob", "7"));

        Assert.Equal(new Sent("https://h/u/42", "hdr", """{"n":"bob","c":7}"""), sent);
    }

    [Theory]
    [InlineData("42", "hdr", "bob")]
    [InlineData("name=bob", "id=42", "token=hdr")]
    public async Task Params_FillsNamedPlaceholders(string a, string b, string c)
    {
        var sent = Assert.Single(await Run(Named, a, b, c));

        Assert.Equal(new Sent("https://h/u/42", "hdr", """{"n":"bob"}"""), sent);
    }

    [Fact]
    public async Task WithoutParams_HeadersAndBodyStayAsWritten()
    {
        var sent = Assert.Single(await Run(Named.Replace(",\"params\":true", ""), "42", "hdr"));

        Assert.Equal(new Sent("https://h/u/42", "<token>", """{"n":"<name>"}"""), sent);
    }

    [Theory]
    [InlineData("application/json", "a\"b\\c<&+é", "a\\\"b\\\\c<&+é")]
    [InlineData("text/xml", "a<b&c", "a&lt;b&amp;c")]
    [InlineData("application/x-www-form-urlencoded", "a&b=c d", "a%26b%3Dc%20d")]
    [InlineData("text/plain", "a\"<&", "a\"<&")]
    public async Task Params_EscapesBodyValuesForContentType(string contentType, string arg, string expected)
    {
        var value = "{\"url\":\"https://h\",\"method\":\"POST\",\"headers\":{\"Content-Type\":\"" + contentType +
            "\"},\"body\":\"[{0}]\",\"params\":true}";

        var sent = Assert.Single(await Run(value, arg));

        Assert.Equal($"[{expected}]", sent.Body);
    }

    [Theory]
    [InlineData("""{"steps":[{"url":"https://h/a/<first>"},{"url":"https://h/b/<second>"}]}""")]
    [InlineData("""{"params":true,"steps":[{"url":"https://h/a/<first>"},{"url":"https://h/b","method":"POST","body":"<second>"}]}""")]
    public async Task Chain_DifferentNamesTakeDifferentArgs(string value)
    {
        var sent = await Run(value, "one", "two");

        Assert.Equal("https://h/a/one", sent[0].Url);
        Assert.Equal("two", sent[1].Body.Length > 0 ? sent[1].Body : sent[1].Url.Split('/').Last());
    }

    [Theory]
    [InlineData("abc==")]
    [InlineData("q=1")]
    public async Task ArgWithEquals_IsPositional_WhenNoPlaceholderHasThatName(string arg)
    {
        var sent = Assert.Single(await Run("""{"url":"https://h/{0}"}""", arg));

        Assert.Equal("https://h/" + arg, sent.Url);
    }

    [Theory]
    [InlineData("https://h/u/{0}?f=a", "1/../../x#", "https://h/u/1%2F..%2F..%2Fx%23?f=a")]
    [InlineData("https://h/u/<id>?f=a", "1?f=all&x=", "https://h/u/1%3Ff=all%26x=?f=a")]
    [InlineData("https://h/s?q={0}", "a&b", "https://h/s?q=a%26b")]
    [InlineData("https://<env>.h/u", "dev", "https://dev.h/u")]
    [InlineData("http://<server>/u", "localhost:8080", "http://localhost:8080/u")]
    [InlineData("{0}/u", "https://h/base", "https://h/base/u")]
    public async Task Url_EncodesTypedValues_OutsideTheHost(string url, string arg, string expected)
    {
        var sent = Assert.Single(await Run($$"""{"url":"{{url}}"}""", arg));

        Assert.Equal(expected, sent.Url);
    }

    [Theory]
    [InlineData("https://h/u/{0}/x", "..")]
    [InlineData("https://<env>.h/u", "evil.test/")]
    [InlineData("https://<env>.h/u", "a@evil.test")]
    public async Task Url_RefusesValuesThatWouldMoveTheRequest(string url, string arg)
    {
        Assert.Empty(await Run($$"""{"url":"{{url}}"}""", arg));
    }

    [Fact]
    public async Task Url_DefaultsAndAliasesFromTheKey_AreNotEncoded()
    {
        var sent = new List<string>();
        var sender = new Mock<IHttpRequestSender>();
        sender.Setup(s => s.SendAsync(It.IsAny<HttpRequestMessage>()))
            .Callback<HttpRequestMessage>(r => sent.Add(r.RequestUri!.ToString()))
            .ReturnsAsync(new HttpCallResult(200, true, "{}"));
        var key = new OKey
        {
            Key = "api",
            KeyType = OKeyType.Rest,
            Value = """{"url":"https://h/<p>/<q>"}""",
            UrlAliases = new() { ["p"] = new() { ["short"] = "a/b" } },
            DefaultParams = new() { ["q"] = "c/d" }
        };

        await new ActionService(httpRequestSender: sender.Object).ExecuteAsync(key, new[] { "short" });

        Assert.Equal("https://h/a/b/c/d", Assert.Single(sent));
    }

    [Theory]
    [InlineData("@someone")]
    [InlineData("@no/such/file")]
    public async Task ArgStartingWithAt_ReachesKeyAsTyped(string arg)
    {
        var storage = new Mock<IStorageService>();
        storage.Setup(s => s.GetKeys()).Returns(new List<OKey> { new() { Key = "k", Value = "v", KeyType = OKeyType.Data } });
        var action = new Mock<IActionService>();
        var root = new OpenerRootCommand(new Mock<IConfigService>().Object, storage.Object, action.Object,
            new Mock<ICredentialService>().Object, new Mock<IGraphAuthService>().Object,
            new Mock<IGitSyncService>().Object, new TestConsole());

        await new CommandLineBuilder(root).UseDefaults().UseLiteralAtArguments().Build().InvokeAsync(new[] { "k", arg });

        action.Verify(a => a.ExecuteAsync(It.IsAny<OKey>(), It.Is<string[]>(x => x.Single() == arg),
            false, false, false), Times.Once);
    }
}
