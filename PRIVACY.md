# Privacy policy

Effective 1 January 2027. This covers Opener (the `o` command) in all its released versions.

## In short

Opener runs on your computer. Its authors run no server for it, collect nothing and receive nothing from it. It has no account, telemetry, analytics, crash reporting or update check. It sends data over the network only for the features listed below, to services you choose.

## What is stored, and where

**The vault** holds everything you save: key names, values, types, descriptions, per-key URL aliases and defaults, and any email or calendar provider settings (SMTP server, username and password; Microsoft Graph client details and tokens). The whole file is encrypted.

Default location of `opener.dat` (you can move it):

- Windows: `%LOCALAPPDATA%\Opener`
- Linux: `~/.local/share/Opener`
- macOS: `~/Library/Application Support/Opener`

**How it is encrypted:**

- Local mode (default) on Windows: Windows Data Protection (DPAPI) for your user account.
- Local mode on Linux and macOS: AES-256-GCM, with a random key kept in `~/.opener/.machine_key`.
- Portable mode: AES-256-GCM, with a key derived from your password (PBKDF2-SHA256, 100,000 iterations).

In local mode, a program running as you can decrypt the vault. On Linux and macOS, so can anyone who has both the key file and the vault.

**Saved secrets.** The portable-mode password and a git sync token are kept in Windows Credential Manager, the macOS Keychain or the Linux Secret Service. If the macOS or Linux store cannot be used, they go into an encrypted file in `~/.opener`, with its key beside it.

**Files that are not encrypted:**

- `~/.opener/config.json`: encryption mode, vault location, git remote address, auto-sync setting, and global URL aliases and default values.
- `~/.opener/sync-repo.state`: times, result and last error of git sync.
- Calendar events made with the default (system) provider are written as `.ics` files in your temporary folder, including subject, text and invitees. From 1.10.0 they go in a folder only you can read, and running a calendar event deletes those older than a day. Files from earlier versions are not deleted.

**Copies of the vault.** `o backup`, a change of encryption mode and `o sync pull` save copies in a `.backup` folder next to the vault. `o export` writes an encrypted copy where you tell it to. Git sync keeps a copy and its history in `~/.opener/sync-repo`.

**Clipboard and screen.** Opener copies values to the clipboard and does not clear it. Your system may keep a clipboard history or sync it between devices. On Linux, the value passes through a short-lived temporary file on the way. What Opener prints can be recorded by your terminal, logs or whatever program ran `o`, and what you type as arguments can be kept in your shell history.

## What can leave your computer, and when

Only when you run the matching feature:

- **Rest keys:** the HTTP request you saved, with its URL, headers and body, including any stored values it refers to, goes to that address (and wherever it redirects).
- **Opening links and running programs:** your browser or the program receives the URL or arguments, including what you filled in.
- **Email:**
  - default: the recipients, subject and text are handed to your mail program;
  - SMTP: your SMTP username, password, the message and any attachment go to the server you configured. From 1.10.0 this is encrypted unless the server is on your computer or you set it up with `--no-ssl`; earlier versions encrypt only with `--ssl`;
  - Microsoft Graph: the message and any attachment go to Microsoft, which also saves it in Sent Items.
- **Calendar events:** the default provider opens an `.ics` file in your calendar program. Microsoft Graph sends the event, including invitees, to Microsoft, which may send them invitations.
- **Microsoft Graph sign-in:** setting it up or using it exchanges your client ID and secret or sign-in tokens with Microsoft. It asks for permission to send mail, read and write calendars; versions before 1.10.0 also ask to read your profile. Unless you give your own client ID, the sign-in uses Microsoft's Azure CLI application ID.
- **Git sync:** off until you set a remote. `o sync push`, `pull` and `status` contact it, and with auto-sync on, changing keys pushes. The remote receives the encrypted vault, the time of each push and a fixed placeholder author name (not yours). A token you saved is sent to an `https://` remote, or to an `http://` remote on your computer; versions before 1.10.0 send it to any `http://` remote. Opener uses your installed `git`, so your git settings apply.
- **`o docs`:** opens the documentation website, hosted on GitHub Pages. Versions 1.8.3 and earlier instead wrote a local page that loads fonts from Google Fonts.

Those services handle what they receive under their own privacy policies. So do GitHub, NuGet, Homebrew, Scoop and winget when you download or update Opener; some of them show us public download counts.

## Deleting your data

1. Remove saved secrets: run `o config clear-password` and, from 1.10.0, `o config clear-sync-token`. In earlier versions, delete the sync token entry starting `OpenerTool_git-sync` in Windows Credential Manager, or `opener-git-sync` in the macOS Keychain or Linux Secret Service.
2. Delete the vault folder listed above, or your custom vault file and the `.backup` folder beside it.
3. Delete the `.opener` folder in your home folder (or in `OPENER_HOME` if you set it). If you installed with the Windows install script, the program is in that folder too.
4. Delete exported files, `.ics` files in your temporary folder and any git sync remote you created. A deleted key can still be in older backups and in git history.

For mail, calendar events and permissions already given to Microsoft or another service, delete or revoke them there. Uninstalling Opener does not delete your data.

## Questions and changes

Ask at [GitHub issues](https://github.com/chkrishna2001/openertool/issues). Issues are public, so do not include secrets. Changes to this policy appear in this file, and its history is in the repository.
