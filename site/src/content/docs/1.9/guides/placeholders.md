---
title: Placeholders, aliases and defaults
description: Fill stored values from command-line arguments.
slug: 1.9/guides/placeholders
---

`WebPath`, `LocalPath`, `Rest`, `EmailTemplate`, `CalendarEvent` and `Template` keys can take arguments.
`Data`, `Text`, `JsonData` and `Totp` never do.

## Two kinds

* `{0}`, `{1}`: the first, second argument.
* `<name>`: filled by `name=value`, else the next unused argument, else a default. Names start with a letter
  and may contain letters, digits, `_` and `-`. They are not case sensitive.

Order of assignment: `{N}` first, then each `<name>` in the order it first appears. `name=value` wins over
position. The same name used twice gets the same value. An argument with `=` whose name is not a
placeholder is treated as positional by `Rest` and `LocalPath`, but not yet by `WebPath`, `Template`,
`EmailTemplate` and `CalendarEvent`.

```bash
o add api "https://api<env>.example.com/<region>/<user>" -t WebPath
```

```text
$ o api -r
Warning: No value provided for <env>. Keeping placeholder as-is.
Warning: No value provided for <region>. Keeping placeholder as-is.
https://api<env>.example.com/<region>/sam
```

(Here `<user>` had a default.)

## Aliases and defaults

An **alias** turns a short argument into a longer value: `d` into `-dev`, or `p` into nothing. A **default**
is used when no argument is given. Both apply to named placeholders only.

### Per key

`aliases.json`:

```json
{ "env": { "d": "-dev", "u": "-uat", "p": "" } }
```

`defaults.json`:

```json
{ "user": "sam" }
```

```bash
o add api "https://api<env>.example.com/<region>/<user>" -t WebPath --url-aliases aliases.json --default-params defaults.json
```

Both options also accept the JSON itself (not in Windows PowerShell 5.1, which strips the quotes).
`o update <key> <value> --url-aliases ...` **replaces** the key's whole map; pass `{}` to empty it. Invalid
JSON gives a warning and is ignored.

### For every key

```text
$ o config set-url-aliases env d=-dev u=-uat p=
Global URL aliases updated for <env>.

$ o config set-default-params user sam
Global default param updated for <user>.

$ o add api2 "https://api<env>.example.com/<user>" -t WebPath
$ o api2 d -r
https://api-dev.example.com/sam
```

`set-url-aliases env ...` replaces the whole map for `env`, so repeat every pair you want to keep.
To edit everything at once, copy the JSON from `o config show` into a file and load it with `--file`:

```bash
o config set-url-aliases --file aliases.json
o config set-default-params --file defaults.json
o config clear-url-alias env
o config clear-default-param user
o config clear-url-aliases      # asks first
o config clear-default-params   # does not ask
```

Per-key aliases are merged over global ones entry by entry, and per-key defaults override global defaults.
Global settings are stored unencrypted on this machine and are not synced.

## What is inserted

Values go in as they are, except for `Rest` URL and body arguments, which are
[encoded](/openertool/1.9/key-types/rest/#arguments-in-headers-and-body-params). In `WebPath` values, `{{`
and `}}` collapse to single braces.
