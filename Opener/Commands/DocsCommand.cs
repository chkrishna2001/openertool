using System;
using System.CommandLine;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Opener.Services;
using Spectre.Console;

namespace Opener.Commands;

public class DocsCommand : Command
{
    public const string SiteUrl = "https://chkrishna2001.github.io/openertool/";

    public DocsCommand(IAnsiConsole? console = null, Action<string>? openUrl = null)
        : base("docs", "Open the documentation website in your default browser.")
    {
        var _console = console ?? AnsiConsole.Console;
        var open = openUrl ?? OpenUrl;

        this.SetHandler(() =>
        {
            // Printed first, so it can be copied where no browser can be opened.
            _console.WriteLine(SiteUrl);
            try
            {
                open(SiteUrl);
            }
            catch (Exception ex)
            {
                CliOutput.Fail(_console, $"[red]Could not open a browser:[/] {Markup.Escape(ex.Message)}");
            }
        });
    }

    private static void OpenUrl(string url)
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
}
