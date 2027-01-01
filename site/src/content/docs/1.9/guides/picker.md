---
title: Picker and search
description: Find and run keys without remembering exact names.
slug: 1.9/guides/picker
---

## The picker

`o` with no key opens a list of your keys. Type to filter, press Enter to run the one you pick, or choose
**Cancel**. It runs exactly as if you had typed the name, without arguments. On Windows you can press
Win+R, type `o` and press Enter.

When there is no interactive terminal (piped or redirected) it prints a table of names and types instead,
and runs nothing:

```text
$ o
┌──────────┬──────────┬─────────────┐
│ Key      │ Type     │ Description │
├──────────┼──────────┼─────────────┤
│ gh-token │ Data     │             │
│ greet    │ Template │             │
│ jira     │ WebPath  │             │
└──────────┴──────────┴─────────────┘
```

The command line has no way to set a key's description.

## `-s`: run by part of a name

```text
$ o -s jir ABC -r
https://your-company.atlassian.net/browse/ABC
```

One match runs. Several matches open the picker, or in a script fail without running anything:

```text
$ o -s api -r
'api' matches several keys: api, api-user. Use the exact name.
```

## `list -s`

```bash
o list -s github
```

filters the table by name. It never runs anything.

## Common mistakes

* Using `-s` in scripts: a new key can make the term ambiguous. Use exact names.
* Picking a `Rest` or `EmailTemplate` key just to look at it. That sends it. Use `o view <key>`.
