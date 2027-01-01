# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [1.10.0] - 2027-01-01

**Breaking changes** in this release: TOTP seeds are never displayed, SMTP mail is encrypted by default, the sync token is no longer sent over plain `http://`, and syncing with a token needs git 2.31 or later.

### Added
- `o config clear-sync-token` removes the stored git sync token.
- A privacy policy, [PRIVACY.md](https://github.com/chkrishna2001/openertool/blob/main/PRIVACY.md).

### Changed
- **Breaking:** SMTP mail is encrypted (STARTTLS) unless the server is `localhost`, `127.0.0.1` or `::1`, including for providers already set up without `--ssl`. A server without STARTTLS is now refused: run `o config set-provider smtp` again with `--no-ssl` to send in clear text. `--ssl` still works and also requires TLS for a local server.
- **Breaking:** the git sync token is no longer sent to a plain `http://` remote on another machine: `o sync push`, `pull` and `status` refuse while a token is stored. Use `https://` or SSH, or remove the token.
- **Breaking:** the sync token reaches `git` through environment variables, not its command line. Syncing with a stored token now needs git 2.31 or later.
- On macOS the portable-mode password and sync token are handed to `security` on stdin, not its command line.
- Calendar `.ics` files are written to a folder only you can read, and deleted by a later calendar run once older than a day. Files from earlier versions are left where they are.
- Microsoft Graph sign-in no longer asks for `User.Read`. Permission already granted stays until you revoke it at Microsoft.
- **Breaking:** `o` never displays a TOTP seed.
  - `o view` and `o <key> -v` refuse for `Totp` keys, in a terminal or not. `--force-print` no longer applies to them.
  - `o change-type` refuses to change a `Totp` key to another type, so a change to `Totp` cannot be undone.
  - A `Template` or `Rest` key that points at a `Totp` key with `{{key:name}}` now fails, and nothing is sent or copied. Before, it inserted the seed.

  `o <key>` and `-r` still give the 6-digit code, and `export`, `import`, `backup` and sync still carry the seed. **If you read seeds back with `o`** (to set up another device, or in a script), that no longer works: get the seed from the site that issued it. This covers `o`'s own commands only: code running as you can still decrypt the vault, and an older `o` sharing the vault still shows seeds.

### Fixed
- The `TOTP Error:` message for an unreadable stored seed no longer quotes a character of it.

## [1.9.0] - 2026-12-31

### Added
- `o change-type <key> <type>` changes a key's type and keeps its value, description, aliases, default params and elevated setting. A value that does not fit `Totp`, `JsonData` or `Rest` is refused. A key already named `change-type` is now run with `o -- change-type`.
- `Text` key type for plain text you want to read: like `Data`, but it prints in a terminal and `o list` shows its preview. Use `Data` for secrets and `Text` for everything else; existing keys stay `Data`. **Older versions of `o`** keep a `Text` key in the vault but list it as type `10` and cannot run it, so update every machine that shares the vault.

- A key can no longer be added under the name of an `o` command (`add`, `list`, `sync`, `config` and the rest, in any case): `o add` refuses it. Keys already saved under such a name are kept and run with `o -- <name>`; `view`, `update`, `change-type` and `delete` work on them as usual. `o import` keeps them and prints a warning.

### Changed
- **Breaking:** `o` won't print a secret to your terminal by accident. When stdout is a terminal, it now refuses (message on stderr, non-zero exit) to print: `o <key> -r` for `Data` and `JsonData` keys, and for `Template` keys that pull in a secret with `{{key:name}}`; and `o view` and `o <key> -v` for `Data`, `JsonData` and `Totp` keys. `o <key>` on a `JsonData` key still copies but no longer shows the JSON. Add `--force-print` to print anyway. Piped, redirected and `$(...)` output is unchanged, and so are TOTP codes and `Rest` keys (a token typed literally into a `Rest` key, or returned by a login request, is shown). This is not a security boundary: pipes, `tee`, redirects and `--force-print` still expose the value, and it does not protect against agents or scripts that capture output.

## [1.8.7] - 2026-12-30

### Fixed
- `Rest` keys no longer print secrets that are part of the URL. The printed line shows arguments filled in but `{{key:name}}` and `{{var}}` references as written, also with `-r`; the request is unchanged. This matters where the URL is the credential, such as Slack, Teams or Discord webhooks. **If you ran such a key with an earlier version**, the secret may be in terminal history, CI logs or agent transcripts; rotate it.
- When such a request cannot be sent, the `Rest Error:` line gives the kind of failure without .NET's message, which can contain the host or other parts of the URL.

## [1.8.6] - 2026-12-30

### Fixed
- Commands that only read, such as `o config show`, `o list` and `o sync status`, no longer create an empty vault or its folder when there is none. The vault is created by the first command that saves to it. This also means `o sync status` on a new machine reports "Pull needed" instead of a conflict with the empty vault.

## [1.8.5] - 2026-12-30

### Fixed
- Linux and macOS: when `HOME` points to a folder that does not exist, `o` no longer crashes at startup. A `HOME` that is not a full path, or cannot be created, is reported as an ordinary error.
- Linux and macOS: with a missing `HOME` and both `OPENER_HOME` and `OPENER_DATA_DIR` set, the machine key was created in `.opener/` under the folder `o` was run from, so a value added in one folder could not be read from another. It is now kept in `$HOME/.opener/`. **If this happened to you**, copy the `.machine_key` that decrypts your vault from that old folder's `.opener/` into `$HOME/.opener/`.

## [1.8.4] - 2026-12-29

### Changed
- **Breaking:** `o docs` opens the documentation website instead of generating a local HTML page. The `-o` / `--output` option is gone.

## [1.8.3] - 2026-12-29

### Changed
- New documentation site with a page for every key type and feature. The program itself is the same as 1.8.2.

## [1.8.2] - 2026-12-27

### Fixed
- Portable mode saves a password only after it has opened the vault, so a typo is no longer remembered. When the saved password stops working, `o` asks again in a terminal; elsewhere it says how to unlock, without a stack trace.
- Running with another `OPENER_HOME` (a sandbox, test or dev build) no longer overwrites or deletes the saved vault password or sync token. **If you set `OPENER_HOME` permanently**, you are asked for the password once, and need `o config set-sync-token` again for an HTTPS remote.
- `o config set-encryption portable` works on a vault pulled or copied from another machine: it asks for that vault's password instead of failing to read it.

## [1.8.1] - 2026-12-27

### Fixed
- `o config set-location` saves a relative path as a full path, so the vault no longer depends on the directory `o` is run from. A relative path saved earlier stays as it is: run `set-location` again with the full path.

## [1.8.0] - 2026-12-26

### Added
- A failed run ends with the names of the vault keys it read on stderr (`Keys used: ticket -> jira-token`), never their values.

### Changed
- **Breaking:** `Rest` URL arguments are percent-encoded in the path and query, so an argument can no longer add path segments, parameters or a fragment. Pass `owner` and `repo` as two placeholders, not as `owner/repo` in one, and do not encode values yourself. Stored aliases and default params are inserted as before.
- `Rest`: an argument used in the host part of a URL may not contain `/ \ ? # @`, and `.` or `..` are refused in the path.

## [1.7.0] - 2026-12-25

### Changed
- **Breaking:** a failed command exits non-zero and writes its error to stderr. Before, it exited 0 and printed the error to stdout, so `$(o key -r)` could capture it as the value. This covers missing keys, failed launches and clipboard copies, `Rest` error statuses, and `-s` searches that match nothing or (without a terminal) several keys. Warnings also go to stderr.

### Fixed
- The vault is no longer created in the current directory when the user data folder (`~/.local/share` on Linux) does not exist. If yours is missing keys, look for `Opener/opener.dat` under the folders you ran `o` from and copy it to `~/.local/share/Opener/`.
- The install scripts no longer call the rate-limited GitHub API, and they check the download against `SHA256SUMS`.
- A failed clipboard copy no longer reports that the value was copied.
- The "copied to clipboard" message is printed once instead of twice.

## [1.6.0] - 2026-12-24

### Added
- `o llms` prints a reference for AI agents and scripts: safe use, traps in non-interactive shells, and what each key type does when run. `o -h` points to it. The same `llms.txt` is published with the documentation site.

## [1.5.0] - 2026-12-24

### Added
- `Rest` keys take `{0}` and `<name>` arguments in headers and body when the request sets `"params": true`. Body values are escaped for JSON, XML or form-urlencoded content.

### Changed
- **Breaking:** an argument starting with `@` is passed through as typed; it is no longer read as a response file.
- `Rest` arguments are assigned once per request, so different `<name>`s in different steps of a chain take different positional arguments.

### Fixed
- `Rest`: an argument containing `=` (base64 padding, `q=1`) is no longer dropped when the key has no placeholder of that name.
- `Rest`: a resolved URL containing `[` no longer fails with a markup error.

## [1.4.1] - 2026-12-24

### Fixed
- Linux x64 and arm64 binaries are built on Ubuntu 22.04, so they need glibc 2.35 or newer (Ubuntu 22.04, Debian 12) instead of the newest runner's glibc.

## [1.4.0] - 2026-12-17

### Added
- `o add` and `o update` take `--from-file <path>` (`-` reads piped input) and `--from-clipboard`, for every key type, so large or multi-line values don't have to be typed on the command line. The contents are copied into the vault and one trailing newline is removed.

### Changed
- **Breaking:** for `JsonData`, `Rest`, `EmailTemplate` and `CalendarEvent`, a typed value is no longer read as a file path or `-`. Use `--from-file`; the old form now fails with that hint instead of storing the path.

## [1.3.0] - 2026-12-16

### Added
- `LocalPath` keys can store arguments after the path (`...\firefox.exe --remote-debugging-port 9339`), and take `{0}` / `<name>` placeholders with default params, so a script can run with its defaults or with passed values. Unfilled arguments are appended.

### Changed
- Short flags are no longer bundled (`-rc` must be written `-r -c`), so switches meant for the launched program, such as `-headless`, are passed through instead of being read as `-h`.

## [1.2.1] - 2026-12-15

### Changed
- `o sync status` now contacts the remote and says whether the vault is in sync, needs a push, needs a pull, or conflicts, shows when it last synced and the last sync error (a failed auto-sync used to be only a dim warning), and notes that auto-sync pushes but never pulls.

### Fixed
- The sync repo no longer applies git's `core.autocrlf` to the vault, which could alter its bytes on Windows. `o sync pull` also restores the vault file from git before copying it.

## [1.2.0] - 2026-11-24

### Added
- `Template` key type: text with `{0}` positional and `<name>` named placeholders (same aliases/default params as `WebPath`) plus `{{key:name}}` references, copied to the clipboard or printed with `-r`. Only an exact `{0}` is a placeholder; `{{0}}`, `{0:x}` and JSON/code braces stay literal. `Data`, `JsonData` and `Totp` stay untemplated.
- `{{key:name}}` in a `Rest` key's `url`, `headers` or `body` resolves to another stored key's raw value.

### Fixed
- Placeholder warnings (e.g. `No value provided for <name>`) were written to stdout, so `$(o key -r)` captured them along with the value. They now go to stderr.
- `Rest` keys inserted a `{{key:name}}` secret before resolving placeholders and extracted vars, so the secret's own text was rescanned: `{0}` took a CLI argument, `<x>` took a default, stray braces broke formatting, and `{{token}}` took an extracted value. `url`, `headers` and `body` are now resolved in one pass over the text as written, so every inserted value (arguments, referenced keys, extracted values) is final; in particular a response value containing `{{key:...}}` can never pull a vault key into the next request. In a `Rest` `url`, only an exact `{0}` is now a placeholder (`{{0}}` and `{0:x}` stay literal, `{{`/`}}` no longer collapse). `headers`/`body` still take `{{key:name}}`/`{{varName}}` but not `{0}`/`<name>`.
- A named placeholder value containing `$` substitution tokens was mangled (e.g. `pa$$word` became `pa$word`, `$0` re-inserted the `<name>` token); values are now inserted literally.

## [1.1.1] - 2026-07-15

### Fixed
- `LocalPath` keys run with `-e`/`--elevated` (or `Elevated: true`) silently fell back to a non-elevated launch whenever the elevated launch itself failed (UAC prompt canceled, `sudo` missing, etc.), instead of reporting the failure — so elevation could silently no-op with no indication anything went wrong.
- `.ps1` `LocalPath` keys never actually elevated (or ran) at all: Windows' `ShellExecuteEx` `"runas"` verb only applies to executables, and the registered default action for `.ps1` is opening it in a text editor (an anti-phishing measure), which has no `"runas"` verb — so ShellExecute-ing the path directly just performed that default action and silently dropped the elevation request. `.ps1` scripts are now launched through the resolved PowerShell executable (`pwsh.exe` if present on `PATH`, else the built-in `powershell.exe`) with `-File`, for both elevated and non-elevated runs; every other executable type (`.exe`, `.bat`, `.cmd`, ...) is unaffected and still uses the plain file-association path.
- The interactive key picker (`o` with no arguments) crashed with `Encountered unescaped ']' token` / `malformed markup tag` as soon as you typed anything into search. Spectre.Console's `SelectionPrompt` search-highlighting re-parses each choice's converted text as markup and mishandles the `Markup.Escape()`'d brackets that every entry's `[KeyType]` tag produced. Choice text no longer contains literal brackets at all, so there's nothing left for it to misparse.

## [1.1.0] - 2026-07-12

### Added
- Interactive picker (`o` with no arguments) — a searchable selection prompt over all stored keys, falling back to a static list on non-interactive consoles. Also usable as a quick launcher from Windows Run (Win+R).
- Two-factor code generation (`Totp` key type) — stores a base32 seed or `otpauth://` URI and computes the live RFC 6238 code, compatible with Google Authenticator/Authy.
- Git-based encrypted vault sync: `o sync push/pull/status`, plus `o config set-sync-remote`, `set-sync-token`, `enable-auto-sync`, and `disable-auto-sync`. Pushes/pulls the already-encrypted vault through a git remote instead of a cloud-storage client. SSH remotes use the existing SSH agent; HTTPS remotes use a token stored in a separate OS-keychain slot from the vault's own unlock password. Auto-sync (opt-in) fires a background push after `add`/`update`/`delete`/`import` without failing the triggering command.
- REST request chaining — a `Rest` key's value can be `{ "steps": [...] }`, where each step can `extract` values from its JSON response (dot-path, e.g. `"data.token"` or `"items[0].id"`) for later steps to reference as `{{varName}}` in their `url`, `headers`, or `body`. Enables login-then-call flows (authenticate, capture a token, use it in the next request). A non-final step failing aborts the chain.
- `Headers` support for `Rest` keys (previously documented but never actually implemented).
- `-y`/`--yes` flag on `o config set-encryption` to skip the confirmation prompt, for scripting.
- MIT `LICENSE`.

### Changed
- Portable-mode credential storage on Linux/macOS now uses the real OS keychain (`secret-tool`/libsecret on Linux, Keychain via `security` on macOS) when available, falling back to an encrypted file (previously plaintext) otherwise.
- `RestData`, `EmailTemplateData`, and `CalendarEventData` JSON parsing is now case-insensitive and camelCase, matching the documented examples for all three (see Fixed).
- README and the generated `o docs` page substantially expanded: interactive picker, TOTP, git sync, and REST chaining sections added; `EmailTemplate`/`CalendarEvent` (previously undocumented despite being fully implemented) and the `config set-url-aliases`/`set-default-params`/`clear-*` editing commands are now documented; the Commands Reference table now lists all real commands instead of a small subset.
- Removed documentation and runtime-message references to a `cloud` command that never existed in the code; replaced with accurate guidance pointing at git-based sync and local storage.

### Fixed
- `EmailTemplate`/`CalendarEvent` keys added using the documented JSON schema silently failed to bind any fields (e.g. `"Provider":"smtp"` was ignored, routing to the wrong provider with no error) due to a case-sensitivity mismatch between the documented PascalCase examples and the deserializer's camelCase-only matching.
- `Rest` keys had the same case-sensitivity bug — the documented lowercase JSON shape (`"url"`, `"method"`) never actually parsed.
- `tests/integration_test.sh` was broken by the credential-storage change above (it seeded a now-encrypted credential file with plaintext); both integration test scripts now drive setup through the actual CLI and cover today's new features.
- `SystemProcessRunner.CommandExists` used `which`, which isn't available on plain Windows; it now uses `where` there.
- External process calls (`secret-tool`, `security`, `git`) had no timeout, so a keychain/credential-store CLI blocking on an interactive authorization prompt in a headless environment (e.g. a CI runner) could hang the whole process forever — this is what caused the `integration_test.ps1` CI job to appear stuck on `config set-encryption portable` on macOS. `IProcessRunner.Run` now bounds every call (20s default) and kills the process on timeout instead of blocking indefinitely; every existing call site already had fallback/error handling in place to absorb the resulting failure cleanly. Also fixed a related sequential-stream-read deadlock risk by reading stdout/stderr concurrently instead of one after the other.
- `SecretToolCredentialService`/`MacKeychainCredentialService.GetPassword()` gave up and returned `null` whenever the OS keychain cleanly reported "not found," without ever checking the encrypted file fallback — only an actual exception triggered the fallback lookup. This made the portable-mode password permanently unretrievable whenever `SetPassword` itself had to fall back to the file store (e.g. keychain access denied in a headless CI environment): every later command would fail with "Portable mode requires a password," even immediately after a successful-looking migration. Both now fall back to the file store on any non-success outcome, not just exceptions. Found via the CI hang above — fixing the timeout let execution reach far enough to expose this second, previously-hidden bug.

### Security
- Removed a committed encrypted backup file (`backup.dat`) from the repository and added `*.dat` to `.gitignore`.
- Portable-mode credential fallback file is now encrypted (AES-256-GCM, machine-derived key) instead of plaintext.

## [1.0.10] - 2026-07-11

### Added
- Standalone native AOT compilation for multiple platform/architecture combinations: Windows (`win-x64`, `win-arm64`), Linux (`linux-x64`, `linux-arm64`), and macOS (`osx-x64`, `osx-arm64`), published as GitHub Release assets.
- Automated installation scripts hosted on GitHub Pages: `install.ps1` for Windows, and `install.sh` for macOS/Linux.
- Updated documentation pages and README with guidance for script-based and manual release installations.

## [1.0.9] - 2026-07-06

### Added
- View raw details command (`o view <key>`) and global option (`-v` / `--view`) to print the key's metadata (type, description, aliases, default params, and raw/JSON value) directly to the console instead of executing it.
- Built-in dynamic HTML documentation app (`o docs` command) which compiles a modern, responsive, offline-first dashboard in the user's browser, including an interactive **JSON Key Builder** to easily generate `EmailTemplate`, `Rest`, and `CalendarEvent` configurations.
- Documentation output option (`-o` / `--output` in `o docs`) to export the compiled HTML documentation to a custom path (e.g. `index.html`).
- Automation workflow (`.github/workflows/deploy-docs.yml`) to automatically compile and deploy the HTML documentation to GitHub Pages on pushes to `main` or release tags (`v*`).

### Changed
- Updated Microsoft Graph device code flow and token refresh scopes to request explicit delegated permissions (`offline_access`, `Mail.Send`, `Calendars.ReadWrite`, `User.Read`) dynamically, fixing standard `Forbidden` errors when sending mail or scheduling events with public client IDs.

## [1.0.8] - 2026-06-28

### Added
- Email templating (`EmailTemplate` key type) to compose and send emails via the system client, SMTP, or Microsoft Graph API.
- Dynamic attachment support for email templates, allowing attachment file paths to be formatted using CLI placeholders (e.g. `reports/{0}_report.pdf`).
- Calendar event templating (`CalendarEvent` key type) to create calendar invites with subject, body, duration, and relative time expressions.
- File-based and stdin-based value loading for JSON-based keys (`JsonData`, `Rest`, `EmailTemplate`, `CalendarEvent`), enabling adding/updating via `.json` files or pipes (`stdin`) without shell quote escaping.
- Elevated execution flag for local paths and scripts (`LocalPath` key type) to automatically prompt for admin or run via `sudo`.

### Changed
- Improved JSON deserialization robustness with a new JSON normalization state machine that automatically translates single-quoted JSON input to standard double-quoted JSON, preventing PowerShell quoting issues.
- Optimized and simplified `Program.cs` application bootstrap logic.

## [1.0.7] - 2026-06-11

### Changed
- Bumped the package version in preparation for the next NuGet release.

## [1.0.6] - 2026-05-10

### Changed
- Simplified global URL alias configuration to support direct pair syntax, such as `o config set-url-aliases env d=-dev u=-uat p=`.
- Simplified global default parameter configuration to support direct syntax, such as `o config set-default-params user kchirravuri`.
- Added `--file` support to bulk-load global aliases and defaults without shell JSON quoting.
- Updated command help to document the simplified alias/default configuration flow.

### Fixed
- Avoided PowerShell JSON quoting issues for common alias/default configuration workflows.

## [1.0.5] - 2026-05-10

### Added
- Added global URL alias and default parameter configuration commands.
- Expanded command help across the CLI with practical examples and JSON format guidance.

### Fixed
- Made integration tests invoke the locally installed tool by explicit path instead of relying on PATH updates.
- Fixed NuGet publish to resolve package files before pushing on Windows runners.

## [1.0.4] - 2026-05-10

### Fixed
- Relaxed framework runtime requirements so .NET 10 packages run on installed patch versions such as 10.0.6 instead of requiring the build machine patch version.
- Scoped runtime framework versions per target framework so .NET 8 packages request .NET 8 and .NET 10 packages request .NET 10.
- Ensured tag-based publish builds apply the tag version before packing, so the installed tool version matches the NuGet package version.

### Changed
- Simplified release packaging so NuGet packages are created only during tag-based publish runs.

## [1.0.3] - 2026-05-10

### Added
- Named placeholder URL templates for `WebPath` and `Rest` keys, including alias and default parameter support.
- Multi-target support for .NET 8.0 and .NET 10.0.
- AOT-safe JSON parsing for CLI configuration options.

### Changed
- **Important Finding**: Direct file I/O to OneDrive Files On-Demand fails across all .NET applications due to Windows virtual filesystem layer. This is not a bug in Opener but a platform limitation.
- Removed ineffective retry logic and fallback mechanisms that attempted to work around OneDrive access issues.
- Simplified error messages with guidance to use Microsoft Graph API for reliable OneDrive access.
- Release packaging now extracts changelog content and embeds it into NuGet package metadata as release notes.
- CI/CD now validates both supported .NET target frameworks and includes AOT publishing checks.

### To Be Added
- Microsoft Graph API integration for reliable cross-platform OneDrive support.
- Google Drive support via Google Drive API.
- Cloud sync configuration management.

## [1.0.2] - 2026-05-08

### Changed
- Added resilient storage handling for company OneDrive and other inaccessible cloud-synced paths.
- Switched NuGet publishing to a tag-driven release flow with changelog-based release notes.
- Added GitHub Release generation from the matching changelog section.

## [1.0.1] - 2026-02-03

### Added
- **Initial Release** of Opener Tool (`o`).
- Secure CLI-based key-value store.
- **Auto-Initialization**: Storage is now created automatically on first use.
- **Docker Integration Tests**: Added pipeline validation using Docker.
- **Cross-Platform Support**: Partial support for Linux via `portable` mode.
- **Key Types Supported**:
    - `WebPath`: Open URLs with placeholder support.
    - `LocalPath`: Run files and scripts.
    - `Data`: Copy secrets to clipboard.
    - `JsonData`: Store and format JSON.
    - `Rest`: Execute simple REST API calls.
- **TUI**: Rich interactive list using Spectre.Console.
- **Encrypted Storage**:
    - **Local Mode**: Zero-config Windows DPAPI encryption.
    - **Portable Mode**: AES-256 password-based encryption for OneDrive/Sync support.
- **Commands**: `add`, `update`, `delete`, `list`, `config`, `export`, `import`.
- **Global Tool**: Installable via `dotnet tool install -g`.

### Fixed
- Fixed `NullReferenceException` in command binding.
- Hardened null-safety in many core services.
- Added `--password` flags to `config set-encryption`, `export`, and `import` for automation.
