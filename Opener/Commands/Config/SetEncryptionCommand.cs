using System;
using System.CommandLine;
using System.IO;
using Opener.Services;
using Spectre.Console;

namespace Opener.Commands.Config;

public class SetEncryptionCommand : Command
{
    public SetEncryptionCommand(IConfigService configService, ICredentialService credentialService, IStorageService storageService, IAnsiConsole? console = null)
        : base("set-encryption", "Switch between local machine encryption and portable password encryption.\n\n" +
                                 "Examples:\n" +
                                 "  o config set-encryption local\n" +
                                 "  o config set-encryption portable --password my-secret\n" +
                                 "  o config set-encryption portable --password my-secret -y   # skip confirmation, e.g. for scripting")
    {
        var _console = console ?? AnsiConsole.Console;

        var modeArg = new Argument<string>("mode", "Encryption mode: local or portable.");
        var setEncPassOpt = new Option<string>(new[] { "-p", "--password" }, "Portable-mode password. Omit it to be prompted interactively.");
        var confirmOpt = new Option<bool>(new[] { "-y", "--yes" }, "Skip confirmation prompt.");

        AddArgument(modeArg);
        AddOption(setEncPassOpt);
        AddOption(confirmOpt);

        this.SetHandler((string mode, string? passInput, bool skipConfirm) =>
        {
            mode = mode.ToLower();
            if (mode != "local" && mode != "portable") 
            {
                CliOutput.Fail(_console, "[red]Invalid mode. Use 'local' or 'portable'.[/]");
                return;
            }

            var conf = configService.GetConfig();
            if (conf.EncryptionMode == mode)
            {
                _console.MarkupLine($"[yellow]Already in {mode} mode.[/]");
                return;
            }

            // AUTO-BACKUP BEFORE MIGRATION
            try
            {
                var backupPath = Path.Combine(Path.GetDirectoryName(configService.GetDataFilePath()) ?? "." , ".backup");
                Directory.CreateDirectory(backupPath);
                var backupFile = Path.Combine(backupPath, $"opener_backup_{DateTime.Now:yyyyMMdd_HHmmss}.dat");
                if (File.Exists(configService.GetDataFilePath()))
                {
                    File.Copy(configService.GetDataFilePath(), backupFile, true);
                    _console.MarkupLine($"[dim]Auto-backup created: {backupFile}[/]");
                }
            }
            catch (Exception backupEx)
            {
                CliOutput.Warn(_console, $"[yellow]Warning: Could not create backup: {backupEx.Message}[/]");
            }
            
            if (!skipConfirm && !_console.Confirm($"Switch from {(configService.IsPortableMode() ? "portable" : "local")} to {mode} encryption mode? Keys will be re-encrypted.", false))
            {
                _console.MarkupLine("[yellow]Cancelled.[/]");
                return;
            }
            
            // MIGRATION LOGIC
            // 1. Decrypt current keys using CURRENT service
            System.Collections.Generic.List<Opener.Models.OKey> currentKeys;
            try
            {
                currentKeys = storageService.GetKeys();
            }
            catch (Exception) when (mode == "portable")
            {
                // A vault pulled or copied from another machine is already password-encrypted,
                // so the local key cannot read it. If the password opens it, only the mode changes.
                var existing = !string.IsNullOrEmpty(passInput)
                    ? passInput
                    : _console.Prompt(new TextPrompt<string>("This vault is already password-protected. Vault password:").Secret());
                try
                {
                    var keys = new StorageService(configService, new PortableEncryptionService(existing)).GetKeys();
                    credentialService.SetPassword(existing);
                    conf.EncryptionMode = mode;
                    configService.SaveConfig(conf);
                    _console.MarkupLine($"[green]Switched to portable mode. {keys.Count} keys unlocked.[/]");
                }
                catch (Exception ex)
                {
                    CliOutput.Fail(_console, $"[red]Could not open the vault, nothing changed:[/] {Markup.Escape(ex.Message)}");
                }
                return;
            }
            
            // 2. Prepare NEW configuration
            if (mode == "portable")
            {
                string pass = passInput ?? string.Empty;
                if (string.IsNullOrEmpty(pass))
                {
                    pass = _console.Prompt(new TextPrompt<string>("Set Portable Password:").Secret());
                    var confirm = _console.Prompt(new TextPrompt<string>("Confirm Password:").Secret());
                    if (pass != confirm) 
                    {
                        CliOutput.Fail(_console, "[red]Passwords do not match.[/]");
                        return;
                    }
                }
                credentialService.SetPassword(pass);
            }
            else // switching to local
            {
                credentialService.ClearPassword();
            }

            // 3. Save config
            conf.EncryptionMode = mode;
            configService.SaveConfig(conf);

            // 4. Re-initialize services with NEW config to save keys
            try 
            {
                var newEncryptor = EncryptionServiceFactory.Create(configService, credentialService);
                var newStorage = new StorageService(configService, newEncryptor);
                newStorage.SaveKeys(currentKeys);
                _console.MarkupLine($"[green]Switched to {mode} mode and re-encrypted {currentKeys.Count} keys.[/]");
                if (mode == "portable")
                {
                    CliOutput.Warn(_console, "[yellow]Save this password somewhere outside the vault. Without it the vault cannot be opened on another machine or after a reinstall.[/]");
                }
            }
            catch (Exception ex)
            {
                CliOutput.Fail(_console, $"[red]Migration failed:[/] {Markup.Escape(ex.Message)}");
            }
        }, modeArg, setEncPassOpt, confirmOpt);
    }
}
