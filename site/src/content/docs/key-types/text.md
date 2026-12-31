---
title: Text
description: Plain text you want to read, copied or printed by name.
---

## What it does

Stores text exactly as given, such as notes, addresses or a standup checklist. `o <key>` copies it to the
clipboard; `-r` prints it. It behaves like [`Data`](/openertool/key-types/data/), except that it is not
treated as a secret: `-r`, `view` and `-v` print it in a terminal, and `o list` previews it.

Added after 1.8.7. Older versions keep a `Text` key in the vault but list it as type `10` and cannot run
it, so update every machine that shares the vault.

## What it does not do

- It does not hide anything. Put passwords and tokens in `Data`.
- It never fills placeholders. Use [`Template`](/openertool/key-types/template/) for that.

## Example

```text
$ o add standup 'Daily at 10, room 4' -t Text
Key 'standup' added successfully!

$ o standup -r
Daily at 10, room 4
```

## Moving a note from `Data`

[`change-type`](/openertool/reference/commands/#changing-a-type) keeps the value and settings:

```bash
o change-type notes Text
```
