---
title: Template
description: Text snippets with placeholders and references to other keys.
slug: 1.8/key-types/template
---

## What it does

Fills placeholders and [`{{key:name}}`](/openertool/1.8/guides/key-references/) references in stored text, then
copies the result (`-r` prints it). Use it for commit messages, canned replies and commands.

## What it does not do

* It does not run the text.
* It does not encode or escape what it inserts.
* No conditions, loops or environment variables.

## Example

```text
$ o add greet "Hi <name>, ticket {0} is ready" -t Template
Key 'greet' added successfully!

$ o greet ABC-1 name=Sam -r
Hi Sam, ticket ABC-1 is ready

$ o greet ABC-1 Sam -r
Hi Sam, ticket ABC-1 is ready
```

Only an exact `{0}` is a placeholder, so code and JSON braces survive, and `{{0}}` stays as it is:

```text
$ o add gh-token ghp_example000
$ o add curl-me 'curl -H "Authorization: Bearer {{key:gh-token}}" https://api.example.com/{0} -d {"a":{{0}}}' -t Template
$ o curl-me repos -r
curl -H "Authorization: Bearer ghp_example000" https://api.example.com/repos -d {"a":{{0}}}
```

Missing values are left in place with a warning on stderr, so `$(o greet -r)` captures only the text:

```text
$ o greet -r
Warning: Some indexed placeholders were missing input values and were left unresolved.
Warning: No value provided for <name>. Keeping placeholder as-is.
Hi <name>, ticket {0} is ready
```

## Common mistakes

* **HTML or XML text**: any `<word>` counts as a placeholder.
* **Arguments containing `<x>`** that fill `{0}` are looked at again as placeholders.
* **Arguments containing `=`** are read as `name=value`.
* **A result with a secret in it** goes to the clipboard like any other text.
