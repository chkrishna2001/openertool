---
title: "o jira PROJ-123: one command for every link, script, snippet and API you use daily"
published: true
description: "Opener is an open-source CLI that stores your links, scripts, snippets, REST calls and secrets in an encrypted file, and acts on them by name."
tags: cli, productivity, opensource, dotnet
cover_image: https://raw.githubusercontent.com/chkrishna2001/openertool/main/assets/demo.png
---
I kept the same things in too many places: ticket URLs in bookmarks, deploy commands in a notes file, API calls in an HTTP client, tokens in a password manager. So I built [Opener](https://github.com/chkrishna2001/openertool): you store a thing once under a name, and `o <name>` does the right thing with it.

```bash
o add jira 'https://jira.example.com/browse/{0}' -t WebPath
o jira PROJ-123          # opens the ticket in your browser
o jira PROJ-123 -r       # prints the URL instead
```

{% youtube nIbrgfqzYws %}

The release builds are native binaries for Windows, macOS and Linux, and it is MIT licensed.

## Install

With the .NET SDK:

```bash
dotnet tool install --global com.chirravuris.opener
```

Install scripts and standalone binaries are in the [README](https://github.com/chkrishna2001/openertool#-installation).

Two things to know before you copy commands:

- `-r` returns the value on stdout. Without it, `o` *acts*: opens, runs, copies or sends.
- The examples use bash quoting. They also work in PowerShell 7.3+; older PowerShell strips the double quotes inside JSON values.

## Links with placeholders

`{0}` takes positional arguments. `<name>` placeholders can have defaults and short aliases:

```bash
o add api 'https://api<env>.example.com/<region>/<user>' -t WebPath
o config set-url-aliases env d=-dev u=-uat p=
o config set-default-params user sam

o api d us -r            # https://api-dev.example.com/us/sam
o api region=eu u -r     # https://api-uat.example.com/eu/sam
```

## Scripts, with stored arguments

A `LocalPath` key holds a path plus arguments. Say you have a `scripts\deploy.ps1` that takes `-Env` and `-Port`:

```bash
o add deploy 'scripts\deploy.ps1 -Env <env> -Port <port>' -t LocalPath --default-params '{ "env": "dev", "port": "8080" }'
o deploy -r                  # scripts\deploy.ps1 -Env dev -Port 8080
o deploy prod port=9000      # runs it with -Env prod -Port 9000
```

A relative path like this one resolves from the folder you are in, so store an absolute path for daily use.

## Snippets that fill themselves in

```bash
o add greet 'Hi <name>, ticket {0} is ready' -t Template
o greet PROJ-123 name=Sam -r     # Hi Sam, ticket PROJ-123 is ready
```

A template (or a REST call) can pull in another key with `{{key:name}}`, so a token lives in exactly one place:

```bash
echo demo-token-not-real | o add apitoken --from-file -
o add curl-me 'curl -H "Authorization: Bearer {{key:apitoken}}" https://api.example.com/{0}' -t Template
o curl-me users -r
```

`--from-file -` reads the value from a pipe. For a real secret, pipe it from another command, or use `--from-clipboard`, so it stays out of your shell history.

## API calls, including "log in first"

A `Rest` key is JSON: one request, or a chain where a later step uses a value from an earlier response. Here I point it at a small local test server; swap in your own API.

```bash
o add ticket '{
  "steps": [
    { "url": "http://localhost:4815/login", "method": "POST",
      "extract": { "token": "access_token" } },
    { "url": "http://localhost:4815/tickets/{0}",
      "headers": { "Authorization": "Bearer {{token}}" } }
  ]
}' -t Rest

o ticket PROJ-123
```

```text
(1/2) POST http://localhost:4815/login
(1/2) Status: 200
(2/2) GET http://localhost:4815/tickets/PROJ-123
(2/2) Status: 200
{
   "id": "PROJ-123",
   "title": "Login page times out",
   "status": "In review"
}
```

Note that `-r` does not make a `Rest` key read-only: it still sends the request.

## Email drafts and calendar events

```bash
o add alert '{"to":"oncall@example.com","subject":"Alert: <level>","body":"Details: <details>"}' -t EmailTemplate
o alert level=P1 'details=disk full' -r      # preview the body

o add standup '{"subject":"Standup","body":"Daily sync","invitees":"team@example.com","durationMinutes":15,"startTime":"tomorrow 10:00"}' -t CalendarEvent
o standup -r                                 # preview the event
```

Without `-r`, the default `system` provider opens a draft in your mail client, or an `.ics` file in your calendar app. SMTP and Microsoft Graph are also available for email, and Graph for calendar events.

## Whole JSON documents

A `JsonData` key keeps a JSON value as it is, and masks it in the list:

```bash
o add appsettings '{"retries":3,"region":"eu"}' -t JsonData
o appsettings -r
```

## API keys for you and your AI agent

Every tool wants a key now: OpenAI, Anthropic, GitHub, dev.to. Instead of leaving them in `.env` files, shell profiles or chat messages, store each one once:

```bash
read -rs K; printf %s "$K" | o add openai-key --from-file -; unset K
read -rs K; printf %s "$K" | o add anthropic-key --from-file -; unset K
```

Then use it by name, without printing it:

```bash
OPENAI_API_KEY="$(o openai-key -r)" python app.py
ANTHROPIC_API_KEY="$(o anthropic-key -r)" python app.py
```

```powershell
$env:OPENAI_API_KEY = o openai-key -r; python app.py
```

Your AI agent can use your API keys the same way: tell it the key's name, not its value. It can still read any key under your account, so use keys with limited scope and spending caps.

## Also a secret store and a TOTP generator

The vault file is encrypted: DPAPI on Windows, a machine key on macOS and Linux, or AES-256-GCM with a password in portable mode.

```bash
o add demo-2fa JBSWY3DPEHPK3PXP -t Totp
o demo-2fa -r                                 # current 6-digit code
API_TOKEN="$(o apitoken -r)"                  # use a secret without printing it
o list                                        # Data, JsonData and Totp values are masked
```

Be clear about the limits. In the default mode, anything running as you can run `o` and read your keys. Keeping a 2FA seed beside the password it protects weakens the second factor, so use `Totp` for low-stakes accounts. `o view <key>` prints the full value, and `o list` does not mask the other key types, so don't write secrets inline in URLs.

## When you forget the name

```bash
o list -s api        # filter by name or description
o jir -s PROJ-123 -r # partial name, runs if only one key matches
o                    # searchable picker in a terminal
```

![Interactive picker](https://raw.githubusercontent.com/chkrishna2001/openertool/main/assets/demo/picker.gif)

## Sync and backup

Point it at a git remote you control. Only the encrypted vault file is pushed.

```bash
o config set-sync-remote git@git.example.com:you/opener-vault.git
o sync push
o sync status
o sync pull          # backs up the current vault first
o backup             # timestamped snapshot
```

To move keys without git, export a password-encrypted file and import it elsewhere. Importing updates keys with the same name. A password typed like this lands in your shell history, so choose how you run it.

```bash
o export vault-export.dat --password demo-only-password
o import vault-export.dat --password demo-only-password
```

A vault in the default mode is tied to the machine that wrote it. To open it on a second machine, switch to portable (password) mode first; see the [README](https://github.com/chkrishna2001/openertool#readme).

## If you use AI coding agents

```bash
o llms
```

This prints agent instructions that ship inside the binary: which commands are safe, what each key type does when run, and not to echo secrets.

## Try it

- Repo: https://github.com/chkrishna2001/openertool
- Docs: https://chkrishna2001.github.io/openertool/
- [One short clip per feature](https://github.com/chkrishna2001/openertool/tree/main/assets/demo)

It is a young project, so I'd like to hear what breaks or what's missing: [open an issue](https://github.com/chkrishna2001/openertool/issues). What is the first thing you would put behind a one-word command?
