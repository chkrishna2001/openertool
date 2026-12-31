---
title: Security
description: What Opener protects, and what it does not.
---

:::caution
Opener has **not had a security audit**. Judge it from this page and the
[source](https://github.com/chkrishna2001/openertool).
:::

## Encryption

| Mode | Platform | How the vault is encrypted | Who can decrypt it |
|---|---|---|---|
| Local (default) | Windows | DPAPI, current user | Programs running as your Windows user |
| Local (default) | Linux, macOS | AES-256-GCM with a random key in `~/.opener/.machine_key` (owner-only file) | Anyone who can read that file and the vault |
| [Portable](/openertool/vault/portable-mode/) | all | AES-256-GCM, key from your password with PBKDF2-SHA256, 100,000 iterations | Anyone with the file and the password, or a program that can read your saved password |

The whole vault is one encrypted blob, including key names and provider credentials.

## What it protects against

- Someone reading the vault file from a copy, a backup or the git remote without the key or password.
- Secrets sitting in plain-text notes and scripts.
- Casual shoulder-surfing: `o list` masks `Data`, `JsonData` and `Totp` values.

## What it does not protect against

- **Anything running as your user**: malware, a malicious package, an AI agent with a shell. It can run
  `o <key> -r`. In portable mode the password is saved in your OS credential store, which your programs can
  read.
- **An administrator or root** on the machine.
- **A weak password** on a synced or exported file. The file can be guessed against offline.
- **The clipboard**: it is not cleared, and clipboard history or sync tools keep copies.
- **The screen and scrollback**, beyond the [accidents below](#printing-in-a-terminal): `--force-print`,
  secrets written inline in other key types, and responses from `Rest` keys put values on screen.
- **Previews**: `o list` shows the start of `WebPath`, `LocalPath`, `Rest`, `Template`, email and calendar
  values unmasked, including any secret written inline.
- **Shell history and process lists** for values typed on the command line: `add`, `update`, `--password`,
  `set-sync-token`, `set-provider`. Opener also passes an HTTPS sync token to `git` as a command-line
  option, and the macOS Keychain tool receives the password the same way.
- **A shared vault**: whoever can change it can change what a key runs or where a request goes. Running a key
  means trusting its contents.

## Printing in a terminal

After 1.8.7, `o` won't print a secret to your terminal by accident. When its output is a terminal, it
refuses with a message and a non-zero exit code:

- `-r` on `Data` and `JsonData` keys, and on `Template` keys that pull in a secret with `{{key:name}}`
- `view` and `-v` on `Data`, `JsonData` and `Totp` keys

Running a `JsonData` key copies it without showing it. TOTP codes print as usual. `--force-print`
overrides.

Keep secrets in `Data` and things you want to read in [`Text`](/openertool/key-types/text/), which is
never withheld. [`Rest` keys](/openertool/key-types/rest/#what-shows-on-screen) are not guarded: a token
typed literally into one is shown, and so is the response of a token or login request.

This is **not a security boundary**. Pipes, `tee`, redirects, `$(...)` and `--force-print` still expose
the value, and it does not protect against agents or scripts that capture output. A terminal that hands
programs a pipe instead of a console is not detected either.

## Files that are not encrypted

- `~/.opener/config.json`: storage location, mode, global aliases and defaults, sync remote URL.
- `.ics` files made by [`CalendarEvent`](/openertool/key-types/calendar-event/) in your temp folder.
- Any file you loaded with `--from-file`.

## Good practice

- Keep secrets in `Data` keys and [refer to them](/openertool/guides/key-references/); add them with
  `--from-clipboard` or `--from-file -`.
- Use a long, unique password for portable mode and exports.
- Keep 2FA seeds for important accounts somewhere else.
- Use a **private** repository for sync, even though the file is encrypted.
- Lock your screen and encrypt your disk.

Found a problem? Open an [issue](https://github.com/chkrishna2001/openertool/issues) without secrets in it.
