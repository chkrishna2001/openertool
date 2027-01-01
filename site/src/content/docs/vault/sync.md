---
title: Git vault sync
description: Push and pull the encrypted vault through a git remote.
---

## What it does

Copies the whole encrypted vault file to a git repository you own, and back. Git only sees ciphertext.
It needs `git` installed. Use an empty, **private** repository.

## What it does not do

- It does **not merge**. The vault is one file: one side wins.
- It does not pull automatically.
- It does not sync settings (aliases, defaults, auto-sync, SMTP settings are inside the vault and do sync;
  global aliases and defaults do not).
- It does not make a local-mode vault readable elsewhere.

## Set up

Switch to [portable mode](/openertool/vault/portable-mode/) first.

```bash
o config set-encryption portable
o config set-sync-remote git@github.com:me/opener-vault.git        # SSH: your existing keys
o config set-sync-remote https://github.com/me/opener-vault.git    # or HTTPS
o config set-sync-token <token>                                     # HTTPS only
o sync push
```

The token is kept in your OS credential store, separate from the vault password.
`o config clear-sync-token` removes it.

From 1.10.0 the token is not sent over plain `http://`, except to this computer, and passing it to `git`
needs git 2.31 or later.

## Daily use

```text
$ o sync push
Pushed to sync remote.

$ o sync status
Remote: git@github.com:me/opener-vault.git
Auto-sync: disabled (run 'o sync push' yourself)
Status: In sync - Local vault matches the remote.
Last synced: 2026-12-29 10:18 (just now)
```

*(The examples were run against a local bare repository; the address above stands in for it.)*

| Status | Do |
|---|---|
| In sync / Nothing to sync | nothing |
| Push needed | `o sync push` |
| Pull needed | `o sync pull` (backs up your vault to `.backup/` first) |
| Conflict | see below |
| Remote unreachable | check the network, address or token |

## Auto-sync

```bash
o config enable-auto-sync
o config disable-auto-sync
```

Pushes in the background after `add`, `update`, `change-type`, `delete` and `import`, waiting at most 5 seconds before the
command exits. A failure is only a warning. It never pulls, so run `o sync pull` on your other machines
**before** you change something there.

## Conflict

Both machines changed the vault since the last sync. The status message suggests `push` or `pull`, but in
1.8.2 **both fail** in this state:

```text
$ o sync push
Push failed: To /path/to/opener-vault.git
$ o sync pull
Pull failed or conflicted - this can happen if two machines changed the vault before syncing. No local changes were made.
```

To get out, save your keys, reset Opener's local sync copy, take the remote's vault and add yours back:

```bash
o export mine.dat                 # choose a password
rm -rf ~/.opener/sync-repo        # only Opener's working copy, not your vault
o sync pull                       # takes the remote's vault
o import mine.dat                 # your values win for keys that exist in both
o sync push
```

PowerShell: `Remove-Item -Recurse -Force "$env:USERPROFILE\.opener\sync-repo"`.

Then delete `mine.dat`. Keys you had deleted on this machine come back from the remote, and values you
imported replace the other machine's changes to the same keys.

## Common mistakes

- Syncing a local-mode vault: the other machine gets `Failed to decrypt data`.
- Pushing from a new machine before pulling.
- Using a public repository.
- Changing keys on two machines without pulling in between.
