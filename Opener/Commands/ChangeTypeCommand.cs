using System;
using System.CommandLine;
using System.IO;
using System.Linq;
using System.Text.Json;
using Opener.Models;
using Opener.Services;
using Spectre.Console;

namespace Opener.Commands;

public class ChangeTypeCommand : Command
{
    public ChangeTypeCommand(IStorageService storageService, IAnsiConsole? console = null, IConfigService? configService = null, IGitSyncService? gitSyncService = null)
        : base("change-type", "Change a key's type, keeping its value, description, aliases, default params and elevated setting.\n\n" +
                              "Examples:\n" +
                              "  o change-type standup Text    # a note stored as a secret\n" +
                              "  o change-type github Totp     # the value must be a base32 secret or an otpauth:// URI; cannot be undone")
    {
        var _console = console ?? AnsiConsole.Console;

        var keyArg = new Argument<string>("key", "Existing key name.");
        var typeArg = new Argument<string>("type", "New type: " + string.Join(", ", Enum.GetNames<OKeyType>()) + ".");
        AddArgument(keyArg);
        AddArgument(typeArg);

        this.SetHandler((string keyName, string typeName) =>
        {
            // Names only: Enum.TryParse would also take any number.
            var name = Enum.GetNames<OKeyType>().FirstOrDefault(n => n.Equals(typeName, StringComparison.OrdinalIgnoreCase));
            if (name == null)
            {
                CliOutput.Fail(_console, $"[red]Unknown type '{Markup.Escape(typeName)}'. Use one of: {string.Join(", ", Enum.GetNames<OKeyType>())}.[/]");
                return;
            }

            var keys = storageService.GetKeys();
            var key = keys.FirstOrDefault(x => x?.Key != null && x.Key.Equals(keyName, StringComparison.OrdinalIgnoreCase));
            if (key == null)
            {
                CliOutput.Fail(_console, $"[red]Key '{Markup.Escape(keyName)}' not found.[/]");
                return;
            }

            var newType = Enum.Parse<OKeyType>(name);
            var oldType = key.KeyType;
            if (newType == oldType)
            {
                _console.MarkupLine($"Key '{Markup.Escape(key.Key)}' is already {name}.");
                return;
            }

            if (oldType == OKeyType.Totp)
            {
                CliOutput.Fail(_console, $"[red]Cannot change '{Markup.Escape(key.Key)}' to {name}: o never displays a TOTP seed, so a Totp key keeps its type. Nothing was changed.[/]");
                return;
            }

            if (!TryFit(key.Value, newType, out var value, out var problem))
            {
                CliOutput.Fail(_console, $"[red]Cannot change '{Markup.Escape(key.Key)}' to {name}: {Markup.Escape(problem)} Nothing was changed.[/]");
                return;
            }

            key.Value = value;
            key.KeyType = newType;
            storageService.SaveKeys(keys);
            _console.MarkupLine($"[green]Key '{Markup.Escape(key.Key)}' changed from {oldType} to {name}.[/]");
            if (TerminalGuard.IsSecret(oldType) && !TerminalGuard.IsSecret(newType))
            {
                _console.MarkupLine($"[yellow]Note:[/] '{Markup.Escape(key.Key)}' is no longer treated as a secret, so its value can show in a terminal and in o list.");
            }
            else if (newType == OKeyType.Totp)
            {
                _console.MarkupLine($"[yellow]Note:[/] o will not display this value again, and '{Markup.Escape(key.Key)}' cannot change type back.");
            }

            AutoSyncCoordinator.TriggerIfEnabled(configService, gitSyncService);
        }, keyArg, typeArg);
    }

    /// <summary>
    /// Whether the stored value can be of <paramref name="type"/>, giving the value to store.
    /// <paramref name="problem"/> never quotes the value, which may be a secret.
    /// </summary>
    private static bool TryFit(string stored, OKeyType type, out string value, out string problem)
    {
        value = stored;
        problem = string.Empty;

        // As in add: these types hold JSON, not the path of a file that has it.
        if (type is OKeyType.EmailTemplate or OKeyType.CalendarEvent && (stored == "-" || File.Exists(stored)))
        {
            problem = "its value is a file path or '-', not the JSON.";
            return false;
        }

        try
        {
            switch (type)
            {
                case OKeyType.Totp:
                    value = TotpService.ExtractSecret(stored);
                    TotpService.GenerateCode(value);
                    break;
                case OKeyType.JsonData:
                    using (JsonDocument.Parse(stored)) { }
                    break;
                case OKeyType.Rest:
                    var steps = ActionService.ParseRestSteps(CommandHelpers.NormalizeJson(stored));
                    if (steps == null || steps.Count == 0 || steps.Any(s => string.IsNullOrWhiteSpace(s?.Url)))
                    {
                        problem = "a request needs a url in every step.";
                        return false;
                    }

                    break;
            }
        }
        catch (Exception)
        {
            // The exception text can quote the value, so it is not shown.
            problem = type switch
            {
                OKeyType.Totp => "its value is not a base32 secret or an otpauth:// URI.",
                OKeyType.JsonData => "its value is not valid JSON.",
                _ => "its value is not Rest request JSON."
            };
            return false;
        }

        return true;
    }
}
