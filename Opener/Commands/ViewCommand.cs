using System;
using System.CommandLine;
using System.Linq;
using Opener.Services;
using Spectre.Console;

namespace Opener.Commands;

public class ViewCommand : Command
{
    public ViewCommand(IStorageService storageService, IAnsiConsole? console = null, TerminalGuard? guard = null, Option<bool>? forcePrintOption = null)
        : base("view", "View the raw details and stored value of a key.")
    {
        var _console = console ?? AnsiConsole.Console;
        var _guard = guard ?? new TerminalGuard();
        var forcePrintOpt = forcePrintOption ?? ForcePrintOption.Create();
        AddOption(forcePrintOpt);

        var keyArg = new Argument<string>("key", "The name of the key to view.");
        AddArgument(keyArg);

        this.SetHandler((string keyName, bool forcePrint) =>
        {
            _guard.ForcePrint = forcePrint;
            var keys = storageService.GetKeys();
            var key = keys.FirstOrDefault(x => x?.Key != null && x.Key.Equals(keyName, StringComparison.OrdinalIgnoreCase));
            if (key == null)
            {
                CliOutput.Fail(_console, $"[red]Key '{Markup.Escape(keyName ?? string.Empty)}' not found.[/]");
                return;
            }

            CommandHelpers.DisplayKey(key, _console, _guard);
        }, keyArg, forcePrintOpt);
    }
}
