---
title: Commands and flags
description: Every command and option in Opener 1.9.0.
slug: 1.9/reference/commands
---

`o --help` and `o <command> --help` show the options of your installed version.

## Running a key

```text
o [<key> [args...]] [options]
```

| Option | Meaning |
|---|---|
| `-r`, `--return` | print the value instead of acting (`Rest` still sends) |
| `-c`, `--copy` | copy instead of opening or sending (no effect on `Rest`) |
| `-s`, `--search` | treat `<key>` as part of a name or description |
| `-e`, `--elevated` | run a `LocalPath` as administrator or with `sudo` |
| `-v`, `--view` | show the stored details, including the value |
| `--force-print` | [print a secret into a terminal](/openertool/1.9/vault/security/#printing-in-a-terminal) (from 1.9.0) |
| `--` | pass what follows to the key |
| `--version`, `-h` | version, help |

With no key, `o` opens the [picker](/openertool/1.9/guides/picker/).

## Keys

| Command | Options |
|---|---|
| `o add <key> [value]` | `-t <type>`, `--from-file <path\|->`, `--from-clipboard`, `--url-aliases`, `--default-params`, `-e` |
| `o update <key> [value]` | `--from-file`, `--from-clipboard`, `--url-aliases`, `--default-params`, `-e true\|false` |
| `o change-type <key> <type>` | |
| `o delete <key>` | `-y` |
| `o list` | `-s <term>` |
| `o view <key>` | `--force-print` |

`add` refuses an existing name and, from 1.9.0, a command name (`add`, `list`, `sync`, `config`, …). A key
that already has one runs with `o -- <name>`. `update` replaces the whole value and keeps the type.

### Changing a type

`o change-type <key> <type>` (from 1.9.0) keeps the value, description, aliases, default params and
elevated setting.

* To `Totp`, `JsonData` or `Rest`, a value that does not fit is refused and nothing changes. As with
  `add`, `Totp` stores only the secret from an `otpauth://` URI.
* From `Data`, `JsonData` or `Totp` to any other type, the value is no longer guarded. `o` says so: it can
  show in a terminal and in `o list`.
* From `Totp` to `Data`, `-r` gives the seed where it used to give a code.

## Backup and sync

| Command | Options |
|---|---|
| `o backup` | `-p, --password` |
| `o export <file>` | `-p, --password` |
| `o import <file>` | `-p, --password` |
| `o sync push`, `o sync pull`, `o sync status` | |

## Config

| Command | Arguments and options |
|---|---|
| `o config show` | |
| `o config set-location <path>` | full file path |
| `o config set-encryption local\|portable` | `-p, --password`, `-y` |
| `o config clear-password` | |
| `o config set-url-aliases <name> <in=out>...` | `--file <json>` |
| `o config clear-url-alias <name>`, `clear-url-aliases` | the second asks first |
| `o config set-default-params <name> <value>` | `--file <json>` |
| `o config clear-default-param <name>`, `clear-default-params` | |
| `o config set-sync-remote <url>` | |
| `o config set-sync-token <token>` | |
| `o config enable-auto-sync`, `disable-auto-sync` | |
| `o config set-provider smtp` | `--server`, `--port`, `--username`, `--password`, `--ssl` |
| `o config set-provider graph` | `--tenant-id`, `--client-id`, `--client-secret` |
| `o config auth-graph` | `--client-id` |

## Other

| Command | Does |
|---|---|
| `o llms` | print the reference for agents and scripts |
| `o docs` | open this website in your browser and print its address. |

## Exit codes

`0` on success, non-zero on failure, with the message on stderr.
