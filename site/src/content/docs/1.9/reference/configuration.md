---
title: Configuration
description: Settings, file locations and environment variables.
slug: 1.9/reference/configuration
---

```text
$ o config show
Storage Location:
/home/sam/.local/share/Opener/opener.dat
Encryption Mode: local
Global URL Aliases:
{}
Global Default Params:
{}
```

(The path differs per system.)

## Files

| File | Default location |
|---|---|
| Vault | Windows `%LOCALAPPDATA%\Opener\opener.dat`, Linux `~/.local/share/Opener/opener.dat`, macOS `~/Library/Application Support/Opener/opener.dat` |
| Settings | `~/.opener/config.json` |
| Local-mode key (Linux, macOS) | `~/.opener/.machine_key` |
| Sync working copy and history | `~/.opener/sync-repo`, `~/.opener/sync-repo.state` |
| Backups | `.backup/` next to the vault |

## `config.json`

```json
{
  "storageLocation": "",
  "encryptionMode": "local",
  "globalUrlAliases": {},
  "globalDefaultParams": {},
  "gitSyncRemote": null,
  "autoSyncEnabled": false
}
```

Change it with `o config`. There is no command to remove the sync remote or reset the storage location: edit
the file and set the value to `null` or `""`. An unreadable file is silently treated as defaults.

## Environment variables

| Variable | Effect |
|---|---|
| `OPENER_HOME` | settings go in `$OPENER_HOME/.opener/`, and the saved password gets its own slot |
| `OPENER_DATA_DIR` | the vault goes in `$OPENER_DATA_DIR/Opener/`, unless `set-location` was used |
| `NO_COLOR` | no colour codes |

## Storage location

`o config set-location <full path including file name>`. See
[moving machines](/openertool/1.9/vault/moving-machines/#keeping-the-vault-in-a-chosen-folder).

## Email and calendar providers

See [EmailTemplate](/openertool/1.9/key-types/email-template/#providers). Their credentials are stored inside the
vault.
