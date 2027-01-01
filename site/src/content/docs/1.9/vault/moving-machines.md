---
title: Moving to another machine
description: Set up a new computer, or recover after a reinstall.
slug: 1.9/vault/moving-machines
---

Before you need it, keep the vault password and your git host login (with its 2FA recovery codes)
**outside** the vault.

## With git sync

On the old machine: [portable mode](/openertool/1.9/vault/portable-mode/) and `o sync push`. On the new one,
after [installing](/openertool/1.9/install/):

```bash
o config set-sync-remote https://github.com/me/opener-vault.git
o config set-sync-token <token>      # HTTPS only
o sync pull                          # pull first: a push would overwrite the remote
o config set-encryption portable     # asks for the vault's password
```

Between the last two commands the vault cannot be read yet:

```text
$ o list
Error loading keys: Failed to decrypt data. Ensure you are running as the same user who created the key.

$ o config set-encryption portable
Switched to portable mode. 1 keys unlocked.
```

## With a file

```bash
o export vault.dat                 # old machine
o import vault.dat                 # new machine
```

This works from either encryption mode. Delete the file afterwards.

## What does not move

Set these again on the new machine: global URL aliases and default params, sync remote, token, auto-sync and
storage location. `LocalPath` keys point to files that must exist there.

## Keeping the vault in a chosen folder

```bash
o config set-location "/path/to/folder/opener.dat"
o config show
```

Existing keys are **not moved**: copy `opener.dat` there yourself first, or export and import. Avoid OneDrive
folders with Files On-Demand and unreliable network shares.
