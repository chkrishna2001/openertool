using System.Linq;
using System.CommandLine.Parsing;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Opener.Models;
using Opener.Services;
using Spectre.Console;
using Spectre.Console.Json;

namespace Opener.Commands;

public static class CommandHelpers
{
    public const string UrlAliasJsonHelp = "Inline JSON or a JSON file path. Shape: { \"placeholder\": { \"input\": \"replacement\" } }. Example file content: { \"env\": { \"d\": \"-dev\", \"u\": \"-uat\", \"p\": \"\" } }";
    public const string DefaultParamsJsonHelp = "Inline JSON or a JSON file path. Shape: { \"placeholder\": \"defaultValue\" }. Example file content: { \"user\": \"krishna\", \"region\": \"us\" }";

    /// <summary>
    /// Whether <paramref name="keyName"/> is the name or an alias of a root command, in any case:
    /// `o <name>` runs the command, so a key of that name needs `o -- <name>`. Read from the
    /// registered commands, so a new one is reserved without a list to update.
    /// </summary>
    public static bool IsReservedName(ParseResult parsed, string? keyName)
        => parsed.RootCommandResult.Command.Subcommands
            .Any(command => command.Aliases.Any(alias => alias.Equals(keyName, StringComparison.OrdinalIgnoreCase)));

    public static bool TryParsePairs(string[] pairs, out Dictionary<string, string> parsed, out string error)
    {
        parsed = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        error = string.Empty;

        foreach (var pair in pairs)
        {
            var separatorIndex = pair.IndexOf('=');
            if (separatorIndex <= 0)
            {
                error = $"{pair}. Use input=replacement, for example d=-dev or p=.";
                return false;
            }

            var key = pair.Substring(0, separatorIndex).Trim();
            if (string.IsNullOrWhiteSpace(key))
            {
                error = $"{pair}. Alias input cannot be empty.";
                return false;
            }

            parsed[key] = pair.Substring(separatorIndex + 1);
        }

        return true;
    }

    public static string ResolveJsonInput(string? jsonOrFile)
    {
        if (string.IsNullOrWhiteSpace(jsonOrFile))
        {
            return string.Empty;
        }

        if (jsonOrFile == "-")
        {
            return Console.In.ReadToEnd();
        }

        if (File.Exists(jsonOrFile))
        {
            return ReadJsonFile(jsonOrFile);
        }

        return jsonOrFile;
    }

    public static string ReadJsonFile(string path)
    {
        return File.ReadAllText(path);
    }

    public static string NormalizeJson(string input)
    {
        if (string.IsNullOrWhiteSpace(input)) return input;

        var sb = new System.Text.StringBuilder();
        bool inDoubleQuote = false;
        bool inSingleQuote = false;

        for (int i = 0; i < input.Length; i++)
        {
            char c = input[i];

            if (c == '\\')
            {
                if (i + 1 < input.Length)
                {
                    char next = input[i + 1];
                    if (inSingleQuote && next == '\'')
                    {
                        sb.Append('\'');
                        i++;
                    }
                    else if (inSingleQuote && next == '"')
                    {
                        sb.Append("\\\"");
                        i++;
                    }
                    else
                    {
                        sb.Append(c);
                        sb.Append(next);
                        i++;
                    }
                }
                else
                {
                    sb.Append(c);
                }
            }
            else if (c == '"')
            {
                if (!inSingleQuote)
                {
                    inDoubleQuote = !inDoubleQuote;
                    sb.Append(c);
                }
                else
                {
                    sb.Append("\\\"");
                }
            }
            else if (c == '\'')
            {
                if (!inDoubleQuote)
                {
                    inSingleQuote = !inSingleQuote;
                    sb.Append('"');
                }
                else
                {
                    sb.Append(c);
                }
            }
            else
            {
                sb.Append(c);
            }
        }

        return sb.ToString();
    }

    public static void DisplayKey(OKey key, IAnsiConsole console, TerminalGuard guard)
    {
        // Whatever stdout is, and with --force-print too.
        if (key.KeyType == OKeyType.Totp)
        {
            CliOutput.Refuse(console, $"[red]Not shown:[/] {Markup.Escape($"o never displays a TOTP seed, so '{key.Key}' cannot be viewed.")}");
            CliOutput.Warn(console, Markup.Escape($"For the current code, run: {TerminalGuard.ReadCommand(key.Key)}"));
            return;
        }

        if (TerminalGuard.IsSecret(key.KeyType) && guard.Blocks)
        {
            TerminalGuard.Refuse(console, $"the stored value of '{key.Key}'", TerminalGuard.ValueHints(key.Key));
            return;
        }

        var table = new Table().DoubleBorder();
        table.AddColumn("[bold]Property[/]");
        table.AddColumn("[bold]Value[/]");

        table.AddRow(new Text("Key"), new Text(key.Key));
        table.AddRow(new Text("Type"), new Text(key.KeyType.ToString()));
        table.AddRow(new Text("Elevated"), new Text(key.Elevated ? "Yes" : "No", new Style(foreground: key.Elevated ? Color.Red : Color.Default)));

        if (!string.IsNullOrEmpty(key.Description))
        {
            table.AddRow(new Text("Description"), new Text(key.Description));
        }

        if (key.UrlAliases != null && key.UrlAliases.Count > 0)
        {
            var aliasesJson = JsonSerializer.Serialize(key.UrlAliases, OpenerJsonContext.Default.DictionaryStringDictionaryStringString);
            table.AddRow(new Text("URL Aliases"), new JsonText(aliasesJson));
        }

        if (key.DefaultParams != null && key.DefaultParams.Count > 0)
        {
            var paramsJson = JsonSerializer.Serialize(key.DefaultParams, OpenerJsonContext.Default.DictionaryStringString);
            table.AddRow(new Text("Default Params"), new JsonText(paramsJson));
        }

        try
        {
            using var doc = JsonDocument.Parse(key.Value);
            table.AddRow(new Text("Value"), new JsonText(key.Value));
        }
        catch
        {
            table.AddRow(new Text("Value"), new Text(key.Value));
        }

        console.Write(table);
    }
}
