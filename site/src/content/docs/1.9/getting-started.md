---
title: Getting started
description: Add your first key, use it, change it and remove it.
slug: 1.9/getting-started
---

Start with a link you open often: you need no secrets to try it. Add those once you are comfortable with it.

## 1. Add a key

```text
$ o add jira "https://your-company.atlassian.net/browse/{0}" -t WebPath
Key 'jira' added successfully!
```

There is no setup step: the vault is created when you save your first key. `{0}` is a
[placeholder](/openertool/1.9/guides/placeholders/) for the first argument. `-t` sets the
[type](/openertool/1.9/key-types/); without it the type is `Data`.

## 2. Use it

```bash
o jira PROJ-123        # opens the page in your browser
```

Add `-r` to print the result instead of acting on it:

```text
$ o jira PROJ-123 -r
https://your-company.atlassian.net/browse/PROJ-123
```

## 3. Store a secret

The vault is encrypted, and you use a secret by name. To keep it out of your shell history too, read the
value from the clipboard or a pipe instead of typing it:

```bash
o add gh-token --from-clipboard
```

`o gh-token` then copies it back to the clipboard.

## 4. Find, look at, change, remove

```bash
o list                 # all keys; Data, JsonData and Totp values are not shown
o list -s jira         # filter by name
o                      # searchable picker
o view jira            # full stored value
o update jira "https://new.atlassian.net/browse/{0}"
o delete jira          # asks first; -y skips the question
```

Key names are not case sensitive. Command names (`add`, `list`, `config`, `sync`, `docs`, `llms`,
`backup`, `export`, `import`, `view`, `update`, `delete`, `change-type`) are reserved: from 1.9.0, `add`
refuses them. A key saved under one of them earlier, or brought in by `import`, runs with `o -- list`,
because `o list` runs the command.

## Where next

* [Key types](/openertool/1.9/key-types/): what each one does when you run it.
* [Security](/openertool/1.9/vault/security/): what protects your secrets and where that stops. Read it before
  storing anything that matters.
* [Backup and export](/openertool/1.9/vault/backup/).
