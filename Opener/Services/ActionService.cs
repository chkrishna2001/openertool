using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Opener.Commands;
using Opener.Models;
using Spectre.Console;
using Spectre.Console.Json;
using TextCopy;

namespace Opener.Services;

public class RestData
{
    public string Url { get; set; } = string.Empty;
    public string Method { get; set; } = "GET";
    public string Body { get; set; } = string.Empty;
    public Dictionary<string, string>? Headers { get; set; }

    /// <summary>
    /// Opt-in: also fill {0} / &lt;name&gt; CLI args into Headers values and Body (the Url
    /// always takes them). Off by default because XML bodies are full of &lt;tag&gt;.
    /// </summary>
    public bool Params { get; set; }

    /// <summary>
    /// Values to capture from this step's JSON response, as varName -&gt; simple path
    /// (dot-separated, with optional [index] array access, e.g. "data.token" or
    /// "items[0].id"). Captured values are available to later steps in a chain as
    /// {{varName}} in their Url, Headers values, or Body.
    ///
    /// Separately, {{key:name}} in Url, Headers values, or Body resolves to the raw
    /// stored Value of another Opener key (e.g. a Data key holding an API token) - lets
    /// a Rest key reference a secret stored elsewhere in the vault instead of inlining it.
    /// </summary>
    public Dictionary<string, string>? Extract { get; set; }
}

/// <summary>
/// A Rest key's Value can be this shape instead of a single RestData - a login-then-call
/// flow where each step can extract values from its response for later steps to use.
/// </summary>
public class RestChainData
{
    public List<RestData>? Steps { get; set; }

    /// <summary>Turns <see cref="RestData.Params"/> on for every step.</summary>
    public bool Params { get; set; }
}

[JsonSerializable(typeof(RestData))]
[JsonSerializable(typeof(RestChainData))]
[JsonSerializable(typeof(Dictionary<string, string>))]
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, PropertyNameCaseInsensitive = true)]
public partial class RestDataContext : JsonSerializerContext { }

public interface IActionService
{
    Task ExecuteAsync(OKey key, string[] args, bool returnValue = false, bool forceCopy = false, bool elevated = false);
}

public class ActionService : IActionService
{
    private readonly IConfigService? _configService;
    private readonly IStorageService? _storageService;
    private readonly IEmailService? _emailService;
    private readonly ICalendarService? _calendarService;
    private readonly IHttpRequestSender _httpRequestSender;
    private readonly TerminalGuard _guard;
    private readonly Action<string> _setClipboard;

    public ActionService(
        IConfigService? configService = null,
        IStorageService? storageService = null,
        IEmailService? emailService = null,
        ICalendarService? calendarService = null,
        IHttpRequestSender? httpRequestSender = null,
        TerminalGuard? guard = null,
        Action<string>? setClipboard = null)
    {
        _guard = guard ?? new TerminalGuard();
        _setClipboard = setClipboard ?? ClipboardService.SetText;
        _configService = configService;
        _storageService = storageService;
        _emailService = emailService;
        _calendarService = calendarService;
        _httpRequestSender = httpRequestSender ?? new SystemHttpRequestSender();
    }

    /// <summary>Names (never values) of the vault keys read by the current run, the called key first.</summary>
    private static readonly AsyncLocal<List<string>?> KeysUsed = new();

    public async Task ExecuteAsync(OKey key, string[] args, bool returnValue = false, bool forceCopy = false, bool elevated = false)
    {
        var used = KeysUsed.Value = new List<string> { key.Key };
        var failed = CliOutput.TrackFailures();
        try
        {
            await RunAsync(key, args, returnValue, forceCopy, elevated);
        }
        catch
        {
            failed.Value = true;
            throw;
        }
        finally
        {
            if (failed.Value)
            {
                // After the error, so a person or agent knows which stored key to look at.
                var trail = used.Count == 1 ? used[0] : $"{used[0]} -> {string.Join(", ", used.Skip(1))}";
                CliOutput.Warn(AnsiConsole.Console, $"Keys used: {Markup.Escape(trail)}");
            }
        }
    }

    private async Task RunAsync(OKey key, string[] args, bool returnValue, bool forceCopy, bool elevated)
    {
        switch (key.KeyType)
        {
            case OKeyType.WebPath:
                HandleWebPath(key, args, returnValue, forceCopy);
                break;
            case OKeyType.LocalPath:
                HandleLocalPath(key, args, returnValue, forceCopy, elevated);
                break;
            case OKeyType.JsonData:
                HandleJsonData(key, returnValue, forceCopy);
                break;
            case OKeyType.Data:
            case OKeyType.Text:
                HandleData(key, returnValue, forceCopy);
                break;
            case OKeyType.Rest:
                await HandleRest(key, args);
                break;
            case OKeyType.EmailTemplate:
                await HandleEmailTemplate(key, args, returnValue, forceCopy);
                break;
            case OKeyType.CalendarEvent:
                await HandleCalendarEvent(key, args, returnValue, forceCopy);
                break;
            case OKeyType.Totp:
                HandleTotp(key, returnValue, forceCopy);
                break;
            case OKeyType.Template:
                HandleTemplate(key, args, returnValue);
                break;
            default:
                CliOutput.Fail(AnsiConsole.Console, "[red]Unknown key type.[/]");
                break;
        }
    }

    private void HandleWebPath(OKey key, string[] args, bool returnValue = false, bool forceCopy = false)
    {
        var conf = _configService?.GetConfig();
        var resolved = UrlTemplateResolver.Resolve(
            key.Value,
            args,
            conf?.GlobalUrlAliases,
            conf?.GlobalDefaultParams,
            key.UrlAliases,
            key.DefaultParams);

        WriteWarnings(resolved.Warnings);

        if (returnValue)
        {
            Console.WriteLine(resolved.Value);
            return;
        }

        if (forceCopy)
        {
            TryCopyToClipboard(resolved.Value, "Value");
            return;
        }

        OpenUrl(resolved.Value);
    }

    private void HandleTemplate(OKey key, string[] args, bool returnValue = false)
    {
        UrlTemplateResolutionResult resolved;
        try
        {
            resolved = ResolveTemplate(key, args, _configService?.GetConfig(), _storageService?.GetKeys());
        }
        catch (TotpReferenceException ex)
        {
            CliOutput.Fail(AnsiConsole.Console, $"[red]Template Error:[/] {Markup.Escape(ex.Message)}");
            return;
        }

        WriteWarnings(resolved.Warnings);

        if (returnValue)
        {
            if (resolved.HoldsSecret && _guard.Blocks)
            {
                TerminalGuard.Refuse(AnsiConsole.Console, $"the text of '{key.Key}', which includes a stored secret,", TerminalGuard.ValueHints(key.Key));
                return;
            }

            Console.WriteLine(resolved.Value);
            return;
        }

        TryCopyToClipboard(resolved.Value, "Template");
    }

    /// <summary>
    /// Template keys: {0} positional and &lt;name&gt; named placeholders (with URL aliases and
    /// default params, same as WebPath), then {{key:name}} references to other stored keys.
    /// Placeholders resolve first so a referenced secret's own text is never treated as a
    /// placeholder. {{0}} is not a placeholder - it stays literal.
    /// </summary>
    internal static UrlTemplateResolutionResult ResolveTemplate(OKey key, string[]? args, OpenerConfig? conf, List<OKey>? vaultKeys)
    {
        var resolved = UrlTemplateResolver.ResolveText(
            key.Value,
            args,
            conf?.GlobalUrlAliases,
            conf?.GlobalDefaultParams,
            key.UrlAliases,
            key.DefaultParams);

        resolved.HoldsSecret = KeyReferencePattern.Matches(resolved.Value).Any(match =>
            vaultKeys?.FirstOrDefault(k => k?.Key != null && k.Key.Equals(match.Groups[1].Value, StringComparison.OrdinalIgnoreCase))
                is { } referenced && TerminalGuard.IsSecret(referenced.KeyType));
        resolved.Value = ResolveKeyReferences(resolved.Value, vaultKeys, resolved.Warnings);
        return resolved;
    }

    /// <summary>
    /// Warnings go to stderr so `$(o key -r)` captures only the value.
    /// </summary>
    private static readonly IAnsiConsole StdErr = AnsiConsole.Create(new AnsiConsoleSettings
    {
        Out = new AnsiConsoleOutput(Console.Error)
    });

    private static void WriteWarnings(IEnumerable<string> warnings)
    {
        foreach (var warning in warnings)
        {
            WriteWarning(warning);
        }
    }

    private static void WriteWarning(string warning)
    {
        StdErr.MarkupLine($"[yellow]Warning:[/] {Markup.Escape(warning)}");
    }

    private void HandleLocalPath(OKey key, string[] args, bool returnValue = false, bool forceCopy = false, bool elevated = false)
    {
        var command = ResolveLocalCommand(key, args, _configService?.GetConfig());
        WriteWarnings(command.Warnings);

        if (returnValue || forceCopy)
        {
            // Without placeholders the stored text is returned untouched.
            var text = command.HasPlaceholders ? CommandLineParser.Join(command.Parts) : key.Value;
            if (returnValue)
            {
                Console.WriteLine(text);
            }
            else
            {
                TryCopyToClipboard(text, "Value");
            }

            return;
        }

        var path = command.Parts[0];
        var runArgs = command.Parts.Skip(1).Concat(command.PassThrough).ToArray();
        bool isElevated = key.Elevated || elevated;
        ProcessStartInfo psi;

        if (isElevated && !RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            // Linux and macOS: use sudo
            psi = new ProcessStartInfo
            {
                FileName = "sudo",
                UseShellExecute = false
            };
            psi.ArgumentList.Add(path);
            foreach (var arg in runArgs) psi.ArgumentList.Add(arg);
        }
        else if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            psi = BuildWindowsLocalPathProcessStartInfo(path, runArgs, isElevated);
        }
        else
        {
            psi = new ProcessStartInfo
            {
                FileName = path,
                UseShellExecute = true
            };
            foreach (var arg in runArgs) psi.ArgumentList.Add(arg);
        }

        try
        {
            Process.Start(psi);
        }
        catch (Exception ex)
        {
            if (isElevated)
            {
                // Do not silently fall back to a non-elevated launch here - that would
                // defeat the purpose of -e/--elevated (e.g. masking a canceled UAC
                // prompt or a missing sudo binary as if it just worked).
                CliOutput.Fail(AnsiConsole.Console, $"[red]Failed to launch elevated:[/] {Markup.Escape(ex.Message)}");
                return;
            }

            // Fallback for non-executable files or different platforms. Opening cannot
            // carry arguments, so report the failure instead of dropping them.
            if (runArgs.Length > 0)
            {
                CliOutput.Fail(AnsiConsole.Console, $"[red]Failed to run:[/] {Markup.Escape(path)} - {Markup.Escape(ex.Message)}");
                return;
            }

            OpenUrl(path);
        }
    }

    internal sealed record LocalCommand(List<string> Parts, string[] PassThrough, bool HasPlaceholders, List<string> Warnings);

    /// <summary>
    /// LocalPath keys: the value is a path, optionally followed by stored arguments. {0} and
    /// &lt;name&gt; placeholders in it are filled from the CLI args (with aliases/defaults); args
    /// that fill no placeholder are passed through after the stored ones.
    /// </summary>
    internal static LocalCommand ResolveLocalCommand(OKey key, string[]? args, OpenerConfig? conf)
        => UrlTemplateResolver.ResolveCommand(
            CommandLineParser.Split(key.Value),
            args,
            conf?.GlobalUrlAliases,
            conf?.GlobalDefaultParams,
            key.UrlAliases,
            key.DefaultParams);

    /// <summary>
    /// ShellExecuteEx's "runas" verb only applies to executables (.exe/.com/.bat/.cmd) - see
    /// https://learn.microsoft.com/windows/win32/api/shellapi/nf-shellapi-shellexecutew. For
    /// .ps1, Windows' registered default action is opening it in a text editor (not running
    /// it) as an anti-phishing measure, and that association has no "runas" verb at all, so
    /// ShellExecute-ing the path directly just performs the default (editor) action and
    /// silently drops the elevation request - no exception, no prompt. Anything else keeps
    /// using the plain file-association path since Windows does support "runas" for it.
    /// </summary>
    internal static ProcessStartInfo BuildWindowsLocalPathProcessStartInfo(string path, string[] args, bool elevated)
    {
        ProcessStartInfo psi;
        if (path.EndsWith(".ps1", StringComparison.OrdinalIgnoreCase))
        {
            psi = new ProcessStartInfo
            {
                FileName = ResolvePowerShellExecutable(),
                UseShellExecute = true
            };
            psi.ArgumentList.Add("-NoProfile");
            psi.ArgumentList.Add("-ExecutionPolicy");
            psi.ArgumentList.Add("Bypass");
            psi.ArgumentList.Add("-File");
            psi.ArgumentList.Add(path);
        }
        else
        {
            psi = new ProcessStartInfo
            {
                FileName = path,
                UseShellExecute = true
            };
        }

        if (elevated)
        {
            psi.Verb = "runas";
        }

        if (args != null)
        {
            foreach (var arg in args) psi.ArgumentList.Add(arg);
        }

        return psi;
    }

    /// <summary>
    /// Prefers PowerShell 7+ (pwsh.exe) if it's on PATH, since that's what most users have
    /// switched to; falls back to the Windows-builtin powershell.exe otherwise. Resolved via
    /// PATH lookup rather than a fixed install path, matching however the user actually has
    /// it installed.
    /// </summary>
    internal static string ResolvePowerShellExecutable()
    {
        var pathEnv = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
        foreach (var dir in pathEnv.Split(Path.PathSeparator))
        {
            try
            {
                if (!string.IsNullOrWhiteSpace(dir) && File.Exists(Path.Combine(dir, "pwsh.exe")))
                {
                    return "pwsh.exe";
                }
            }
            catch
            {
                // Malformed PATH entry - skip it and keep looking.
            }
        }

        return "powershell.exe";
    }

    private void HandleJsonData(OKey key, bool returnValue = false, bool forceCopy = false)
    {
        if (returnValue)
        {
            PrintStoredValue(key);
            return;
        }

        try
        {
            using var doc = JsonDocument.Parse(key.Value);
            _setClipboard(key.Value);
            AnsiConsole.MarkupLine("[green]JSON Data copied to clipboard![/]");
            if (_guard.Blocks)
            {
                // The copy is what was asked for, so this is a note and not a failure.
                CliOutput.Warn(AnsiConsole.Console, Markup.Escape($"The JSON is not shown in a terminal. To see it, add {TerminalGuard.ForceFlag}."));
                return;
            }

            AnsiConsole.Write(new JsonText(key.Value));
        }
        catch
        {
             _setClipboard(key.Value);
             AnsiConsole.MarkupLine("[yellow]Value was not valid JSON, copied as plain text.[/]");
        }
    }
    private void HandleData(OKey key, bool returnValue = false, bool forceCopy = false)
    {
        if (returnValue)
        {
            PrintStoredValue(key);
            return;
        }

        TryCopyToClipboard(key.Value, key.KeyType.ToString());
    }

    private void PrintStoredValue(OKey key)
    {
        if (TerminalGuard.IsSecret(key.KeyType) && _guard.Blocks)
        {
            TerminalGuard.Refuse(AnsiConsole.Console, $"the value of '{key.Key}'", TerminalGuard.ValueHints(key.Key));
            return;
        }

        Console.WriteLine(key.Value);
    }

    private void HandleTotp(OKey key, bool returnValue = false, bool forceCopy = false)
    {
        string code;
        try
        {
            code = TotpService.GenerateCode(key.Value);
        }
        catch (Exception)
        {
            // The exception text can quote a character of the seed, so it is not shown.
            CliOutput.Fail(AnsiConsole.Console, $"[red]TOTP Error:[/] {Markup.Escape($"The stored seed of '{key.Key}' is not valid base32. Save it again with o update.")}");
            return;
        }

        if (returnValue)
        {
            Console.WriteLine(code);
            return;
        }

        var validFor = (int)TotpService.TimeRemaining().TotalSeconds;
        TryCopyToClipboard(code, "TOTP code");
        AnsiConsole.MarkupLine($"[dim]Valid for ~{validFor}s[/]");
    }

    private static void TryCopyToClipboard(string text, string label)
    {
        try
        {
            ClipboardService.SetText(text);
            WriteCopyConfirmation(label);
        }
        catch (Exception ex)
        {
            CliOutput.Fail(AnsiConsole.Console, $"[red]Unable to copy {label.ToLowerInvariant()} to clipboard:[/] {Markup.Escape(ex.Message)}");
        }
    }

    private static void WriteCopyConfirmation(string label)
    {
        Console.WriteLine($"{label} copied to clipboard!");
    }

    private async Task HandleRest(OKey key, string[] args)
    {
        try
        {
            var json = CommandHelpers.NormalizeJson(key.Value);
            var steps = ParseRestSteps(json);
            if (steps == null || steps.Count == 0)
            {
                return;
            }

            var conf = _configService?.GetConfig();
            var vaultKeys = _storageService?.GetKeys();
            var vars = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            string lastContent = string.Empty;

            // One assignment for the whole request: url, headers and body of every step.
            var argWarnings = new List<string>();
            var argValues = UrlTemplateResolver.ResolveSharedValues(
                steps.SelectMany(PlaceholderFields),
                args,
                conf?.GlobalUrlAliases,
                conf?.GlobalDefaultParams,
                key.UrlAliases,
                key.DefaultParams,
                argWarnings);
            WriteWarnings(argWarnings);

            // Checked before the first step, so a chain is never left half run.
            RefuseTotpReferences(steps, vaultKeys);

            for (int i = 0; i < steps.Count; i++)
            {
                var step = steps[i];
                var stepLabel = steps.Count > 1 ? $"({i + 1}/{steps.Count}) " : string.Empty;

                var resolved = ResolveRestText(step.Url, args, conf, key, vars, vaultKeys, placeholders: true, argValues, isUrl: true);
                WriteWarnings(resolved.Warnings);

                var url = resolved.Value;
                // Printed instead of the url: the template as written with only the CLI args filled,
                // so {{key:name}} and {{var}} values never reach the terminal or a log.
                var shownUrl = UrlTemplateResolver.ResolveSinglePass(
                    step.Url, args, conf?.GlobalUrlAliases, conf?.GlobalDefaultParams, key.UrlAliases, key.DefaultParams,
                    placeholders: true, resolveDoubleBrace: null, shared: argValues, isUrl: true).Value;
                var method = string.IsNullOrWhiteSpace(step.Method) ? "GET" : step.Method;
                AnsiConsole.MarkupLine($"{stepLabel}[blue]{method}[/] {Markup.Escape(shownUrl)}");

                // .NET's error messages can quote the url (host and port, scheme) or the content type.
                var hideErrorText = url != shownUrl || (step.Headers?.Any(h =>
                    h.Key.Equals("Content-Type", StringComparison.OrdinalIgnoreCase) && h.Value.Contains("{{")) ?? false);

                HttpCallResult result;
                try
                {
                    var request = new HttpRequestMessage(new HttpMethod(method), url);

                    string? contentType = null;
                    if (step.Headers != null)
                    {
                        foreach (var (headerName, headerValue) in step.Headers)
                        {
                            var resolvedHeader = ResolveRestText(headerValue, args, conf, key, vars, vaultKeys, step.Params, argValues, isBody: step.Params);
                            WriteWarnings(resolvedHeader.Warnings);
                            var resolvedHeaderValue = resolvedHeader.Value;
                            if (headerName.Equals("Content-Type", StringComparison.OrdinalIgnoreCase))
                            {
                                contentType = resolvedHeaderValue;
                            }
                            else
                            {
                                request.Headers.TryAddWithoutValidation(headerName, resolvedHeaderValue);
                            }
                        }
                    }

                    if (!string.IsNullOrEmpty(step.Body))
                    {
                        var mediaType = contentType ?? "application/json";
                        var resolvedBody = ResolveRestText(step.Body, args, conf, key, vars, vaultKeys, step.Params, argValues, BodyEscaper(mediaType), isBody: step.Params);
                        WriteWarnings(resolvedBody.Warnings);
                        request.Content = new StringContent(resolvedBody.Value, Encoding.UTF8, mediaType);
                    }

                    result = await _httpRequestSender.SendAsync(request);
                }
                catch (Exception ex) when (hideErrorText)
                {
                    CliOutput.Fail(AnsiConsole.Console, $"[red]Rest Error:[/] {Markup.Escape(DescribeWithoutUrl(ex))}");
                    return;
                }

                lastContent = result.Body;

                AnsiConsole.MarkupLine($"{stepLabel}Status: {result.StatusCode}");

                bool isLastStep = i == steps.Count - 1;
                if (!result.IsSuccess && !isLastStep)
                {
                    CliOutput.Fail(AnsiConsole.Console, $"[red]Chain aborted:[/] step {i + 1} failed with status {result.StatusCode}.");
                    return;
                }

                if (!result.IsSuccess)
                {
                    // The body is still printed below, like curl --fail-with-body.
                    CliOutput.Fail(AnsiConsole.Console, $"[red]Request failed with status {result.StatusCode}.[/]");
                }

                if (step.Extract != null)
                {
                    foreach (var (varName, path) in step.Extract)
                    {
                        var value = JsonPathExtractor.Extract(result.Body, path);
                        if (value == null)
                        {
                            CliOutput.Warn(AnsiConsole.Console, $"[yellow]Warning:[/] Could not extract '{varName}' using path '{path}' from step {i + 1}'s response.");
                        }
                        else
                        {
                            vars[varName] = value;
                        }
                    }
                }
            }

            try { AnsiConsole.Write(new JsonText(lastContent)); }
            catch { AnsiConsole.WriteLine(lastContent); }
        }
        catch(Exception ex)
        {
            CliOutput.Fail(AnsiConsole.Console, $"[red]Rest Error:[/] {Markup.Escape(ex.Message)}");
        }
    }

    /// <summary>
    /// What went wrong, for a request whose url holds stored values: the socket or HTTP error
    /// without the text .NET builds around it, which can contain parts of the url.
    /// </summary>
    private static string DescribeWithoutUrl(Exception ex)
    {
        var reason = ex.GetBaseException() is SocketException socket
            ? socket.Message
            : ex is HttpRequestException http ? http.HttpRequestError.ToString() : ex.GetType().Name;

        return $"The request could not be sent: {reason} (details hidden because the request holds stored values).";
    }

    /// <summary>
    /// A Rest key's Value is either a single request (unchanged shape) or a { "steps": [...] }
    /// chain - detected by peeking for a top-level "steps" array so both shapes can share one
    /// execution path.
    /// </summary>
    internal static List<RestData>? ParseRestSteps(string json)
    {
        using var probe = JsonDocument.Parse(json);
        bool isChain = probe.RootElement.ValueKind == JsonValueKind.Object &&
            probe.RootElement.TryGetProperty("steps", out var stepsElement) &&
            stepsElement.ValueKind == JsonValueKind.Array;

        if (isChain)
        {
            var chain = JsonSerializer.Deserialize(json, RestDataContext.Default.RestChainData);
            if (chain?.Params == true)
            {
                chain.Steps?.ForEach(s => s.Params = true);
            }

            return chain?.Steps;
        }

        var single = JsonSerializer.Deserialize(json, RestDataContext.Default.RestData);
        return single == null ? null : new List<RestData> { single };
    }

    /// <summary>The texts of a step that take CLI args, in the order args are assigned.</summary>
    private static IEnumerable<string?> PlaceholderFields(RestData step)
    {
        yield return step.Url;
        if (!step.Params)
        {
            yield break;
        }

        foreach (var header in step.Headers?.Values ?? Enumerable.Empty<string>())
        {
            yield return header;
        }

        yield return step.Body;
    }

    /// <summary>
    /// Escaping for CLI values placed in a body, so a quote or "&amp;" in a value cannot change
    /// the body's structure. {{key:name}} and {{var}} values are not escaped.
    /// </summary>
    internal static Func<string, string> BodyEscaper(string contentType)
    {
        var media = contentType.Split(';')[0].Trim().ToLowerInvariant();
        if (media.EndsWith("/json") || media.EndsWith("+json"))
        {
            return v => JsonEncodedText.Encode(v, JavaScriptEncoder.UnsafeRelaxedJsonEscaping).ToString();
        }

        if (media.EndsWith("/xml") || media.EndsWith("+xml"))
        {
            return v => SecurityElement.Escape(v) ?? string.Empty;
        }

        if (media == "application/x-www-form-urlencoded")
        {
            return Uri.EscapeDataString;
        }

        return v => v;
    }

    /// <summary>
    /// Rest url/headers/body: one pass over the text as written in the key, so every inserted
    /// value is final. {{key:name}} inserts another stored key's raw Value, {{varName}} a value
    /// extracted from an earlier step's response, and {0} / &lt;name&gt; take CLI args with
    /// aliases/defaults (url always; headers/body only when the step sets "params"). Extracted values come from the server, so they must never be
    /// rescanned: a response containing "{{key:x}}" would otherwise pull vault secret x into the
    /// next request.
    /// </summary>
    internal static UrlTemplateResolutionResult ResolveRestText(
        string? text,
        string[]? args,
        OpenerConfig? conf,
        OKey key,
        Dictionary<string, string> vars,
        List<OKey>? vaultKeys,
        bool placeholders,
        UrlTemplateResolver.PlaceholderValues? argValues = null,
        Func<string, string>? escape = null,
        bool isBody = false,
        bool isUrl = false)
    {
        var warnings = new List<string>();
        var resolved = UrlTemplateResolver.ResolveSinglePass(
            text,
            args,
            conf?.GlobalUrlAliases,
            conf?.GlobalDefaultParams,
            key.UrlAliases,
            key.DefaultParams,
            placeholders,
            inner =>
            {
                if (inner.StartsWith("key:", StringComparison.Ordinal))
                {
                    return LookupKeyReference(inner.Substring("key:".Length), vaultKeys, warnings);
                }

                return vars.TryGetValue(inner, out var value) ? value : null;
            },
            argValues,
            escape,
            isBody,
            isUrl);

        resolved.Warnings.AddRange(warnings);
        return resolved;
    }

    private static string? LookupKeyReference(string name, List<OKey>? vaultKeys, List<string> warnings)
    {
        if (vaultKeys == null)
        {
            return null;
        }

        var referenced = vaultKeys.FirstOrDefault(k => k?.Key != null && k.Key.Equals(name, StringComparison.OrdinalIgnoreCase));
        if (referenced == null)
        {
            warnings.Add($"Could not resolve '{{{{key:{name}}}}}' - no key named '{name}' found.");
            return null;
        }

        RecordKeyUse(referenced);

        // The one place a reference turns into a stored value: a TOTP seed never does.
        if (referenced.KeyType == OKeyType.Totp)
        {
            throw new TotpReferenceException(referenced.Key);
        }

        return referenced.Value;
    }

    private static void RecordKeyUse(OKey referenced)
    {
        if (KeysUsed.Value is { } used && !used.Contains(referenced.Key))
        {
            used.Add(referenced.Key);
        }
    }

    private static void RefuseTotpReferences(List<RestData> steps, List<OKey>? vaultKeys)
    {
        var texts = steps.SelectMany(s => new[] { s.Url, s.Body }.Concat(s.Headers?.Values ?? Enumerable.Empty<string>()));
        foreach (var match in texts.SelectMany(t => RestKeyReferencePattern.Matches(t ?? string.Empty)))
        {
            var name = match.Groups[1].Value;
            var referenced = vaultKeys?.FirstOrDefault(k => k?.Key != null && k.Key.Equals(name, StringComparison.OrdinalIgnoreCase));
            if (referenced?.KeyType == OKeyType.Totp)
            {
                RecordKeyUse(referenced);
                throw new TotpReferenceException(referenced.Key);
            }
        }
    }

    // Matches what ResolveSinglePass treats as a reference: no braces inside.
    private static readonly Regex RestKeyReferencePattern = new(@"\{\{key:([^{}]+)\}\}", RegexOptions.Compiled);

    private sealed class TotpReferenceException(string name) : Exception(
        $"{{{{key:{name}}}}} points at a Totp key. o never displays a TOTP seed or puts it into a template or request.");

    private static readonly Regex KeyReferencePattern = new(@"\{\{key:([^}]+)\}\}", RegexOptions.Compiled);

    /// <summary>
    /// Template keys: resolves {{key:name}} references to another stored Opener key's raw Value
    /// (e.g. a Data key holding an API token) instead of inlining it. Unresolvable references
    /// warn and are left literal. Rest keys use <see cref="ResolveRestText"/> instead.
    /// </summary>
    private static string ResolveKeyReferences(string? input, List<OKey>? vaultKeys, List<string> warnings)
    {
        if (string.IsNullOrEmpty(input) || vaultKeys == null || !input.Contains("{{key:"))
        {
            return input ?? string.Empty;
        }

        return KeyReferencePattern.Replace(input, match =>
            LookupKeyReference(match.Groups[1].Value, vaultKeys, warnings) ?? match.Value);
    }

    private async Task HandleEmailTemplate(OKey key, string[] args, bool returnValue = false, bool forceCopy = false)
    {
        if (_emailService == null)
        {
            CliOutput.Fail(AnsiConsole.Console, "[red]EmailService is not initialized.[/]");
            return;
        }

        try
        {
            var json = CommandHelpers.NormalizeJson(key.Value);
            var template = JsonSerializer.Deserialize(json, OpenerJsonContext.Default.EmailTemplateData);
            if (template == null) return;

            var conf = _configService?.GetConfig();

            var resolvedTo = UrlTemplateResolver.Resolve(template.To, args, conf?.GlobalUrlAliases, conf?.GlobalDefaultParams, key.UrlAliases, key.DefaultParams).Value;
            var resolvedCc = UrlTemplateResolver.Resolve(template.Cc, args, conf?.GlobalUrlAliases, conf?.GlobalDefaultParams, key.UrlAliases, key.DefaultParams).Value;
            var resolvedBcc = UrlTemplateResolver.Resolve(template.Bcc, args, conf?.GlobalUrlAliases, conf?.GlobalDefaultParams, key.UrlAliases, key.DefaultParams).Value;
            var resolvedSubject = UrlTemplateResolver.Resolve(template.Subject, args, conf?.GlobalUrlAliases, conf?.GlobalDefaultParams, key.UrlAliases, key.DefaultParams).Value;
            var resolvedBody = UrlTemplateResolver.Resolve(template.Body, args, conf?.GlobalUrlAliases, conf?.GlobalDefaultParams, key.UrlAliases, key.DefaultParams).Value;
            var resolvedAttachmentPath = UrlTemplateResolver.Resolve(template.AttachmentPath, args, conf?.GlobalUrlAliases, conf?.GlobalDefaultParams, key.UrlAliases, key.DefaultParams).Value;

            if (returnValue)
            {
                Console.WriteLine(resolvedBody);
                return;
            }

            if (forceCopy)
            {
                TryCopyToClipboard(resolvedBody, "Email Body");
                return;
            }

            var resolvedTemplate = new EmailTemplateData
            {
                To = resolvedTo,
                Cc = resolvedCc,
                Bcc = resolvedBcc,
                Subject = resolvedSubject,
                Body = resolvedBody,
                AttachmentPath = resolvedAttachmentPath,
                Provider = template.Provider
            };

            await _emailService.SendEmailAsync(resolvedTemplate);
        }
        catch (Exception ex)
        {
            CliOutput.Fail(AnsiConsole.Console, $"[red]Email Template Error:[/] {Markup.Escape(ex.Message)}");
        }
    }

    private async Task HandleCalendarEvent(OKey key, string[] args, bool returnValue = false, bool forceCopy = false)
    {
        if (_calendarService == null)
        {
            CliOutput.Fail(AnsiConsole.Console, "[red]CalendarService is not initialized.[/]");
            return;
        }

        try
        {
            var json = CommandHelpers.NormalizeJson(key.Value);
            var eventData = JsonSerializer.Deserialize(json, OpenerJsonContext.Default.CalendarEventData);
            if (eventData == null) return;

            var conf = _configService?.GetConfig();

            var resolvedSubject = UrlTemplateResolver.Resolve(eventData.Subject, args, conf?.GlobalUrlAliases, conf?.GlobalDefaultParams, key.UrlAliases, key.DefaultParams).Value;
            var resolvedBody = UrlTemplateResolver.Resolve(eventData.Body, args, conf?.GlobalUrlAliases, conf?.GlobalDefaultParams, key.UrlAliases, key.DefaultParams).Value;
            var resolvedInvitees = UrlTemplateResolver.Resolve(eventData.Invitees, args, conf?.GlobalUrlAliases, conf?.GlobalDefaultParams, key.UrlAliases, key.DefaultParams).Value;
            var resolvedStartTime = UrlTemplateResolver.Resolve(eventData.StartTime, args, conf?.GlobalUrlAliases, conf?.GlobalDefaultParams, key.UrlAliases, key.DefaultParams).Value;

            if (returnValue)
            {
                Console.WriteLine($"{resolvedSubject} ({resolvedStartTime}) - {resolvedBody}");
                return;
            }

            if (forceCopy)
            {
                TryCopyToClipboard(resolvedBody, "Event Body");
                return;
            }

            var resolvedEvent = new CalendarEventData
            {
                Subject = resolvedSubject,
                Body = resolvedBody,
                Invitees = resolvedInvitees,
                DurationMinutes = eventData.DurationMinutes,
                Availability = eventData.Availability,
                Provider = eventData.Provider,
                StartTime = resolvedStartTime
            };

            await _calendarService.CreateEventAsync(resolvedEvent);
        }
        catch (Exception ex)
        {
            CliOutput.Fail(AnsiConsole.Console, $"[red]Calendar Event Error:[/] {Markup.Escape(ex.Message)}");
        }
    }

    private void OpenUrl(string url)
    {
        try
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            }
            else if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
            {
                Process.Start("xdg-open", url);
            }
            else if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
            {
                Process.Start("open", url);
            }
        }
        catch
        {
             CliOutput.Fail(AnsiConsole.Console, $"[red]Could not open:[/] {Markup.Escape(url ?? string.Empty)}");
        }
    }
}
