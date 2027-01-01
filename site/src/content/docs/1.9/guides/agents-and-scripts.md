---
title: AI agents and scripts
description: Use keys from scripts and coding agents without showing secrets.
slug: 1.9/guides/agents-and-scripts
---

`o llms` prints the reference for agents, matching the installed version
([llms.txt](https://chkrishna2001.github.io/openertool/llms.txt)). Point your agent at it.

## Pass a secret without printing it

A script or agent needs only the key's name. The value goes from the encrypted vault to the command:

```bash
GH_TOKEN="$(o gh-token -r)" gh repo list
```

```powershell
$env:GH_TOKEN = o gh-token -r; gh repo list
```

## What stays off screen, and the limit

* From 1.9.0, `o` won't [print a secret to your terminal](/openertool/1.9/vault/security/#printing-in-a-terminal)
  by accident.
* `o list` finds a key without showing `Data`, `JsonData` or `Totp` values. Other types show a preview.

`o` is not a sandbox against code running as you, and neither are `.env` files or shell history. An agent or
script that captures output sees what `-r` and `view` print: the terminal check does not apply to it. See
[security](/openertool/1.9/vault/security/).

## What to rely on

* A failure exits non-zero and writes the message to **stderr**, so `$(o nope -r)` is empty (from 1.7.0).
* Warnings about unfilled placeholders or missing references go to stderr and do **not** fail the command.
* `-s` with several matches fails without running anything.
* Messages can contain ANSI colour codes, even when piped. Set `NO_COLOR=1` if needed.
* `o` never asks for a password when input is redirected. In [portable mode](/openertool/1.9/vault/portable-mode/)
  with no saved password it fails: unlock once with `o list` in your own terminal.
* Pass `-y` to `o delete`; without a terminal the question fails.

## Rules worth giving an agent

* Never echo, log or commit a retrieved value.
* `o <key>` without `-r` can open a browser, start a program, send a request or email, create an event or
  overwrite your clipboard. Check the type first.
* `-r` is not read-only for `Rest`.
* `o view`, `o <key> -v` and `o export` expose secrets.
* Never add `--force-print` unless you were asked to show the value.
* Change the vault only when you were asked to. With auto-sync on, changes are pushed.

These are instructions, not a barrier.

## Try things in a sandbox

```bash
export OPENER_HOME=/tmp/o-sandbox/home OPENER_DATA_DIR=/tmp/o-sandbox/data
```

```powershell
$env:OPENER_HOME = "$env:TEMP\o-sandbox\home"; $env:OPENER_DATA_DIR = "$env:TEMP\o-sandbox\data"
```

Set **both**. Releases up to 1.8.1 share one saved password between all of these, so with those versions never
run `o config set-encryption` in a sandbox. The clipboard, browser and network are not sandboxed.
