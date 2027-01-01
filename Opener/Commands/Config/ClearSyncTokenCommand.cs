using System.CommandLine;
using Opener.Services;
using Spectre.Console;

namespace Opener.Commands.Config;

public class ClearSyncTokenCommand : Command
{
    public ClearSyncTokenCommand(IAnsiConsole? console = null, ICredentialService? credentialService = null)
        : base("clear-sync-token", "Remove the stored git sync token.")
    {
        var _console = console ?? AnsiConsole.Console;

        this.SetHandler(() =>
        {
            (credentialService ?? CredentialServiceFactory.Create("git-sync")).ClearPassword();
            _console.MarkupLine("[green]Sync token removed.[/]");
        });
    }
}
