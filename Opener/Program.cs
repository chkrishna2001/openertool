using System;
using System.CommandLine.Builder;
using System.CommandLine.Parsing;
using System.Threading.Tasks;
using Opener.Commands;
using Opener.Services;
using Spectre.Console;

namespace Opener;

class Program
{
    // Prompts go to stderr so `$(o key -r)` captures only the value.
    private static string? AskPassword(string prompt)
    {
        if (Console.IsInputRedirected) return null;

        var console = AnsiConsole.Create(new AnsiConsoleSettings { Out = new AnsiConsoleOutput(Console.Error) });
        return console.Prompt(new TextPrompt<string>(Markup.Escape(prompt)).Secret().AllowEmpty());
    }

    static async Task<int> Main(string[] args)
    {
        CliOutput.UseStandardError();

        // The reference needs no vault, so it must not depend on one (portable mode prompts).
        if (args is [LlmsCommand.CommandName])
        {
            Console.Out.Write(LlmsCommand.Read());
            return 0;
        }

        // 1. Setup Services
        ConfigService configService;
        ICredentialService credentialService;
        IEncryptionService encryptionService;
        try
        {
            configService = new ConfigService();

            // Only Windows supported for Credential Manager currently, fallback to File on Linux
            credentialService = CredentialServiceFactory.Create();

            encryptionService = configService.IsPortableMode()
                ? new UnlockingEncryptionService(credentialService, AskPassword)
                : EncryptionServiceFactory.Create(configService, credentialService);
        }
        catch (Exception ex)
        {
            // No home directory, or one that cannot be created: nothing below can run.
            CliOutput.Fail(AnsiConsole.Console, $"[red]{Markup.Escape(ex.Message)}[/]");
            return 1;
        }

        var storageService = new StorageService(configService, encryptionService);
        var graphAuthService = new GraphAuthService(storageService);
        var emailService = new EmailService(storageService, graphAuthService);
        var calendarService = new CalendarService(storageService, graphAuthService);
        IHttpRequestSender httpRequestSender = new SystemHttpRequestSender();
        var actionService = new ActionService(configService, storageService, emailService, calendarService, httpRequestSender);
        IGitSyncService gitSyncService = new GitSyncService(configService);

        // 1.5 Auto-initialize storage
        try 
        {
            storageService.Initialize();
        }
        catch (Exception ex)
        {
            // Log the initialization warning but don't crash
            // This allows users to run 'config set-location' to fix a broken storage path
            CliOutput.Warn(AnsiConsole.Console, $"[yellow]Warning:[/] Storage initialization failed: {Markup.Escape(ex.Message)}");
            CliOutput.Warn(AnsiConsole.Console, "[yellow]Use 'opener config set-location <path>' to change storage location if needed.[/]");
        }

        // 2. Build Root Command and Run
        var rootCommand = new OpenerRootCommand(
            configService,
            storageService,
            actionService,
            credentialService,
            graphAuthService,
            gitSyncService
        );

        var exitCode = await new CommandLineBuilder(rootCommand)
            .UseDefaults()
            // A locked vault or an unreadable file is a message to the user, not a crash report.
            .UseExceptionHandler((ex, context) =>
            {
                CliOutput.Fail(AnsiConsole.Console, $"[red]{Markup.Escape(ex.Message)}[/]");
                context.ExitCode = 1;
            })
            .UseLiteralAtArguments()
            // Without this, a switch meant for the launched program is split into our own
            // flags: -headless reads as -h ..., -ev as -e -v.
            .EnablePosixBundling(false)
            .Build()
            .InvokeAsync(args);

        // Give any auto-sync triggered by this command a bounded chance to finish
        // before this short-lived process exits.
        await AutoSyncCoordinator.WaitForPendingAsync(TimeSpan.FromSeconds(5));

        return exitCode != 0 ? exitCode : CliOutput.Failed ? 1 : 0;
    }
}
