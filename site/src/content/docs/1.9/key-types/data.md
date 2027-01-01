---
title: Data
description: Secrets, copied or printed by name.
slug: 1.9/key-types/data
---

## What it does

Stores a secret exactly as given: API keys, passwords, connection strings. For notes and other things you
want to read, use [`Text`](/openertool/1.9/key-types/text/). `o <key>` copies it to the
clipboard; `-r` prints it. It is the default type.

From 1.9.0, `-r` and `view` [refuse to print into a terminal](/openertool/1.9/vault/security/#printing-in-a-terminal)
unless you add `--force-print`.

## What it does not do

* It never fills placeholders. `{0}` and `<x>` inside a secret stay as they are.
* It does not clear the clipboard afterwards.
* It does not expire or rotate anything.

## Example

```text
$ o add db-password 'p@ss {0} <x>'
Key 'db-password' added successfully!

$ o db-password -r
p@ss {0} <x>
```

Without `-r`:

```text
$ o db-password
Data copied to clipboard!
```

*(Not run here, so that the clipboard was not overwritten; this is the message the program prints.)*

Multi-line values come from a file, a pipe or the clipboard, see
[large values](/openertool/1.9/guides/large-values/).

## Common mistakes

* **Typing the secret on the command line.** It can stay in shell history. Use `--from-clipboard` or
  `--from-file -`.
* **Shell expansion.** In bash, `"pa$$word"` is not what you typed. Use single quotes.
* **Printing it.** `o key -r` on its own is refused in a terminal. Use it inline:
  `TOKEN="$(o gh-token -r)" some-command`.
* **Multi-line values in PowerShell** arrive as an array of lines: `(o cert -r) -join "`n"\`.
