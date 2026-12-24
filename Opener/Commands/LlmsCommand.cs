using System;
using System.CommandLine;
using System.IO;
using Spectre.Console;

namespace Opener.Commands;

/// <summary>
/// Prints llms.txt, embedded at build time so it works offline and matches this version.
/// </summary>
public class LlmsCommand : Command
{
    public const string CommandName = "llms";

    public LlmsCommand(IAnsiConsole? console = null)
        : base(CommandName, "Print the deep reference for AI agents and scripts (llms.txt).")
    {
        var _console = console ?? AnsiConsole.Console;

        // Written to the raw writer: AnsiConsole would wrap lines and could add colour codes.
        this.SetHandler(() => _console.Profile.Out.Writer.Write(Read()));
    }

    public static string Read()
    {
        using var stream = typeof(LlmsCommand).Assembly.GetManifestResourceStream("llms.txt")
            ?? throw new InvalidOperationException("llms.txt is missing from this build.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
