using System;
using System.CommandLine;
using System.Linq;
using System.Text.Json;
using Opener.Models;
using Opener.Services;
using Spectre.Console;

namespace Opener.Commands;

public class UpdateCommand : Command
{
    public UpdateCommand(IStorageService storageService, IAnsiConsole? console = null, IConfigService? configService = null, IGitSyncService? gitSyncService = null, Func<string?>? readClipboard = null)
        : base("update", "Update an existing key's value and optionally replace its per-key URL aliases/default params.\n\n" +
                        "Examples:\n" +
                        "  o update jira \"https://jira.company.com/browse/{0}\"\n" +
                        "  o update notes --from-file notes.txt\n" +
                        "  o update cert --from-clipboard\n" +
                        "  o update api \"https://nvidia<env>.domain.com/<region>/<user>\"\n" +
                        "  o config set-url-aliases env d=-dev u=-uat p=")
    {
        var _console = console ?? AnsiConsole.Console;

        var keyArg = new Argument<string>("key", "Existing key name to update.");
        var source = new ValueSource("Replacement value.", _console, readClipboard);
        var urlAliasesOpt = new Option<string?>(new[] { "--url-aliases" }, "Replace per-key alias map JSON. " + CommandHelpers.UrlAliasJsonHelp);
        var defaultParamsOpt = new Option<string?>(new[] { "--default-params" }, "Replace per-key default params JSON. " + CommandHelpers.DefaultParamsJsonHelp);
        var elevatedOpt = new Option<bool?>(new[] { "-e", "--elevated" }, "Update elevated execution mode (true/false)");

        AddArgument(keyArg);
        source.AddTo(this);
        AddOption(urlAliasesOpt);
        AddOption(defaultParamsOpt);
        AddOption(elevatedOpt);

        this.SetHandler(context =>
        {
            var parsed = context.ParseResult;
            var k = parsed.GetValueForArgument(keyArg);
            var urlAliasesJson = parsed.GetValueForOption(urlAliasesOpt);
            var defaultParamsJson = parsed.GetValueForOption(defaultParamsOpt);
            var elevated = parsed.GetValueForOption(elevatedOpt);
            var path = parsed.GetValueForOption(source.FromFile);
            var clipboard = parsed.GetValueForOption(source.FromClipboard);

            var keys = storageService.GetKeys();
            var existing = keys.FirstOrDefault(x => x?.Key != null && x.Key.Equals(k, StringComparison.OrdinalIgnoreCase));
            if (existing == null) 
            { 
                CliOutput.Fail(_console, $"[red]Key '{Markup.Escape(k ?? string.Empty)}' not found.[/]"); 
                return; 
            }
            if (!source.TryRead(parsed.GetValueForArgument(source.Value), path, clipboard, existing.KeyType, out var newValue))
            {
                return;
            }

            if (existing.KeyType == OKeyType.Totp)
            {
                newValue = TotpService.ExtractSecret(newValue);
                try
                {
                    TotpService.GenerateCode(newValue);
                }
                catch (Exception ex)
                {
                    CliOutput.Fail(_console, $"[red]Invalid TOTP secret:[/] {Markup.Escape(ex.Message)}");
                    return;
                }
            }

            existing.Value = newValue;

            var resolvedUrlAliasesJson = CommandHelpers.ResolveJsonInput(urlAliasesJson);
            if (!string.IsNullOrWhiteSpace(resolvedUrlAliasesJson))
            {
                try 
                { 
                    existing.UrlAliases = JsonSerializer.Deserialize(resolvedUrlAliasesJson, OpenerJsonContext.Default.DictionaryStringDictionaryStringString) ?? existing.UrlAliases; 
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
                    existing.DefaultParams = JsonSerializer.Deserialize(resolvedDefaultParamsJson, OpenerJsonContext.Default.DictionaryStringString) ?? existing.DefaultParams; 
                }
                catch 
                { 
                    CliOutput.Warn(_console, "[yellow]Warning:[/] Invalid JSON for --default-params, ignoring."); 
                }
            }

            if (elevated.HasValue)
            {
                existing.Elevated = elevated.Value;
            }

            storageService.SaveKeys(keys);
            _console.MarkupLine($"[green]Key '{k}' updated successfully![/]{ValueSource.CopiedNote(path, clipboard)}");
            AutoSyncCoordinator.TriggerIfEnabled(configService, gitSyncService);
        });
    }
}
