---
title: Backup, export and import
description: Make copies of your keys and get them back.
slug: 1.9/vault/backup
---

## Which to use

| | `o backup` | `o backup --password` | `o export <file>` |
|---|---|---|---|
| Goes to | `.backup/` next to the vault | `.backup/` next to the vault | the file you name |
| Encrypted with | the vault's current key | that password | that password |
| `o import` can read it | only if the vault was in portable mode | yes | yes |

For a copy you can rely on after losing the machine, use `export` and keep the file somewhere else.

```text
$ o backup
✓ Backup created: .../.backup/opener_backup_20261229_101809.dat

$ o export vault-export.dat --password demo-export-pw
Exported 31 keys to vault-export.dat
```

Without `--password`, `export` asks twice. It includes every key and any saved email provider credentials.

## Import

```text
$ o import vault-export.dat --password demo-export-pw
Import successful. Added: 31, Updated: 0

$ o import vault-export.dat --password wrong
Import failed (Wrong password?): Failed to decrypt. Invalid password or corrupted data.
```

Import **merges**: new names are added, and existing names get the file's value and type. It does **not**
update an existing key's aliases, defaults or elevated setting, and it does not delete keys that are missing
from the file.

## Restoring a `.backup` file

`set-encryption` and `sync pull` also write files into `.backup/`. A file made without a password is a plain
copy of the vault: copy it over `opener.dat` (`o config show` prints the path), with the same encryption mode
as when it was made. On Windows in local mode it opens only for the same Windows user on the same machine.

## What it does not do

No scheduled backups and no clean-up of old ones. Global aliases, defaults and other settings are not included.

## Common mistakes

* Relying on `.backup/`, which is on the same disk as the vault.
* Forgetting the export password. There is no recovery.
* Importing an old export over newer values.
