using System.Collections.Generic;
using System.CommandLine.Builder;

namespace Opener.Commands;

public static class LiteralAtArguments
{
    /// <summary>
    /// System.CommandLine reads "@x" as a response file named x. Values passed to keys
    /// (handles, "@file" syntax of the launched program) must arrive as typed.
    /// </summary>
    public static CommandLineBuilder UseLiteralAtArguments(this CommandLineBuilder builder)
        => builder.UseTokenReplacer((string _, out IReadOnlyList<string>? tokens, out string? error) =>
        {
            tokens = null;
            error = null;
            return false;
        });
}