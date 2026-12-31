using System;
using System.Linq;
using Opener.Models;
using Spectre.Console;

namespace Opener.Services;

/// <summary>
/// Keeps secrets from being printed to a terminal by accident. It only looks at whether
/// stdout is a terminal, so it is not a security boundary: pipes, redirects, `$(...)`, `tee`
/// and --force-print all still hand out the value.
/// </summary>
public sealed class TerminalGuard
{
    public const string ForceFlag = "--force-print";

    private readonly Func<bool> _stdoutIsTerminal;

    public TerminalGuard(Func<bool>? stdoutIsTerminal = null)
        => _stdoutIsTerminal = stdoutIsTerminal ?? (() => !Console.IsOutputRedirected);

    /// <summary>Set from <see cref="ForceFlag"/> for the command being run.</summary>
    public bool ForcePrint { get; set; }

    /// <summary>True when secret text must not be written to stdout.</summary>
    public bool Blocks => !ForcePrint && _stdoutIsTerminal();

    /// <summary>
    /// Types whose stored value is, or can carry, a credential. Rest is here because its
    /// headers, body and URL often hold one inline.
    /// </summary>
    public static bool IsSecret(OKeyType type)
        => type is OKeyType.Data or OKeyType.JsonData or OKeyType.Totp or OKeyType.Rest;

    /// <summary>"o &lt;key&gt; -r" as it can be typed.</summary>
    public static string ReadCommand(string key)
    {
        var plain = key.All(c => char.IsLetterOrDigit(c) || c is '-' or '_' or '.');
        return $"o {(plain ? key : $"'{key.Replace("'", "''")}'")} -r";
    }

    /// <summary>The two ways out offered for a stored value: capture it, or ask for it.</summary>
    public static string[] ValueHints(string key)
    {
        var read = ReadCommand(key);
        var hints = new[] { $"Pass it to a command without showing it: TOKEN=$({read}) <command>" };
        return OperatingSystem.IsWindows()
            ? [.. hints, $"In PowerShell: $env:TOKEN = {read}"]
            : hints;
    }

    /// <summary>
    /// Says on stderr what was withheld and how to get it. <paramref name="what"/> and the
    /// hints are plain text and must not contain stored values.
    /// </summary>
    public static void Refuse(IAnsiConsole console, string what, params string[] hints)
    {
        CliOutput.Refuse(console, $"[red]Not printed:[/] {Markup.Escape(what)} would appear in your terminal.");
        foreach (var hint in hints)
        {
            CliOutput.Warn(console, Markup.Escape(hint));
        }

        CliOutput.Warn(console, $"To print it anyway, add {ForceFlag}.");
    }
}
