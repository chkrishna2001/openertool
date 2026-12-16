using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Opener.Services;

/// <summary>
/// Splits a LocalPath key's value into the program/file to run and its stored arguments.
/// Backslashes are never escape characters, so Windows paths are written as-is.
/// </summary>
internal static class CommandLineParser
{
    /// <summary>
    /// The first element of the result is the path, the rest are arguments. Rules, in order:
    /// a value starting with a quote is tokenized; a value that exists on disk is one path
    /// (spaces and all); otherwise the longest leading part that is an existing file is the
    /// path (so C:\Program Files\...\app.exe --flag needs no quotes); otherwise a bare command
    /// name (found via PATH) is split from its arguments; anything else is left whole.
    /// </summary>
    public static List<string> Split(string value)
    {
        var text = (value ?? string.Empty).Trim();
        if (text.StartsWith('"'))
        {
            var quoted = Tokenize(text);
            return quoted.Count > 0 ? quoted : new List<string> { text };
        }

        if (File.Exists(text) || Directory.Exists(text))
        {
            return new List<string> { text };
        }

        for (var i = text.Length - 1; i > 0; i--)
        {
            if (!char.IsWhiteSpace(text[i])) continue;

            var prefix = text.Substring(0, i).TrimEnd();
            if (File.Exists(prefix))
            {
                var parts = new List<string> { prefix };
                parts.AddRange(Tokenize(text.Substring(i)));
                return parts;
            }
        }

        var tokens = Tokenize(text);
        if (tokens.Count > 1 && tokens[0].IndexOfAny(new[] { '/', '\\' }) < 0)
        {
            return tokens;
        }

        return new List<string> { text };
    }

    /// <summary>
    /// Whitespace separates arguments, double quotes group them, and "" inside a quoted
    /// section is a literal quote.
    /// </summary>
    public static List<string> Tokenize(string text)
    {
        var tokens = new List<string>();
        var current = new StringBuilder();
        var inQuotes = false;
        var hasToken = false;

        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c == '"')
            {
                if (inQuotes && i + 1 < text.Length && text[i + 1] == '"')
                {
                    current.Append('"');
                    i++;
                }
                else
                {
                    inQuotes = !inQuotes;
                    hasToken = true;
                }
            }
            else if (char.IsWhiteSpace(c) && !inQuotes)
            {
                if (hasToken) tokens.Add(current.ToString());
                current.Clear();
                hasToken = false;
            }
            else
            {
                current.Append(c);
                hasToken = true;
            }
        }

        if (hasToken) tokens.Add(current.ToString());
        return tokens;
    }

    /// <summary>Inverse of <see cref="Tokenize"/>, for printing a resolved command line.</summary>
    public static string Join(IEnumerable<string> parts) => string.Join(" ", parts.Select(p =>
        p.Length == 0 || p.Contains('"') || p.Any(char.IsWhiteSpace)
            ? "\"" + p.Replace("\"", "\"\"") + "\""
            : p));
}
