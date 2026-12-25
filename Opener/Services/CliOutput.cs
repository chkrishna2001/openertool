using System;
using Spectre.Console;

namespace Opener.Services;

/// <summary>
/// Errors and warnings go to stderr, so stdout only ever carries results and
/// `$(o key -r)` cannot capture an error message as if it were the value.
/// </summary>
public static class CliOutput
{
    private static IAnsiConsole? _stdErr;
    private static volatile bool _failed;

    /// <summary>True once any error was reported; Program turns it into a non-zero exit code.</summary>
    public static bool Failed => _failed;

    /// <summary>
    /// Called by Program. Until then (tests), messages go to the console that was passed in.
    /// </summary>
    public static void UseStandardError() => _stdErr = AnsiConsole.Create(new AnsiConsoleSettings
    {
        Out = new AnsiConsoleOutput(Console.Error)
    });

    /// <summary>Reports an error. <paramref name="markup"/> is Spectre markup: escape any variable text.</summary>
    public static void Fail(IAnsiConsole console, string markup)
    {
        _failed = true;
        (_stdErr ?? console).MarkupLine(markup);
    }

    /// <summary>Reports a problem that does not fail the command.</summary>
    public static void Warn(IAnsiConsole console, string markup) => (_stdErr ?? console).MarkupLine(markup);
}
