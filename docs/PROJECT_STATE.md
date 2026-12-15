# Project State

Last updated 2026-12-15 by "Make `o sync status` report real sync state"

## Purpose & shape
- `o` (Opener): a cross-platform CLI key vault that also acts on what it stores (open URLs, run local paths, copy secrets, call REST APIs, send email, create calendar events, generate TOTP codes, fill text templates).
- C# / .NET (`net8.0;net10.0`), Native AOT publish (`PublishAot`), Spectre.Console UI, System.CommandLine. Also shipped as a NuGet global tool.
- Build/test: `dotnet test Opener.Tests/Opener.Tests.csproj`. Integration: `tests/integration_test.{sh,ps1}` (sandboxed via `OPENER_HOME` / `OPENER_DATA_DIR`).
- Release: `.github/workflows/publish.yml` (tests, AOT binaries, NuGet); `aot-validation.yml`; `deploy-docs.yml`. Installers in `scripts/`.

## Done
- Encrypted vault: local mode (DPAPI / machine key) and portable mode (AES-256-GCM + password, OS keychain with encrypted-file fallback).
- Key types: WebPath, LocalPath (incl. elevated, `.ps1` via PowerShell), Data, JsonData, Rest (headers, multi-step chains with `extract`), EmailTemplate, CalendarEvent, Totp, Template.
- Placeholders (`UrlTemplateResolver`): `{0}` positional and `<name>` named with global/per-key URL aliases and default params; used by WebPath, Rest url, EmailTemplate, CalendarEvent, Template.
- `{{key:name}}` references to another stored key in Rest (url/headers/body) and Template.
- Rest url/headers/body resolve in one pass (`UrlTemplateResolver.ResolveSinglePass` via `ActionService.ResolveRestText`): args, `<name>` values, key references and extracted vars are inserted once and never rescanned.
- Interactive picker (`o` with no args), backups, `o docs` generated HTML page.
- Git-based encrypted vault sync (`o sync push|pull|status`) with opt-in auto-sync (push only). `o sync status` fetches the remote and reports in sync / push needed / pull needed / conflict / unreachable, last synced time and last error.

## In progress
- Nothing.

## Remaining
- Template and WebPath still resolve in two passes (`{0}` then `<name>`), so a CLI arg containing `<x>` text gets rescanned; Template should move to `ResolveSinglePass`.
- Optional: placeholders for LocalPath (placeholders consume args, the rest pass through as argv).
- linux-x64 AOT builds on `ubuntu-latest` (now 26.04), so the binary needs that release's glibc; pin it to `ubuntu-24.04` like arm64 so it runs on older distros.
- NuGet push warns "Readme missing": add `PackageReadmeFile` to `Opener.csproj`.

## Last session
- `o sync status` used to print only "enabled"/"Ready to sync". Now `IGitSyncService.GetStatusAsync` fetches `origin/main`, compares the git blob hash of the local vault and of `origin/main:opener.dat` against the hash recorded at the last push/pull, and `SyncCommand` prints the state, last synced time and last error. Push/pull record bookkeeping in `~/.opener/sync-repo.state`. Released as 1.2.1.
- Also fixed: sync repo sets `core.autocrlf false` (Windows autocrlf could alter vault bytes); pull runs `git checkout HEAD -- opener.dat` first to heal copies left by older versions.
- Verified: 140 unit tests pass on net8.0 and net10.0; manual run against a local bare repo covered never-pushed, in sync, local edit, remote edit, both changed, pull, unreachable remote.
- Release 1.2.1: tag `v1.2.1`, publish run 49505668391 succeeded; GitHub release has 6 binaries + SHA256SUMS + nupkg. 1.2.0 is tag `v1.2.0` at 9ce365e.
- Release steps: bump `<Version>` in `Opener/Opener.csproj`, rename `[Unreleased]` to `## [x.y.z] - date` in CHANGELOG (publish.yml reads release notes from that heading), push main, then push tag `vx.y.z`.

## Next task
- Switch `ActionService.ResolveTemplate` to `UrlTemplateResolver.ResolveSinglePass` (placeholders on, `{{key:}}` only); done when a test shows a Template CLI arg containing `<x>` / `{{key:x}}` stays literal and existing Template tests pass.

## Decisions & gotchas
- Data, JsonData and Totp are never templated: stored value comes back byte-for-byte (secrets can contain `{0}` / `<x>`; no escape syntax exists).
- `Resolve` (WebPath etc.) uses `string.Format` for `{N}`: stray braces throw and fall back with a warning, `{{`/`}}` collapse. `ResolveText` (Template) avoids `string.Format` for that reason.
- Values from Rest `extract` come from the server: they must never be rescanned for `{{key:name}}`, or a response could exfiltrate any vault secret into the next request. Never "fix" ordering by swapping passes; keep one pass over the original text.
- Rest `headers`/`body` deliberately get no `{0}`/`<name>` (XML bodies are full of `<tag>`); only `{{key:}}`/`{{var}}`. In a Rest url only an exact `{N}` is a placeholder (no `string.Format`).
- Auto-sync only pushes (background, 5 s grace in `Program.cs`); it never pulls, so another machine's changes need `o sync pull`. Status is derived from real hashes, not from the recorded history, so a push cut off by that timeout shows as "Push needed".
- `BackupCommand_WithoutPassword_CopiesDataFile` failed once on net10.0 in a parallel run and passed on rerun (likely the two TFMs racing on a shared path); not investigated.
- `OKeyType` values are persisted as numbers: only append new members, never renumber.
- Warnings must go to stderr (`ActionService.WriteWarning`); stdout is the value for `-r` consumers (scripts, agents).
- CLI smoke tests must set `OPENER_HOME` and `OPENER_DATA_DIR` to a sandbox, or they write to the real vault.
- linux-arm64 AOT in `publish.yml` builds natively on `ubuntu-24.04-arm`. Dead end: cross-compiling from `ubuntu-latest` broke twice when it moved to 26.04 (arm64 apt suites pinned to noble, then the image's newer gcc/binutils forced downgrades). Binary builds only run on `v*` tags, so a workflow break shows up only at release time.
- NuGet push uses Trusted Publishing (`NuGet/login@v1`, user `chkrishna2001`, job needs `id-token: write`); the nuget.org policy must name repo `chkrishna2001/openertool` and workflow `publish.yml`. Renaming the workflow file breaks publishing until the policy is updated. The old `NUGET_API_KEY` secret expired 2026-11 and is no longer used.
- Re-running a failed job uses the workflow file from the tagged commit; a workflow fix needs the tag moved (or a new version).
- Docs deploy sometimes fails with "No artifacts named github-pages" right after a successful upload; start a fresh run (`gh workflow run deploy-docs.yml --ref main`), since re-running the same run then finds two artifacts.
