---
title: Key types
description: The ten key types and what happens when you run each.
---

Set the type with `-t` when you add a key. The default is `Data`. `update` changes the value, not the type:
use [`change-type`](/openertool/reference/commands/#changing-a-type) for that.

| Type | Value | `o <key>` | `o <key> -r` |
|---|---|---|---|
| [`WebPath`](/openertool/key-types/web-path/) | URL | opens the browser | prints the URL |
| [`LocalPath`](/openertool/key-types/local-path/) | path plus arguments | runs or opens it | prints the command text |
| [`Data`](/openertool/key-types/data/) | a secret | copies it | prints it |
| [`Text`](/openertool/key-types/text/) | plain text to read | copies it | prints it |
| [`JsonData`](/openertool/key-types/json-data/) | JSON | copies and pretty-prints it | prints it |
| [`Rest`](/openertool/key-types/rest/) | request JSON | sends the request | **still sends the request** |
| [`EmailTemplate`](/openertool/key-types/email-template/) | email JSON | drafts or sends an email | prints the body |
| [`CalendarEvent`](/openertool/key-types/calendar-event/) | event JSON | creates one event | prints subject, time, body |
| [`Totp`](/openertool/key-types/totp/) | 2FA seed | copies the current code | prints the code |
| [`Template`](/openertool/key-types/template/) | text | copies the filled text | prints the filled text |

Running a key **does something**: know its type first (`o list`). `-c` copies instead of opening or sending
for `WebPath`, `LocalPath`, `EmailTemplate` and `CalendarEvent`; it does not stop a `Rest` request.

## JSON values

`Rest`, `EmailTemplate` and `CalendarEvent` keys hold JSON. Write it to a file and load it with
[`--from-file`](/openertool/guides/large-values/). That works the same in every shell; typing JSON on the
command line does not. Windows PowerShell 5.1 strips the double quotes:

```text
PS> o add site '{"url":"https://example.com"}' -t Rest     # Windows PowerShell 5.1
Key 'site' added successfully!
# stored as {url:https://example.com}, which fails when run
```

The JSON is not checked when you add it, only when you run the key. The
[key builder](/openertool/reference/key-builder/) writes it for you.
