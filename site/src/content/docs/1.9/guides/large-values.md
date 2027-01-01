---
title: Large and multi-line values
description: --from-file and --from-clipboard, for any key type.
slug: 1.9/guides/large-values
---

`o add` and `o update` take the value from exactly one source: the command line, `--from-file <path>`,
`--from-file -` (piped input) or `--from-clipboard`.

```text
$ o add notes --from-file notes.txt
Key 'notes' added successfully! File contents were copied into the vault; later edits to the file don't change the key.

$ o notes -r
line one
line two

$ echo 'piped-secret' | o add piped --from-file -
Key 'piped' added successfully! Piped input was copied into the vault.
```

PowerShell:

```powershell
Get-Content -Raw .\notes.txt | o update notes --from-file -
o add cert --from-clipboard
```

*(The clipboard option was not run while writing these docs.)*

## What happens to the text

* It is **copied** into the vault. There is no link to the file.
* One trailing newline is removed. Everything else is kept.
* A value typed on the command line is stored as typed.

## What it does not do

It reads text, not binary files. Encode binary data (base64) first.

## Common mistakes

```text
$ o add both value --from-file notes.txt
Give exactly one of: a value, --from-file <path>, or --from-clipboard.
```

* Editing the file and expecting the key to change. Run `o update <key> --from-file <path>`.
* Leaving the plain-text file on disk after storing a secret from it.
