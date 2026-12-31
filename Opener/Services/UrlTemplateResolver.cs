using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Opener.Services;

public class UrlTemplateResolutionResult
{
    public string Value { get; set; } = string.Empty;
    public List<string> Warnings { get; set; } = new();

    /// <summary>A {{key:name}} reference put the value of a secret key into <see cref="Value"/>.</summary>
    public bool HoldsSecret { get; set; }
}

public static class UrlTemplateResolver
{
    private static readonly Regex IndexedPlaceholderRegex = new(@"\{(\d+)(?:[^}]*)\}", RegexOptions.Compiled);
    private static readonly Regex NamedPlaceholderRegex = new(@"<([a-zA-Z][a-zA-Z0-9_-]*)>", RegexOptions.Compiled);

    // Exactly {N}, not part of {{N}} - free text can't go through string.Format, which
    // throws on any stray brace and collapses {{ / }} into single braces.
    private static readonly Regex StrictIndexedPlaceholderRegex = new(@"(?<!\{)\{(\d+)\}(?!\})", RegexOptions.Compiled);

    public static UrlTemplateResolutionResult Resolve(
        string template,
        string[]? args,
        Dictionary<string, Dictionary<string, string>>? globalAliases,
        Dictionary<string, string>? globalDefaults,
        Dictionary<string, Dictionary<string, string>>? keyAliases,
        Dictionary<string, string>? keyDefaults)
        => ResolveCore(template, args, globalAliases, globalDefaults, keyAliases, keyDefaults, strictIndexed: false);

    /// <summary>
    /// Same placeholder rules as <see cref="Resolve"/> ({0} positional, &lt;name&gt; named with
    /// aliases/defaults), but for free text (Template keys): only an exact {N} is a placeholder,
    /// so {{0}}, {0:x}, JSON, and code braces are all left exactly as written.
    /// </summary>
    public static UrlTemplateResolutionResult ResolveText(
        string template,
        string[]? args,
        Dictionary<string, Dictionary<string, string>>? globalAliases,
        Dictionary<string, string>? globalDefaults,
        Dictionary<string, Dictionary<string, string>>? keyAliases,
        Dictionary<string, string>? keyDefaults)
        => ResolveCore(template, args, globalAliases, globalDefaults, keyAliases, keyDefaults, strictIndexed: true);

    // One alternation so a single left-to-right scan sees every token in the original text.
    // {{...}} is tried first, so {{0}} is a double-brace token, never a {0} placeholder.
    private static readonly Regex SinglePassTokenRegex = new(
        @"\{\{(?<inner>[^{}]+)\}\}|(?<!\{)\{(?<index>\d+)\}(?!\})|<(?<name>[a-zA-Z][a-zA-Z0-9_-]*)>",
        RegexOptions.Compiled);

    // Same, but {N} may be followed by "}" so compact JSON such as {"count":{0}} works.
    // {{0}} still matches the double-brace alternative first.
    private static readonly Regex BodyTokenRegex = new(
        @"\{\{(?<inner>[^{}]+)\}\}|(?<!\{)\{(?<index>\d+)\}|<(?<name>[a-zA-Z][a-zA-Z0-9_-]*)>",
        RegexOptions.Compiled);

    /// <summary>
    /// Assigns args to the placeholders of several texts at once, in the order given, so that
    /// different names in different texts take different positional args. Pass the result to
    /// <see cref="ResolveSinglePass"/> for each text.
    /// </summary>
    internal static PlaceholderValues ResolveSharedValues(
        IEnumerable<string?> templates,
        string[]? args,
        Dictionary<string, Dictionary<string, string>>? globalAliases,
        Dictionary<string, string>? globalDefaults,
        Dictionary<string, Dictionary<string, string>>? keyAliases,
        Dictionary<string, string>? keyDefaults,
        List<string> warnings)
    {
        var matches = templates.SelectMany(t => BodyTokenRegex.Matches(t ?? string.Empty)).ToList();
        return ResolvePlaceholderValues(matches, args, globalAliases, globalDefaults, keyAliases, keyDefaults, warnings);
    }

    /// <summary>
    /// Resolves every token of <paramref name="template"/> in one pass over the original text:
    /// {{inner}} via <paramref name="resolveDoubleBrace"/> (null keeps it literal), and, when
    /// <paramref name="placeholders"/> is true, exact {N} and &lt;name&gt; placeholders with the
    /// same arg/alias/default rules as <see cref="Resolve"/>. Inserted values are final: they are
    /// never rescanned, so a value containing {0}, &lt;x&gt; or {{key:x}} reaches the output as-is.
    /// </summary>
    internal static UrlTemplateResolutionResult ResolveSinglePass(
        string? template,
        string[]? args,
        Dictionary<string, Dictionary<string, string>>? globalAliases,
        Dictionary<string, string>? globalDefaults,
        Dictionary<string, Dictionary<string, string>>? keyAliases,
        Dictionary<string, string>? keyDefaults,
        bool placeholders,
        Func<string, string?>? resolveDoubleBrace,
        PlaceholderValues? shared = null,
        Func<string, string>? escape = null,
        bool isBody = false,
        bool isUrl = false)
    {
        var result = new UrlTemplateResolutionResult { Value = template ?? string.Empty };
        if (string.IsNullOrEmpty(result.Value))
        {
            return result;
        }

        var regex = isBody ? BodyTokenRegex : SinglePassTokenRegex;
        var matches = regex.Matches(result.Value).ToList();
        if (matches.Count == 0)
        {
            return result;
        }

        var values = placeholders
            ? shared ?? ResolvePlaceholderValues(matches, args, globalAliases, globalDefaults, keyAliases, keyDefaults, result.Warnings)
            : null;

        // Evaluator, not a replacement string: values are inserted verbatim ($1 etc. are not group references).
        var text = result.Value;
        result.Value = regex.Replace(text, m =>
        {
            if (m.Groups["inner"].Success)
            {
                return resolveDoubleBrace?.Invoke(m.Groups["inner"].Value) ?? m.Value;
            }

            var value = values?.Lookup(m);
            if (value == null)
            {
                return m.Value;
            }

            if (isUrl && values!.IsTyped(m))
            {
                return UrlValue(text.Substring(0, m.Index), value);
            }

            return escape?.Invoke(value) ?? value;
        });

        return result;
    }

    private static readonly Regex AnyTokenRegex = new(@"\{\{[^{}]*\}\}|\{\d+\}|<[a-zA-Z][a-zA-Z0-9_-]*>", RegexOptions.Compiled);

    /// <summary>
    /// A value typed on the command line, placed into a URL after <paramref name="before"/> (the
    /// URL as written in the key). In the path, query or fragment it is percent-encoded, so it
    /// cannot add segments or parameters. In the host part it must not contain anything that ends
    /// the host. A URL that starts with the placeholder takes its base URL from the caller.
    /// </summary>
    private static string UrlValue(string before, string value)
    {
        if (before.Length == 0)
        {
            return value;
        }

        var literal = AnyTokenRegex.Replace(before, "x");
        var scheme = literal.IndexOf("://", StringComparison.Ordinal);
        var afterScheme = scheme < 0 ? literal : literal.Substring(scheme + 3);

        if (afterScheme.IndexOfAny(new[] { '/', '?', '#' }) < 0)
        {
            if (value.IndexOfAny(new[] { '/', '\\', '?', '#', '@' }) >= 0)
            {
                throw new ArgumentException($"'{value}' cannot be used in the host part of the URL.");
            }

            return value;
        }

        // Encoding leaves dots alone, and the URL parser would follow them up the path.
        if ((value == "." || value == "..") && afterScheme.IndexOfAny(new[] { '?', '#' }) < 0)
        {
            throw new ArgumentException($"'{value}' cannot be used in the URL path.");
        }

        // These cannot end a path segment or start a new parameter, so they stay readable.
        return Uri.EscapeDataString(value)
            .Replace("%3D", "=")
            .Replace("%3A", ":")
            .Replace("%2C", ",")
            .Replace("%40", "@");
    }

    /// <summary>
    /// Placeholders over an already-split command line. Each part is resolved on its own, so a
    /// value with spaces stays one argument. Positional args fill placeholders only up to the
    /// first "-" option, so `o key -Verbose` passes the switch through instead of consuming it.
    /// </summary>
    internal static ActionService.LocalCommand ResolveCommand(
        List<string> parts,
        string[]? args,
        Dictionary<string, Dictionary<string, string>>? globalAliases,
        Dictionary<string, string>? globalDefaults,
        Dictionary<string, Dictionary<string, string>>? keyAliases,
        Dictionary<string, string>? keyDefaults)
    {
        args ??= Array.Empty<string>();
        var matches = parts.SelectMany(p => SinglePassTokenRegex.Matches(p))
            .Where(m => m.Groups["index"].Success || m.Groups["name"].Success)
            .ToList();

        if (matches.Count == 0)
        {
            return new ActionService.LocalCommand(parts, args, false, new List<string>());
        }

        var names = new HashSet<string>(
            matches.Where(m => m.Groups["name"].Success).Select(m => m.Groups["name"].Value),
            StringComparer.OrdinalIgnoreCase);
        var maxIndex = matches.Max(m => int.TryParse(m.Groups["index"].Value, out var i) ? i : -1);

        // How many positionals the placeholders can take: every {N}, then each <name> not given by name.
        var (namedArgs, _) = SplitArgs(args);
        var wanted = maxIndex + 1 + names.Count(n => !namedArgs.ContainsKey(n));

        var consumable = new List<string>();
        var passThrough = new List<string>();
        var seenOption = false;

        foreach (var arg in args)
        {
            var isNameValue = TryParseKeyValue(arg, out var name, out _);
            if (isNameValue && names.Contains(name))
            {
                consumable.Add(arg);
                continue;
            }

            seenOption |= arg.StartsWith('-');
            if (!seenOption && !isNameValue && wanted > 0)
            {
                consumable.Add(arg);
                wanted--;
            }
            else
            {
                passThrough.Add(arg);
            }
        }

        var warnings = new List<string>();
        var values = ResolvePlaceholderValues(matches, consumable.ToArray(), globalAliases, globalDefaults, keyAliases, keyDefaults, warnings);
        var resolved = parts
            .Select(p => SinglePassTokenRegex.Replace(p, m => values.Lookup(m) ?? m.Value))
            .ToList();

        return new ActionService.LocalCommand(resolved, passThrough.ToArray(), true, warnings);
    }

    internal sealed record PlaceholderValues(Dictionary<int, string> Indexed, Dictionary<string, string> Named, HashSet<string> TypedNames)
    {
        /// <summary>True when the value came from the command line, not from a stored alias or default.</summary>
        public bool IsTyped(Match m) => m.Groups["index"].Success || TypedNames.Contains(m.Groups["name"].Value);

        public string? Lookup(Match m)
        {
            if (m.Groups["index"].Success)
            {
                return int.TryParse(m.Groups["index"].Value, out var idx) && Indexed.TryGetValue(idx, out var v) ? v : null;
            }

            return m.Groups["name"].Success && Named.TryGetValue(m.Groups["name"].Value, out var named) ? named ?? string.Empty : null;
        }
    }

    private static PlaceholderValues ResolvePlaceholderValues(
        IReadOnlyList<Match> matches,
        string[]? args,
        Dictionary<string, Dictionary<string, string>>? globalAliases,
        Dictionary<string, string>? globalDefaults,
        Dictionary<string, Dictionary<string, string>>? keyAliases,
        Dictionary<string, string>? keyDefaults,
        List<string> warnings)
    {
        var indexedValues = new Dictionary<int, string>();
        var namedValues = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var typedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        // "a=b" is a named value only if there is an <a> to take it; otherwise (base64
        // padding, query strings) it is an ordinary positional arg.
        var names = new HashSet<string>(
            matches.Where(m => m.Groups["name"].Success).Select(m => m.Groups["name"].Value),
            StringComparer.OrdinalIgnoreCase);
        var (namedArgs, positionalArgs) = SplitArgs(args, names);

        // Indexed {N} first: {N} takes positional arg N; the highest index decides how many are consumed.
        var maxIndex = -1;
        foreach (var m in matches)
        {
            if (m.Groups["index"].Success && int.TryParse(m.Groups["index"].Value, out var idx))
            {
                maxIndex = Math.Max(maxIndex, idx);
                if (idx < positionalArgs.Count)
                {
                    indexedValues[idx] = positionalArgs[idx];
                }
            }
        }

        var consumed = 0;
        if (maxIndex >= 0)
        {
            consumed = Math.Min(positionalArgs.Count, maxIndex + 1);
            if (positionalArgs.Count < maxIndex + 1)
            {
                warnings.Add("Some indexed placeholders were missing input values and were left unresolved.");
            }
        }

        // Then <name> in order of first appearance: name=value, next unused positional, default.
        var placeholderOrder = matches
            .Where(m => m.Groups["name"].Success)
            .Select(m => m.Groups["name"].Value)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (placeholderOrder.Count > 0)
        {
            var aliases = MergeAliases(globalAliases, keyAliases);
            var defaults = MergeDefaults(globalDefaults, keyDefaults);
            var positionalIndex = consumed;

            void Take(string placeholder, string typed)
            {
                namedValues[placeholder] = ResolveAlias(aliases, placeholder, typed);
                if (!aliases.TryGetValue(placeholder, out var map) || !map.ContainsKey(typed))
                {
                    typedNames.Add(placeholder);
                }
            }

            foreach (var placeholder in placeholderOrder)
            {
                if (namedArgs.TryGetValue(placeholder, out var explicitValue))
                {
                    Take(placeholder, explicitValue);
                }
                else if (positionalIndex < positionalArgs.Count)
                {
                    Take(placeholder, positionalArgs[positionalIndex++]);
                }
                else if (defaults.TryGetValue(placeholder, out var defaultValue))
                {
                    namedValues[placeholder] = ResolveAlias(aliases, placeholder, defaultValue);
                }
                else
                {
                    warnings.Add($"No value provided for <{placeholder}>. Keeping placeholder as-is.");
                }
            }

            if (positionalIndex < positionalArgs.Count)
            {
                warnings.Add("Some positional arguments were unused.");
            }
        }

        return new PlaceholderValues(indexedValues, namedValues, typedNames);
    }

    private static (Dictionary<string, string> Named, List<string> Positional) SplitArgs(string[]? args, HashSet<string>? names = null)
    {
        var namedArgs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var positionalArgs = new List<string>();

        foreach (var token in args ?? Array.Empty<string>())
        {
            if (TryParseKeyValue(token, out var key, out var value) && (names == null || names.Contains(key)))
            {
                namedArgs[key] = value;
                continue;
            }

            positionalArgs.Add(token);
        }

        return (namedArgs, positionalArgs);
    }

    private static UrlTemplateResolutionResult ResolveCore(
        string template,
        string[]? args,
        Dictionary<string, Dictionary<string, string>>? globalAliases,
        Dictionary<string, string>? globalDefaults,
        Dictionary<string, Dictionary<string, string>>? keyAliases,
        Dictionary<string, string>? keyDefaults,
        bool strictIndexed)
    {
        var result = new UrlTemplateResolutionResult { Value = template ?? string.Empty };
        if (string.IsNullOrEmpty(result.Value))
        {
            return result;
        }

        var (namedArgs, positionalArgs) = SplitArgs(args);

        var indexedOutcome = strictIndexed
            ? ResolveIndexedPlaceholdersStrict(result.Value, positionalArgs)
            : ResolveIndexedPlaceholders(result.Value, positionalArgs);
        result.Value = indexedOutcome.Value;
        result.Warnings.AddRange(indexedOutcome.Warnings);

        var mergedAliases = MergeAliases(globalAliases, keyAliases);
        var mergedDefaults = MergeDefaults(globalDefaults, keyDefaults);

        var remainingPositional = positionalArgs.Skip(indexedOutcome.ConsumedPositionalCount).ToList();
        var namedOutcome = ResolveNamedPlaceholders(result.Value, namedArgs, remainingPositional, mergedAliases, mergedDefaults);

        result.Value = namedOutcome.Value;
        result.Warnings.AddRange(namedOutcome.Warnings);

        return result;
    }

    private static (string Value, int ConsumedPositionalCount, List<string> Warnings) ResolveIndexedPlaceholders(string template, List<string> positionalArgs)
    {
        var warnings = new List<string>();
        var matches = IndexedPlaceholderRegex.Matches(template);
        if (matches.Count == 0)
        {
            return (template, 0, warnings);
        }

        var maxIndex = -1;
        foreach (Match match in matches)
        {
            if (!int.TryParse(match.Groups[1].Value, out var idx))
            {
                continue;
            }

            if (idx > maxIndex)
            {
                maxIndex = idx;
            }
        }

        if (maxIndex < 0)
        {
            return (template, 0, warnings);
        }

        var formatArgs = new object?[maxIndex + 1];
        for (var i = 0; i <= maxIndex; i++)
        {
            formatArgs[i] = i < positionalArgs.Count ? positionalArgs[i] : "{" + i + "}";
        }

        try
        {
            var formatted = string.Format(template, formatArgs);
            var consumed = Math.Min(positionalArgs.Count, maxIndex + 1);
            if (positionalArgs.Count < maxIndex + 1)
            {
                warnings.Add("Some indexed placeholders were missing input values and were left unresolved.");
            }

            return (formatted, consumed, warnings);
        }
        catch (FormatException)
        {
            warnings.Add("Format string mismatch. Indexed placeholders were not fully resolved.");

            var replaced = IndexedPlaceholderRegex.Replace(template, match =>
            {
                var idx = int.Parse(match.Groups[1].Value);
                return idx < positionalArgs.Count ? positionalArgs[idx] : match.Value;
            });

            var consumed = Math.Min(positionalArgs.Count, maxIndex + 1);
            return (replaced, consumed, warnings);
        }
    }

    private static (string Value, int ConsumedPositionalCount, List<string> Warnings) ResolveIndexedPlaceholdersStrict(string template, List<string> positionalArgs)
    {
        var warnings = new List<string>();
        var matches = StrictIndexedPlaceholderRegex.Matches(template);
        if (matches.Count == 0)
        {
            return (template, 0, warnings);
        }

        var maxIndex = matches.Max(m => int.TryParse(m.Groups[1].Value, out var idx) ? idx : -1);
        if (maxIndex < 0)
        {
            return (template, 0, warnings);
        }

        var replaced = StrictIndexedPlaceholderRegex.Replace(template, match =>
            int.TryParse(match.Groups[1].Value, out var idx) && idx < positionalArgs.Count
                ? positionalArgs[idx]
                : match.Value);

        if (positionalArgs.Count < maxIndex + 1)
        {
            warnings.Add("Some indexed placeholders were missing input values and were left unresolved.");
        }

        return (replaced, Math.Min(positionalArgs.Count, maxIndex + 1), warnings);
    }

    private static (string Value, List<string> Warnings) ResolveNamedPlaceholders(
        string template,
        Dictionary<string, string> namedArgs,
        List<string> positionalArgs,
        Dictionary<string, Dictionary<string, string>> aliases,
        Dictionary<string, string> defaults)
    {
        var warnings = new List<string>();
        var matches = NamedPlaceholderRegex.Matches(template);
        if (matches.Count == 0)
        {
            return (template, warnings);
        }

        var placeholderOrder = matches
            .Select(m => m.Groups[1].Value)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var resolvedValues = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var positionalIndex = 0;

        foreach (var placeholder in placeholderOrder)
        {
            if (namedArgs.TryGetValue(placeholder, out var explicitValue))
            {
                resolvedValues[placeholder] = ResolveAlias(aliases, placeholder, explicitValue);
                continue;
            }

            if (positionalIndex < positionalArgs.Count)
            {
                var positionalValue = positionalArgs[positionalIndex++];
                resolvedValues[placeholder] = ResolveAlias(aliases, placeholder, positionalValue);
                continue;
            }

            if (defaults.TryGetValue(placeholder, out var defaultValue))
            {
                resolvedValues[placeholder] = ResolveAlias(aliases, placeholder, defaultValue);
                continue;
            }

            warnings.Add($"No value provided for <{placeholder}>. Keeping placeholder as-is.");
        }

        if (positionalIndex < positionalArgs.Count)
        {
            warnings.Add("Some positional arguments were unused.");
        }

        foreach (var kvp in resolvedValues)
        {
            var tokenRegex = new Regex($"<{Regex.Escape(kvp.Key)}>", RegexOptions.IgnoreCase);
            // Evaluator, not a replacement string: a value like "$100" must not be read as a $1 group reference.
            var replacement = kvp.Value ?? string.Empty;
            template = tokenRegex.Replace(template, _ => replacement);
        }

        return (template, warnings);
    }

    private static Dictionary<string, Dictionary<string, string>> MergeAliases(
        Dictionary<string, Dictionary<string, string>>? globalAliases,
        Dictionary<string, Dictionary<string, string>>? keyAliases)
    {
        var merged = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);

        if (globalAliases != null)
        {
            foreach (var entry in globalAliases)
            {
                merged[entry.Key] = CloneInnerMap(entry.Value);
            }
        }

        if (keyAliases != null)
        {
            foreach (var entry in keyAliases)
            {
                if (!merged.TryGetValue(entry.Key, out var inner))
                {
                    merged[entry.Key] = CloneInnerMap(entry.Value);
                }
                else
                {
                    // Merge inner maps: key-level entries override global entries, but preserve other global entries
                    foreach (var kv in entry.Value)
                    {
                        inner[kv.Key] = kv.Value;
                    }
                }
            }
        }

        return merged;
    }

    private static Dictionary<string, string> MergeDefaults(
        Dictionary<string, string>? globalDefaults,
        Dictionary<string, string>? keyDefaults)
    {
        var merged = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        if (globalDefaults != null)
        {
            foreach (var entry in globalDefaults)
            {
                merged[entry.Key] = entry.Value;
            }
        }

        if (keyDefaults != null)
        {
            foreach (var entry in keyDefaults)
            {
                merged[entry.Key] = entry.Value;
            }
        }

        return merged;
    }

    private static Dictionary<string, string> CloneInnerMap(Dictionary<string, string>? source)
    {
        var clone = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (source == null)
        {
            return clone;
        }

        foreach (var kvp in source)
        {
            clone[kvp.Key] = kvp.Value;
        }

        return clone;
    }

    private static string ResolveAlias(
        Dictionary<string, Dictionary<string, string>> aliases,
        string placeholder,
        string value)
    {
        if (!aliases.TryGetValue(placeholder, out var aliasMap))
        {
            return value;
        }

        if (aliasMap.TryGetValue(value, out var aliasValue))
        {
            return aliasValue;
        }

        return value;
    }

    private static bool TryParseKeyValue(string token, out string key, out string value)
    {
        key = string.Empty;
        value = string.Empty;

        if (string.IsNullOrWhiteSpace(token))
        {
            return false;
        }

        var sepIndex = token.IndexOf('=');
        if (sepIndex <= 0)
        {
            return false;
        }

        key = token.Substring(0, sepIndex).Trim();
        value = token.Substring(sepIndex + 1).Trim();

        return !string.IsNullOrWhiteSpace(key);
    }
}
