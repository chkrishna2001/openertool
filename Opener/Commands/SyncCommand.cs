using System.CommandLine;
using System.Threading.Tasks;
using Opener.Services;
using Spectre.Console;

namespace Opener.Commands;

public class SyncCommand : Command
{
    public SyncCommand(IConfigService configService, IGitSyncService gitSyncService, IAnsiConsole? console = null)
        : base("sync", "Push/pull the encrypted vault through a git remote instead of a cloud-storage client.\n\n" +
                      "Setup:\n" +
                      "  o config set-sync-remote git@github.com:me/opener-vault.git\n" +
                      "  o config set-sync-token <token>   # only needed for https:// remotes\n\n" +
                      "Examples:\n" +
                      "  o sync push\n" +
                      "  o sync pull\n" +
                      "  o sync status")
    {
        var _console = console ?? AnsiConsole.Console;

        var pushCommand = new Command("push", "Push the current vault to the sync remote.");
        pushCommand.SetHandler(async () =>
        {
            var result = await gitSyncService.PushAsync();
            if (result.Success) _console.MarkupLine($"[green]{Markup.Escape(result.Message)}[/]");
            else CliOutput.Fail(_console, $"[red]{Markup.Escape(result.Message)}[/]");
        });

        var pullCommand = new Command("pull", "Pull the vault from the sync remote (backs up your current vault first).");
        pullCommand.SetHandler(async () =>
        {
            var result = await gitSyncService.PullAsync();
            if (result.Success) _console.MarkupLine($"[green]{Markup.Escape(result.Message)}[/]");
            else CliOutput.Fail(_console, $"[red]{Markup.Escape(result.Message)}[/]");
        });

        var statusCommand = new Command("status",
            "Contact the sync remote and report whether the vault is in sync, plus when it last synced.");
        statusCommand.SetHandler(async () =>
        {
            var conf = configService.GetConfig();
            if (string.IsNullOrWhiteSpace(conf.GitSyncRemote))
            {
                _console.MarkupLine("[yellow]No sync remote configured.[/] Run 'o config set-sync-remote <url>' to set one up.");
                return;
            }
            _console.MarkupLine($"Remote: {Markup.Escape(conf.GitSyncRemote)}");
            _console.MarkupLine(conf.AutoSyncEnabled
                ? "Auto-sync: [green]enabled[/] [dim](pushes after add/update/delete/import; never pulls)[/]"
                : "Auto-sync: disabled [dim](run 'o sync push' yourself)[/]");

            var status = await gitSyncService.GetStatusAsync();
            var (color, label) = status.State switch
            {
                SyncState.InSync => ("green", "In sync"),
                SyncState.NothingToSync => ("green", "Nothing to sync"),
                SyncState.PushNeeded => ("yellow", "Push needed"),
                SyncState.PullNeeded => ("yellow", "Pull needed"),
                SyncState.Diverged => ("red", "Conflict"),
                SyncState.RemoteUnreachable => ("red", "Remote unreachable"),
                SyncState.GitMissing => ("red", "git not found"),
                _ => ("yellow", "Not configured"),
            };
            _console.MarkupLine($"Status: [{color}]{label}[/] - {Markup.Escape(status.Detail)}");
            _console.MarkupLine($"Last synced: {FormatTime(status.LastSuccessUtc, "not recorded on this machine yet")}");
            if (status.LastError != null)
            {
                _console.MarkupLine($"Last error: [red]{Markup.Escape(status.LastError)}[/] [dim]({FormatTime(status.LastAttemptUtc, "unknown time")})[/]");
            }
        });

        AddCommand(pushCommand);
        AddCommand(pullCommand);
        AddCommand(statusCommand);
    }

    private static string FormatTime(DateTime? utc, string fallback)
    {
        if (utc == null) return fallback;
        var age = DateTime.UtcNow - utc.Value;
        var ago = age.TotalSeconds < 60 ? "just now"
            : age.TotalMinutes < 60 ? $"{(int)age.TotalMinutes} min ago"
            : age.TotalHours < 48 ? $"{(int)age.TotalHours} h ago"
            : $"{(int)age.TotalDays} days ago";
        return $"{utc.Value.ToLocalTime():yyyy-MM-dd HH:mm} ({ago})";
    }
}
