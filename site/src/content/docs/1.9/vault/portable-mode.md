---
title: Portable mode
description: Password encryption, so the vault can be opened on another machine.
slug: 1.9/vault/portable-mode
---

## What it does

Re-encrypts the vault with a password instead of a key tied to this machine. You need it before you
[sync](/openertool/1.9/vault/sync/) or copy the vault elsewhere. ("Portable" describes the vault file, not a
program you carry on a USB stick.)

```text
$ o config set-encryption portable
Auto-backup created: .../.backup/opener_backup_20261229_101850.dat
Switched to portable mode and re-encrypted 1 keys.
Save this password somewhere outside the vault. Without it the vault cannot be opened on another machine or after a reinstall.
```

In a terminal it asks for the password twice. `--password <p> -y` does it without questions, but leaves the
password in shell history.

The password is saved in Windows Credential Manager, the macOS Keychain or the Linux Secret Service
(`secret-tool`). Without one of these it goes into an encrypted file in `~/.opener/`. So normally you are not
asked again.

## Locking

```text
$ o config clear-password
Cached password cleared.

$ o list
Error loading keys: The vault is locked. Run 'o list' in your own terminal and enter the vault password.
```

The next command in a terminal asks for the password, allows three tries, and saves it once it has opened the
vault. Scripts cannot be asked and fail.

## Back to local mode

```text
$ o config set-encryption local
Switched to local mode and re-encrypted 1 keys.
```

It asks for confirmation (`-y` skips) and needs the vault to be unlocked.

## What it does not do

* There is **no password recovery** and no "change password" command. To change it, switch to local and back.
* It does not move or sync the file.
* Old `.backup/` files keep the encryption they were made with.

## Common mistakes

* Keeping the only copy of the password inside the vault.
* Changing the password on one machine and pushing: other machines ask for the new one.
* Assuming a local-mode vault opens on another machine. It does not.
