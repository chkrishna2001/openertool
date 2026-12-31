using System.CommandLine;
using Opener.Services;

namespace Opener.Commands;

/// <summary>
/// One option shared by the root command and `view`, so it can stand before or after the
/// subcommand. There is deliberately no short alias and no environment variable.
/// </summary>
internal static class ForcePrintOption
{
    public static Option<bool> Create() => new(TerminalGuard.ForceFlag,
        "Print a secret even though stdout is a terminal. Without it, o refuses, so a secret is not shown by accident.");
}
