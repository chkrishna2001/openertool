# Project State

Last updated 2027-01-01 by "macOS Keychain CI check"

## Purpose & shape
- `o` (Opener): a cross-platform CLI key vault that also acts on what it stores (open URLs, run local paths, copy secrets, call REST APIs, send email, create calendar events, generate TOTP codes, fill text templates).
- C# / .NET (`net8.0;net10.0`), Native AOT publish (`PublishAot`), Spectre.Console UI, System.CommandLine. Also shipped as a NuGet global tool.
- Build/test: `dotnet test Opener.Tests/Opener.Tests.csproj`. Integration: `tests/integration_test.{sh,ps1}` (sandboxed via `OPENER_HOME` / `OPENER_DATA_DIR`).
- Release: `.github/workflows/publish.yml` (tests, AOT binaries, NuGet); `aot-validation.yml`; `deploy-docs.yml`. Installers in `scripts/`.
- Docs site: Astro Starlight in `site/` (`npm ci`, `npm run build`, `npm run preview`; base `/openertool/`). The build copies `scripts/install.*` and `llms.txt` into the site root and fails on a broken internal link.

## Done
- Full docs site written and checked against 1.8.2 in a sandbox (live at https://chkrishna2001.github.io/openertool/). `publish.yml` ignores `site/**`.
- `llms.txt` (repo root) is the agent reference: embedded in the binary (`o llms`, pointed to by `o -h`) and copied to the docs site by the `site/` build.
- Encrypted vault: local mode (DPAPI / machine key) and portable mode (AES-256-GCM + password, OS keychain with encrypted-file fallback).
- No command creates `opener.dat` or its folder until something is saved (from 1.8.6; earlier versions create both on every run).
- Key types: WebPath, LocalPath (incl. elevated, `.ps1` via PowerShell, stored arguments, passed args appended), Data, Text (plain text, on main only), JsonData, Rest (headers, multi-step chains with `extract`), EmailTemplate, CalendarEvent, Totp, Template.
- Placeholders (`UrlTemplateResolver`): `{0}` positional and `<name>` named with global/per-key URL aliases and default params; used by WebPath, LocalPath, Rest url, EmailTemplate, CalendarEvent, Template.
- `{{key:name}}` references to another stored key in Rest (url/headers/body) and Template.
- Rest url/headers/body resolve in one pass (`UrlTemplateResolver.ResolveSinglePass` via `ActionService.ResolveRestText`): args, `<name>` values, key references and extracted vars are inserted once and never rescanned.
- A Rest run prints the URL template with only CLI args filled (`{{key:}}` / `{{var}}` as written); if the URL or Content-Type holds references, send errors are replaced by a safe description (from 1.8.7; issue #1).
- A failed run prints `Keys used: <key> -> <referenced>` (names only) on stderr. Scripts that call `o` again are not traced, by choice until someone asks.
- Terminal guard (from 1.9.0): when stdout is a terminal, secrets are not printed without `--force-print` (`Services/TerminalGuard.cs`; CHANGELOG 1.9.0 has the exact list).
- `o change-type <key> <type>` (on main only) converts in place; validates Totp, JsonData and Rest.
- `add` / `update` take the value from `--from-file <path|->` or `--from-clipboard` (`Commands/ValueSource.cs`).
- Interactive picker (`o` with no args), backups, `o docs` (opens the docs site).
- Git-based encrypted vault sync (`o sync push|pull|status`) with opt-in auto-sync (push only). `o sync status` fetches the remote and reports in sync / push needed / pull needed / conflict / unreachable, last synced time and last error.
- Product video source in `docs/video/` (scene, capture and render scripts, recorded runs); `opener.mp4` is rendered locally, not committed or published. `docs/video/opener-short.mp4` is a local 30 s cut (open, copy, run, call, with crossfades), rendered from a scratch copy whose Jira scene shows `o jira PROJ-123` opening a browser instead of `-r`; that scene edit is not in the repo. The cut is committed as `assets/opener-30s.mp4` and `.gif` (the README top image; `assets/demo.gif` stays for the Terminal Trove link). The posted full video and its source are unchanged.
- Demo GIFs rendered from real `o` output by `assets/demo/render.mjs` (headline `assets/demo.gif` + one clip per feature; how to re-render in `assets/demo/README.md`).
- TOTP seeds are never displayed (on main, unreleased, 1.10.0): `view` / `-v` refuse, no `change-type` away from `Totp`, no `{{key:}}` to a `Totp` key (`Template`, `Rest`).
- Command names are reserved as key names (`CommandHelpers.IsReservedName`, read from the registered root commands): `add` refuses them, `import` warns; old ones run with `o -- <name>`. `sync pull` replaces the vault file and does not warn.

## In progress
- Secret-handling fixes (SMTP encrypted by default with `--no-ssl` opt-out, sync token never over non-local `http://` and passed to git in `GIT_CONFIG_*` env vars, `clear-sync-token`, `.ics` cleanup, no `User.Read`, macOS `security -i`): on origin/main as part of unreleased 1.10.0. **The macOS Keychain change (`2755002`) has never run on macOS.** `tests/macos_keychain_check.sh` now proves it on the Intel macOS jobs, but that commit is local only and the script has never run anywhere (`bash -n` only). After the push, read the "Check the macOS Keychain" steps in both workflows; if the product is at fault, revert `2755002` alone.
- 1.10.0 (breaking: TOTP seeds, above) is on origin/main (`227caac`), not tagged or released; whether it ships before the Show HN is the user's call. `<Version>` and `llms.txt` already say 1.10.0 and the 1.9 docs are saved. Do not run `deploy-docs.yml` from a main that holds it before the release: the site would show 1.10 docs.
- Open question for the user: should `add` / `update` / `import` over a `Totp` key change? Today `add` refuses an existing name, `update` replaces the seed (type stays), `import` replaces value and type; none shows the old seed.
- Security wording reordered (protection first, limit once) in README, site pages, `llms.txt` and the Show HN points; pushed, waiting on the user to read it before the Show HN on 2027-01-05. A push does not publish the docs site (run `gh workflow run deploy-docs.yml --ref main` after it). `docs/posts/devto.md` and `medium.md` still say "masked" (left as records of published posts).
- Terminal Trove listing (https://terminaltrove.com/submit/): form filled in the user's Firefox (saved in that browser), not submitted; preview images are `assets/demo.png` and `assets/demo.gif` (raw.githubusercontent links, rendered from real `o` output on a sandbox vault). Left: the user ticks the criteria checkbox and submits.
- Launch posts: dev.to published 2026-12-25 (https://dev.to/chkrishna2001/o-jira-proj-123-one-command-for-every-link-script-snippet-and-api-you-use-daily-4jpa, article id 5364908; `docs/posts/devto.md` is its source). Medium published 2026-12-25 (https://medium.com/@chkrishna2001/the-small-search-you-do-all-day-68efe4f98e73; source `docs/posts/medium.md`, header image `assets/hero.png`). FoxKit synthetic typing cannot drive Medium's editor or topic box, so later edits there are by hand.

- Launch pack (from `opener-launch-pack.md`): done are README first screen, issue templates, repo description and topics, Discussions on, Homebrew (`Formula/`) and Scoop (`bucket/`) from this repo. winget PR https://github.com/microsoft/winget-pkgs/pull/518553 (opened 2026-12-27 for 1.8.2): CLA signed, validation passed, labelled Needs-Author-Feedback: moderator asked for `PrivacyUrl` (policy 1.5.1) on 2027-01-01. Answered the same day: `PRIVACY.md` pushed, `PrivacyUrl` added to the PR branch (`576ec6c`), reply posted; label is now Needs-Attention, waiting on the moderator. `winget install --manifest` not run locally; add the winget command to the README once merged. Waiting on the user: pinned discussion, macOS test on the 2019 Mac, the posts (`docs/posts/launch-posts.md`, suggested 5-7 January 2027).
## Remaining
- Sync conflict is a dead end: after both sides change, `o sync push` and `o sync pull` both fail, although `sync status` says either works. Workaround is in the site's sync page (export, delete `~/.opener/sync-repo`, pull, import, push).
- `Rest` output is wrapped at 80 columns when piped, which breaks long JSON strings; `-r` prints no bare body.
- `{{key:}}` values are not JSON-escaped in bodies, so a password with `"` or `\` must be stored escaped.
- CalendarEvent start times it cannot read become a wrong time silently (`in 2 hours` -> 02:00 today, `tomorrow at 3` -> 03:00).
- `o delete` without `-y` still fails with a raw exception when there is no terminal.
- A locked vault prints its error twice (an `Error: Error loading keys: ...` line, then the message again); seen on 1.8.2 with `o <key> -r`.
- Template and WebPath still resolve in two passes (`{0}` then `<name>`), so a CLI arg containing `<x>` text gets rescanned; Template should move to `ResolveSinglePass`.
- WebPath, Template, EmailTemplate and CalendarEvent still read any arg containing `=` as name=value (fixed for Rest only; per-field email resolution needs shared assignment first).
- NuGet push warns "Readme missing": add `PackageReadmeFile` to `Opener.csproj`.

## Last session

- Added the macOS Keychain CI check (script plus a step in `publish.yml` integration tests and `aot-validation.yml`), committed locally, not pushed. Verified: `bash -n` only; no macOS run, and no dry run with stand-in tools (blocked by the permission check).

## Next task
- Switch `ActionService.ResolveTemplate` to `UrlTemplateResolver.ResolveSinglePass` (placeholders on, `{{key:}}` only); done when a test shows a Template CLI arg containing `<x>` / `{{key:x}}` stays literal and existing Template tests pass.

## Decisions & gotchas
- Tests passing on macOS say nothing about the Keychain (silent file fallback); only `tests/macos_keychain_check.sh` does. It first breaks `security` on purpose to show the fallback-file checks can fail, and uses a temporary unlocked keychain, so locked keychains and GUI prompts are not covered.
- `PRIVACY.md` is linked from the winget manifest (`PrivacyUrl`, on `main`): keep the path, and update it when what is stored or sent changes. No email address in it; contact is GitHub issues. `update-packages.sh` only rewrites version and hashes, so the manifest line survives releases.
- Security wording (user decision): lead with the protection, then the limit once: "not a sandbox against code running as you; neither are `.env` files or shell history". Never say "masked list": only `Data`, `JsonData` and `Totp` are hidden. Linux/macOS local mode keeps the key in the home folder, so do not claim a home backup is protected. TOTP is a convenience; banking and primary accounts stay in an authenticator app.
- TOTP wording: "`o` never displays a TOTP seed", never that the seed cannot be read (code running as the user can decrypt the vault). Enforce it for references in `LookupKeyReference`, the one place a reference becomes a value.
- The terminal guard is for accidents, never a security boundary: say "won't print a secret to your terminal by accident" and that pipes, `tee`, redirects, `--force-print` and capturing agents still get the value. No environment override or short alias (user decision).
- Guarded as secret: `Data`, `JsonData`, `Totp` seed. `Text` is the unguarded twin of `Data`. `Rest` is not guarded at all (user decision: a literal token in it is the user's mistake). Still printed in a terminal: inline secrets in other types, `o list` previews, resolved values in email/calendar run messages and launch errors.
- Never print a resolved Rest URL or, for a request holding stored values, an exception's text: build display text from the template, not by searching the result for secrets. Response bodies and stored URL aliases/defaults are printed as they are.
- Report errors with `CliOutput.Fail` (stderr, sets the exit code), warnings with `CliOutput.Warn`; never `MarkupLine` an error.
- Get the home directory only through `ExecutionContextHelper.GetHomeDirectory()`: plain `GetFolderPath` returns "" on Linux/macOS for a missing `HOME`. The local-mode machine key is always `$HOME/.opener/.machine_key`, whatever `OPENER_HOME` says.
- Tag the release commit by hash and check that a run starts: a `[skip ci]` HEAD (another session committed mid-release) silently skips the tag build.
- Release steps: bump `<Version>` in `Opener/Opener.csproj`, rename `[Unreleased]` to `## [x.y.z] - date` in CHANGELOG (publish.yml reads release notes from that heading), push main, then push tag `vx.y.z`.
- publish.yml updates Homebrew and Scoop on main and tests them, and submits to winget once the package is in winget-pkgs; all need the `PACKAGES_TOKEN` secret (classic, `public_repo`). No manual `update-packages.sh` after a release.
- Docs versions are per minor release: before the first docs change for a new minor, save the current docs (`site/README.md`, "Versions"). `starlight-versions` needs at least one saved version, so it stays off while `site/versions.mjs` is empty.
- GitHub arm64 macOS runners (`macos-latest`) are often not assigned within 15 minutes ("job was not acquired by Runner"), so main tests macOS on `macos-26-intel`; tags still use arm64 for tests and binaries: `gh run rerun <id> --failed`. Intel macOS ends with GitHub's x64 images (announced for 2027).
- Do not `brew install llvm` on Intel macOS runners (no quick install; over 8 minutes and cancelled); Native AOT uses Xcode's clang. `publish.yml` still installs it on arm64.
- `--url-aliases` / `--default-params` still accept inline JSON or a path (`ResolveJsonInput`); changing them was left out to keep the break small.
- Typed Rest URL args are percent-encoded in path and query (not stored aliases or defaults; `= : , @` stay readable); host-part values reject `/ \ ? # @`. This is not a sandbox: the same account can still read or change the entry. Versions before 1.8.0 insert args as typed.
- Data, JsonData and Totp are never templated: stored value comes back byte-for-byte (secrets can contain `{0}` / `<x>`; no escape syntax exists).
- `Resolve` (WebPath etc.) uses `string.Format` for `{N}`: stray braces throw and fall back with a warning, `{{`/`}}` collapse. `ResolveText` (Template) avoids `string.Format` for that reason.
- Values from Rest `extract` come from the server: they must never be rescanned for `{{key:name}}`, or a response could exfiltrate any vault secret into the next request. Never "fix" ordering by swapping passes; keep one pass over the original text.
- Rest `headers`/`body` get `{0}`/`<name>` only with `params: true` (XML bodies are full of `<tag>`); CLI values are escaped in bodies, `{{key:}}`/`{{var}}` values are not. In a Rest url only an exact `{N}` is a placeholder (no `string.Format`).
- Auto-sync only pushes (background, 5 s grace in `Program.cs`); it never pulls, so another machine's changes need `o sync pull`. Status is derived from real hashes, not from the recorded history, so a push cut off by that timeout shows as "Push needed".
- `BackupCommand_WithoutPassword_CopiesDataFile` failed once on net10.0 in a parallel run and passed on rerun (likely the two TFMs racing on a shared path); not investigated.
- LocalPath: a value that exists on disk is one path; else the longest existing file prefix is the path; else only a bare command name is split from its args. Positional args fill placeholders only before the first `-` argument.
- `OKeyType` values are persisted as numbers: only append new members, never renumber.
- Warnings must go to stderr (`ActionService.WriteWarning`); stdout is the value for `-r` consumers (scripts, agents).
- `GetDataFilePath()` must stay free of side effects; only `SaveKeys`, backup and sync pull create the vault folder. On Linux/macOS, local mode still creates `$HOME/.opener/.machine_key` on any command (`MachineLocalEncryptionService` constructor).
- Video terminal footage is recorded through ConPTY by `docs/video/capture.py` on a sandbox vault; re-record after CLI output changes.
- CLI smoke tests must set `OPENER_HOME` and `OPENER_DATA_DIR` to a sandbox, or they write to the real vault.
- Releases up to 1.8.1 keep one keychain slot whatever `OPENER_HOME` says: never run `set-encryption` in a sandbox with an installed build that old.
- `llms.txt` states exact behaviour: update it (and its version line, which a test checks) with every release.
- linux-arm64 AOT in `publish.yml` builds natively on `ubuntu-22.04-arm`. Dead end: cross-compiling from `ubuntu-latest` broke twice when it moved to 26.04 (arm64 apt suites pinned to noble, then the image's newer gcc/binutils forced downgrades). Binary builds only run on `v*` tags, so a workflow break shows up only at release time.
- Both Linux AOT binaries build on 22.04 runners, so they need glibc 2.35+ (RHEL 9, at 2.34, is older). Keep the runners pinned; `ubuntu-latest` raises the floor silently.
- NuGet push uses Trusted Publishing (`NuGet/login@v1`, user `chkrishna2001`, job needs `id-token: write`); the nuget.org policy must name repo `chkrishna2001/openertool` and workflow `publish.yml`. Renaming the workflow file breaks publishing until the policy is updated. The old `NUGET_API_KEY` secret expired 2026-11 and is no longer used.
- Re-running a failed job uses the workflow file from the tagged commit; a workflow fix needs the tag moved (or a new version).
- macOS vault is `~/Library/Application Support/Opener/` (.NET 8+), not `~/.local/share`.
- Docs pages quote real CLI output: re-check `site/` when behaviour or messages change, and bump the version on its landing and commands pages with each release.
- Docs deploy sometimes fails with "No artifacts named github-pages" right after a successful upload; start a fresh run (`gh workflow run deploy-docs.yml --ref vx.y.z`, the released tag), since re-running the same run then finds two artifacts.
