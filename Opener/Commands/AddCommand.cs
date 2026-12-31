using System;
using System.CommandLine;
using System.Linq;
using System.Text.Json;
using Opener.Models;
using Opener.Services;
using Spectre.Console;

namespace Opener.Commands;

public class AddCommand : Command
{
    public AddCommand(IStorageService storageService, IAnsiConsole? console = null, IConfigService? configService = null, IGitSyncService? gitSyncService = null, Func<string?>? readClipboard = null)
        : base("add", "Add a new key.\n\n" +
                     "Examples:\n" +
                     "  o add token \"secret-value\" -t Data   # secret: not printed into a terminal\n" +
                     "  o add standup \"Daily at 10, room 4\" -t Text   # plain text: prints anywhere\n" +
                     "  o add notes --from-file notes.txt   # file contents, any type; '-' reads piped input\n" +
                     "  o add cert --from-clipboard         # the text on the clipboard\n" +
                     "  o add jira \"https://jira.company.com/browse/{0}\" -t WebPath\n" +
                     "  o add api \"https://nvidia<env>.domain.com/<region>/<user>\" -t WebPath\n" +
                     "  o add github JBSWY3DPEHPK3PXP -t Totp   # base32 secret, or paste a full otpauth:// URI\n" +
                     "  o add ff 'C:\\Program Files\\Mozilla Firefox\\firefox.exe --remote-debugging-port <port>' -t LocalPath --default-params '{ \"port\": \"9339\" }'   # o ff port=9400 -private\n" +
                     "  o add greet \"Hi <name>, ticket {0} is ready\" -t Template   # o greet ABC-1 name=Sam\n" +
                     "  o add api '{ \"steps\": [ { \"url\": \"...\", \"extract\": { \"token\": \"access_token\" } }, { \"url\": \"...\", \"headers\": { \"Authorization\": \"Bearer {{token}}\" } } ] }' -t Rest\n" +
                     "  o config set-url-aliases env d=-dev u=-uat p=\n" +
                     "  o config set-default-params user kchirravuri")
    {
        var _console = console ?? AnsiConsole.Console;

        var keyArg = new Argument<string>("key", "Unique key name, for example jira or api.");
        var source = new ValueSource("Value to store. Meaning depends on --type: URL template, local path with optional arguments, data, JSON, REST JSON, a TOTP base32 secret / otpauth:// URI, or text with {0}/<name> placeholders.", _console, readClipboard);
        var typeOpt = new Option<OKeyType>(new[] { "-t", "--type" }, () => OKeyType.Data, "Key type: WebPath, LocalPath, Data (secrets), Text (plain text you want to read), JsonData, Rest, EmailTemplate, CalendarEvent, Totp, or Template.");
        var urlAliasesOpt = new Option<string?>(new[] { "--url-aliases" }, "Per-key alias map JSON. " + CommandHelpers.UrlAliasJsonHelp);
        var defaultParamsOpt = new Option<string?>(new[] { "--default-params" }, "Per-key default params JSON. " + CommandHelpers.DefaultParamsJsonHelp);
        var elevatedOpt = new Option<bool>(new[] { "-e", "--elevated" }, "Execute the key in elevated mode (admin/sudo)");

        AddArgument(keyArg);
        source.AddTo(this);
        AddOption(typeOpt);
        AddOption(urlAliasesOpt);
        AddOption(defaultParamsOpt);
        AddOption(elevatedOpt);

        this.SetHandler(context =>
        {
            var parsed = context.ParseResult;
            var k = parsed.GetValueForArgument(keyArg);
            var t = parsed.GetValueForOption(typeOpt);
            var urlAliasesJson = parsed.GetValueForOption(urlAliasesOpt);
            var defaultParamsJson = parsed.GetValueForOption(defaultParamsOpt);
            var elevated = parsed.GetValueForOption(elevatedOpt);
            var path = parsed.GetValueForOption(source.FromFile);
            var clipboard = parsed.GetValueForOption(source.FromClipboard);

            if (CommandHelpers.IsReservedName(parsed, k))
            {
                CliOutput.Fail(_console, $"[red]'{Markup.Escape(k)}' is reserved: it is the name of an o command. Choose another name.[/]");
                return;
            }

            var keys = storageService.GetKeys();
            if (keys.Any(x => x?.Key != null && x.Key.Equals(k, StringComparison.OrdinalIgnoreCase)))
            {
                CliOutput.Fail(_console, $"[red]Key '{Markup.Escape(k ?? string.Empty)}' already exists. Use update command.[/]");
                return;
            }

            if (!source.TryRead(parsed.GetValueForArgument(source.Value), path, clipboard, t, out var resolvedValue))
            {
                return;
            }

            if (t == OKeyType.Totp)
            {
                resolvedValue = TotpService.ExtractSecret(resolvedValue);
                try
                {
                    TotpService.GenerateCode(resolvedValue);
                }
                catch (Exception ex)
                {
                    CliOutput.Fail(_console, $"[red]Invalid TOTP secret:[/] {Markup.Escape(ex.Message)}");
                    return;
                }
            }

            var newKey = new OKey { Key = k ?? string.Empty, Value = resolvedValue, KeyType = t, Elevated = elevated };

            var resolvedUrlAliasesJson = CommandHelpers.ResolveJsonInput(urlAliasesJson);
            if (!string.IsNullOrWhiteSpace(resolvedUrlAliasesJson))
            {
                try 
                { 
                    newKey.UrlAliases = JsonSerializer.Deserialize(resolvedUrlAliasesJson, OpenerJsonContext.Default.DictionaryStringDictionaryStringString) ?? newKey.UrlAliases; 
                }
                catch 
                { 
                    CliOutput.Warn(_console, "[yellow]Warning:[/] Invalid JSON for --url-aliases, ignoring."); 
                }
            }

            var resolvedDefaultParamsJson = CommandHelpers.ResolveJsonInput(defaultParamsJson);
            if (!string.IsNullOrWhiteSpace(resolvedDefaultParamsJson))
            {
                try 
                { 
                    newKey.DefaultParams = JsonSerializer.Deserialize(resolvedDefaultParamsJson, OpenerJsonContext.Default.DictionaryStringString) ?? newKey.DefaultParams; 
                }
                catch 
                { 
                    CliOutput.Warn(_console, "[yellow]Warning:[/] Invalid JSON for --default-params, ignoring."); 
                }
            }

            keys.Add(newKey);
            storageService.SaveKeys(keys);
            _console.MarkupLine($"[green]Key '{k}' added successfully![/]{ValueSource.CopiedNote(path, clipboard)}");
            AutoSyncCoordinator.TriggerIfEnabled(configService, gitSyncService);
        });
    }
}
