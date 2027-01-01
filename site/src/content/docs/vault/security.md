---
title: Security
description: What Opener protects, and what it does not.
---

## What it protects

- **Your vault on disk.** The whole vault, including key names and provider credentials, is one encrypted
  blob. A copy of it from a backup, a synced folder or a git remote is unreadable without the
  [key or password](#encryption).
- **Your terminal.** From 1.9.0, `o` won't [print a secret to your terminal](#printing-in-a-terminal) by
  accident.
- **Use by name.** `$(o gh-token -r)` passes a secret to the command that needs it without showing it on
  screen, and you do not have to keep it in a note or a script.
- **The key list.** `o list` does not show `Data`, `JsonData` or `Totp` values. Other types show a preview.
- **TOTP seeds.** From 1.10.0, `o` [never displays a TOTP seed](/openertool/key-types/totp/#the-seed-is-never-displayed).

## Encryption

| Mode | Platform | How the vault is encrypted | Who can decrypt it |
|---|---|---|---|
| Local (default) | Windows | DPAPI, current user | Programs running as your Windows user |
| Local (default) | Linux, macOS | AES-256-GCM with a random key in `~/.opener/.machine_key` (owner-only file) | Anyone who can read that file and the vault |
| [Portable](/openertool/vault/portable-mode/) | all | AES-256-GCM, key from your password with PBKDF2-SHA256, 100,000 iterations | Anyone with the file and the password, or a program that can read your saved password |

In local mode on Linux and macOS the key sits in your home folder, so encryption covers a copy of the vault
on its own, not a copy of your whole home folder. The same applies to portable mode where there is no OS
keychain: the saved password is then kept in `~/.opener/`, next to the key that encrypts it.

## What it does not protect against

Opener is not a sandbox against code running as you, and neither are `.env` files or shell history. Malware,
a malicious package or an AI agent with a shell can run `o`, and one that captures output sees what `-r` and
`view` print. In portable mode the saved password is also readable by your programs.

Also outside what it covers:

- **An administrator or root** on the machine.
- **A weak password** on a synced or exported file. The file can be guessed against offline.
- **The clipboard**: it is not cleared, and clipboard history or sync tools keep copies.
- **The screen and scrollback**, beyond the [accidents below](#printing-in-a-terminal): `--force-print`,
  secrets written inline in other key types, and responses from `Rest` keys put values on screen.
- **Previews**: `o list` shows the start of `WebPath`, `LocalPath`, `Text`, `Rest`, `Template`, email and
  calendar values, including any secret written inline.
- **Shell history and process lists** for values typed on the command line: `add`, `update`, `--password`,
  `set-sync-token`, `set-provider`. Before 1.10.0, `o` also passed the sync token to `git`, and on macOS
  saved secrets to the Keychain tool, on their command lines.
- **A shared vault**: whoever can change it can change what a key runs or where a request goes. Running a key
  means trusting its contents.

:::note
Opener has **not had a security audit**. Judge it from this page and the
[source](https://github.com/chkrishna2001/openertool).
:::

## Printing in a terminal

From 1.9.0, `o` won't print a secret to your terminal by accident. When its output is a terminal, it
refuses with a message and a non-zero exit code:

- `-r` on `Data` and `JsonData` keys, and on `Template` keys that pull in a secret with `{{key:name}}`
- `view` and `-v` on `Data` and `JsonData` keys

Running a `JsonData` key copies it without showing it. TOTP codes print as usual. `--force-print`
overrides. It does not apply to [TOTP seeds](/openertool/key-types/totp/#the-seed-is-never-displayed), which `o`
never displays.

Keep secrets in `Data` and things you want to read in [`Text`](/openertool/key-types/text/), which is
never withheld. [`Rest` keys](/openertool/key-types/rest/#what-shows-on-screen) are not guarded: a token
typed literally into one is shown, and so is the response of a token or login request.

It only checks whether output goes to a terminal. Pipes, `tee`, redirects, `$(...)` and `--force-print`
still give the value, and a terminal that hands programs a pipe instead of a console is not detected.

## Files that are not encrypted

- `~/.opener/config.json`: storage location, mode, global aliases and defaults, sync remote URL.
- `.ics` files made by [`CalendarEvent`](/openertool/key-types/calendar-event/) in your temp folder, until a
  calendar event is run more than a day later.
- Any file you loaded with `--from-file`.

## Good practice

- Keep secrets in `Data` keys and [refer to them](/openertool/guides/key-references/); add them with
  `--from-clipboard` or `--from-file -`.
- Use a long, unique password for portable mode and exports.
- Treat [`Totp`](/openertool/key-types/totp/) as a convenience: keep banking and primary accounts in an
  authenticator app.
- Use a **private** repository for sync, even though the file is encrypted.
- Lock your screen and encrypt your disk.

Found a problem? Open an [issue](https://github.com/chkrishna2001/openertool/issues) without secrets in it.
