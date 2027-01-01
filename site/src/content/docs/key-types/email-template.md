---
title: EmailTemplate
description: Draft or send a templated email.
---

## What it does

Fills placeholders in a stored email, then either opens it as a draft in your mail program (`system`) or
**sends it** (`smtp`, `graph`).

## What it does not do

- It does not read your mail.
- It sends plain text only, not HTML.
- `system` does not send: you press send. It cannot attach files.
- It asks for no confirmation before sending with `smtp` or `graph`.

## Value

```json
{
  "to": "oncall@example.com",
  "cc": "",
  "bcc": "",
  "subject": "Alert: <level>",
  "body": "Details: <details>",
  "attachmentPath": "",
  "provider": "system"
}
```

Field names are camelCase. Separate several addresses with `,` or `;`. `provider` is `system` (default),
`smtp` or `graph`.

## Example

```bash
o add alert --from-file alert.json -t EmailTemplate
```

`-r` prints the filled body without sending anything:

```text
$ o alert level=P1 'details=disk full' -r
Details: disk full
```

`o alert level=P1 'details=disk full'` opens the draft. *(Drafting and sending were not run while writing
these docs.)*

## Use `name=value`

Each field is filled **on its own**, so a positional argument starts again in every field. `P1` here fills
`<level>` in the subject and also `<details>` in the body:

```text
$ o alert P1 'disk full' -r
Details: P1
```

## Providers

### system

Opens a `mailto:` link. Very long bodies may be cut off by the mail program or the operating system.

### smtp

```bash
o config set-provider smtp --server smtp.example.com --port 587 \
  --username me@example.com --password "<app password>"
```

`--server`, `--port`, `--username` and `--password` are required. `--username` is also the From address.
From 1.10.0 the connection is encrypted unless the server is on this computer (`localhost`, `127.0.0.1`,
`::1`); `--ssl` requires it there too. A server without STARTTLS is refused: `--no-ssl` sends to it in clear
text, password included. Earlier versions encrypt only with `--ssl`. The .NET mail client supports STARTTLS (usually port 587), not
implicit TLS on port 465. The settings are stored encrypted in the vault.

### graph (Microsoft 365)

Sign in once with a device code:

```bash
o config auth-graph
```

It asks for `Mail.Send`, `Calendars.ReadWrite` and `offline_access`. By default it uses the
Azure CLI's public client ID; your organisation may block that, in which case register your own app and use
`--client-id`.

Or use app (client credentials) access:

```bash
o config set-provider graph --tenant-id <id> --client-id <id> --client-secret <secret>
```

App access also needs a sender address, which is read from the SMTP `--username` setting, so configure
`set-provider smtp` as well.

## Common mistakes

- Positional arguments across subject and body (see above).
- Expecting `system` to attach `attachmentPath`: it only tells you the path.
- Running a `smtp` or `graph` key "to see what it looks like". Use `-r`.
- Passing the SMTP password or client secret on the command line leaves it in shell history; clear it.
