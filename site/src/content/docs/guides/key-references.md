---
title: References to other keys
description: Use {{key:name}} so a secret lives in one place.
---

## What it does

In `Rest` (url, headers, body) and `Template` values, `{{key:name}}` is replaced with the stored value of
the key `name`. Keep each token or password in its own `Data` key, and update it once.

```bash
o add gh-token --from-clipboard
o add greet-gh "token is {{key:gh-token}}" -t Template
```

```json
{ "url": "https://api.github.com/user",
  "headers": { "User-Agent": "opener", "Authorization": "Bearer {{key:gh-token}}" } }
```

## What it does not do

- It does not work in `WebPath`, `LocalPath`, `EmailTemplate`, `CalendarEvent`, `Data`, `Text`, `JsonData` or `Totp`.
- It is not recursive: a `{{key:...}}` inside the referenced value stays as text. So do `{0}` and `<x>`.
- It inserts the stored value, not the key's result: referring to a `Rest` key gives its request JSON, not
  the response. Nothing is sent.
- It does not insert a [`Totp`](/openertool/key-types/totp/) key: from 1.10.0 the run fails, with nothing sent
  or copied.
- It does not escape anything. See [passwords in JSON bodies](/openertool/key-types/rest/#passwords-with-quotes-or-backslashes).

## A missing key

```text
$ o add missing "token={{key:nope}}" -t Template
$ o missing -r
Warning: Could not resolve '{{key:nope}}' - no key named 'nope' found.
token={{key:nope}}
```

The command still succeeds, so check stderr in scripts.

## In `Rest` chains

`{{name}}` without `key:` is a value taken from an earlier response with `extract`. Text that comes back from
a server is never scanned for `{{key:...}}`, so a response cannot make Opener send another secret.

## Common mistakes

- Renaming or deleting a key that others refer to. Nothing warns you until the next run.
- Expecting 1.8.6 or earlier to hide a secret referred to from a `url`: those versions print the resolved
  URL. From 1.8.7 a run prints `{{key:name}}` and `{{var}}` as written.
