---
title: JsonData
description: Like Data, with a pretty-printed view of JSON.
slug: 1.9/key-types/json-data
---

## What it does

Like [`Data`](/openertool/1.9/key-types/data/), but running the key also pretty-prints the JSON when output is
redirected. The clipboard gets the stored text unchanged. It is masked in `o list`.

From 1.9.0, `o` won't [print it to your terminal](/openertool/1.9/vault/security/#printing-in-a-terminal)
unless you add `--force-print`: running the key only copies, and `-r` and `view` are refused.

## What it does not do

* It does not validate the value when you add it.
* It does not query or extract fields. Pipe `-r` into `jq` or `ConvertFrom-Json`.
* It never fills placeholders.

## Example

```bash
o add settings --from-file settings.json -t JsonData
```

```text
$ o settings -r
{"theme":"dark","tabs":4}
```

Without `-r` it prints `JSON Data copied to clipboard!` followed by the indented JSON. *(Not run here, so
that the clipboard was not overwritten.)* If the value is not valid JSON it is copied as plain text and
you are told so.

## Common mistakes

* **Typing JSON inline in PowerShell 5.1**, which strips the quotes. Use `--from-file`.

* **Passing a file path as the value.** `o add x settings.json -t JsonData` is refused:

  ```text
  That looks like a file path or '-'. Use --from-file "settings.json" to load the contents.
  ```

* **Printing a secret.** `--force-print` shows the whole document on screen.
