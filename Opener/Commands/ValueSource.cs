using Opener.Services;
using System;
using System.CommandLine;
using System.IO;
using Opener.Models;
using Spectre.Console;
using TextCopy;

namespace Opener.Commands;

/// <summary>
/// Where 'add' and 'update' take a key's value from. A typed value is always literal text;
/// file, pipe and clipboard contents are only read when asked for with an option.
/// </summary>
internal sealed class ValueSource
{
    public Argument<string?> Value { get; }
    public Option<string?> FromFile { get; } = new(new[] { "--from-file" }, "Use the contents of a file as the value, or '-' to read piped input. The contents are copied into the vault; later edits to the file don't change the key.");
    public Option<bool> FromClipboard { get; } = new(new[] { "--from-clipboard" }, "Use the text on the clipboard as the value.");

    private readonly IAnsiConsole _console;
    private readonly Func<string?> _readClipboard;

    public ValueSource(string description, IAnsiConsole console, Func<string?>? readClipboard)
    {
        Value = new Argument<string?>("value", description + " Stored as typed; omit it when using --from-file or --from-clipboard.")
        {
            Arity = ArgumentArity.ZeroOrOne
        };
        _console = console;
        _readClipboard = readClipboard ?? ClipboardService.GetText;
    }

    public void AddTo(Command command)
    {
        command.AddArgument(Value);
        command.AddOption(FromFile);
        command.AddOption(FromClipboard);
    }

    /// <summary>Reads the value from the one source given, or prints why it can't and returns false.</summary>
    public bool TryRead(string? typed, string? path, bool clipboard, OKeyType type, out string value)
    {
        value = string.Empty;

        var sources = (typed != null ? 1 : 0) + (path != null ? 1 : 0) + (clipboard ? 1 : 0);
        if (sources != 1)
        {
            return Fail("Give exactly one of: a value, --from-file <path>, or --from-clipboard.");
        }

        if (typed != null)
        {
            // These types used to read a typed path (or '-'), so storing it silently would surprise.
            var isJson = type is OKeyType.JsonData or OKeyType.Rest or OKeyType.EmailTemplate or OKeyType.CalendarEvent;
            if (isJson && (typed == "-" || File.Exists(typed)))
            {
                return Fail($"That looks like a file path or '-'. Use --from-file \"{typed}\" to load the contents.");
            }

            value = typed;
            return true;
        }

        string? content;
        try
        {
            content = clipboard ? _readClipboard()
                : path == "-" ? Console.In.ReadToEnd()
                : File.ReadAllText(path!);
        }
        catch (Exception ex)
        {
            return Fail($"Could not read the {(clipboard ? "clipboard" : "file")}: {ex.Message}");
        }

        // Editors and pipes add a final newline that would break tokens and secrets.
        if (content != null && content.EndsWith('\n'))
        {
            content = content[..^(content.EndsWith("\r\n") ? 2 : 1)];
        }

        if (string.IsNullOrEmpty(content))
        {
            return Fail(clipboard ? "The clipboard has no text." : "No content to store.");
        }

        value = content;
        return true;
    }

    /// <summary>A note for the success message saying the value is a copy.</summary>
    public static string CopiedNote(string? path, bool clipboard) =>
        clipboard ? " Clipboard text was copied into the vault."
        : path == "-" ? " Piped input was copied into the vault."
        : path != null ? " File contents were copied into the vault; later edits to the file don't change the key."
        : string.Empty;

    private bool Fail(string message)
    {
        CliOutput.Fail(_console, $"[red]{Markup.Escape(message)}[/]");
        return false;
    }
}
