---
title: Getting started
description: Add your first key, use it, change it and remove it.
slug: 1.8/getting-started
---

Start with a link you open often, not a secret. Use it for a day before you trust the tool with anything
sensitive.

## 1. Add a key

```text
$ o add jira "https://your-company.atlassian.net/browse/{0}" -t WebPath
Key 'jira' added successfully!
```

There is no setup step: the vault is created when you save your first key. `{0}` is a
[placeholder](/openertool/1.8/guides/placeholders/) for the first argument. `-t` sets the
[type](/openertool/1.8/key-types/); without it the type is `Data`.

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

A command line can end up in your shell history. For secrets, read the value from the clipboard or a pipe
instead of typing it:

```bash
o add gh-token --from-clipboard
```

`o gh-token` then copies it back to the clipboard.

## 4. Find, look at, change, remove

```bash
o list                 # all keys; secrets are masked
o list -s jira         # filter by name
o                      # searchable picker
o view jira            # full stored value, including secrets
o update jira "https://new.atlassian.net/browse/{0}"
o delete jira          # asks first; -y skips the question
```

Key names are not case sensitive. Do not name a key after a command (`add`, `list`, `config`, `sync`,
`docs`, `llms`, `backup`, `export`, `import`, `view`, `update`, `delete`), because `o list` runs the
command, not your key.

## Where next

* [Key types](/openertool/1.8/key-types/): what each one does when you run it.
* [Security](/openertool/1.8/vault/security/): read this before storing anything that matters.
* [Backup and export](/openertool/1.8/vault/backup/).
