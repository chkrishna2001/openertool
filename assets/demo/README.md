# Demo

Every clip shows real `o` output against a throwaway vault with made-up data.

The short overview is [`../demo.gif`](../demo.gif).

## Links and scripts
`WebPath` and `LocalPath`, with placeholders, aliases and defaults.

![WebPath and LocalPath](links.gif)

## Secrets, snippets and 2FA
`Data`, `JsonData`, `Template`, `{{key:name}}` and `Totp`.

![Data, JsonData, Template and Totp](values.gif)

## REST calls
A login-then-fetch chain, and a request that borrows a stored token.

![Rest](rest.gif)

## Email and calendar
`EmailTemplate` and `CalendarEvent` previews.

![EmailTemplate and CalendarEvent](email-calendar.gif)

## Search and picker

![Search and picker](picker.gif)

## Sync and backup

![Git sync and backup](sync.gif)

## For AI agents

![o llms](agents.gif)

## Re-rendering

Needs the .NET SDK, Node 20+, `ffmpeg` and `git`. Written and run on Windows: the
`LocalPath` clip runs a `.ps1` (a PowerShell window flashes by), and the font defaults
to Cascadia Mono (set `DEMO_FONT` to a `.ttf` elsewhere).

```bash
dotnet build Opener/Opener.csproj -c Release -f net10.0
cd assets/demo
npm ci
npm run render                    # everything
node render.mjs headline rest     # only these clips
```

`render.mjs` sets `OPENER_HOME` and `OPENER_DATA_DIR` inside `.work/`, so your own vault
is not touched. REST keys call a fake API it starts on `127.0.0.1:4815` (`DEMO_PORT` to
change), and sync pushes to a local bare repository. No command in it copies to your
clipboard, sends email or creates an event. `O_BIN` points it at another build of `o`.
