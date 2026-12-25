<!--
Medium draft. Paste the rendered view into Medium's editor (it does not import raw
Markdown), and upload the GIFs there as images.
Suggested topics: Programming, Software Development, Productivity, Command Line, Open Source
-->

# The small search you do all day

## Every developer has a private map of where things live. I turned mine into one command.

![Four o commands: a link, a snippet, an API call and a 2FA code](../../assets/hero.png)

Someone asks about a ticket. You know it exists. You know the number. What you need is the URL, so you open a new tab, start typing, and hope the browser remembers. It offers you the sprint board, an old search, and a page from the wrong project.

Then you need the deploy command. It is in a notes file, or in your shell history, or in a chat message from a colleague. Then a token, which is in the password manager. Then the health check, which is saved in an HTTP client you have to wait for. Then the 2FA code, on your phone, in the other room.

None of this is hard. That is why it never gets fixed. Each lookup costs a few seconds and a little attention, too little to complain about and too frequent to ignore.

We all carry a private map of where things live. The trouble is that it has a different legend for every kind of thing.

## Name it once

I wanted the opposite: one place, one verb. So I built Opener, a command-line tool whose entire name, when you type it, is `o`.

You tell it something once:

```bash
o add jira 'https://jira.example.com/browse/{0}' -t WebPath
```

From then on the ticket is three words away:

```bash
o jira PROJ-123
```

Your browser opens on it. No tab, no autocomplete, no guessing.

https://youtu.be/nIbrgfqzYws

## The name matters more than the storage

Plenty of tools can store a string. What makes the difference is that a name can *do* something, and what it does depends on what you stored.

A link opens. A script runs, with the arguments you always forget. A snippet fills in its blanks:

```bash
o add greet 'Hi <name>, ticket {0} is ready' -t Template
o greet PROJ-123 name=Sam -r
```

```text
Hi Sam, ticket PROJ-123 is ready
```

An API call that needs a login first becomes a single word, because the first request can hand its token to the second. An email you write every week becomes a template that opens as a draft. The standup invite you recreate by hand knows what "tomorrow 10:00" means.

The habit to build is a small one: the second time you look something up, give it a name. If you later forget the name, type `o` on its own and search.

## And yes, the secrets

A tool that holds your links and scripts ends up being asked to hold your tokens too, so it had better take that seriously.

Everything sits in one encrypted file on your machine. There is no account and no Opener server. Secrets are masked when you list them, another command can borrow one without it ever appearing on screen, and it can generate the 6-digit 2FA codes that used to send you looking for your phone:

```bash
o add demo-2fa JBSWY3DPEHPK3PXP -t Totp
o demo-2fa -r
```

Convenience has a price, and you should know it before you move in. In the default mode, anything running under your user account can ask `o` for your keys. And if you keep a password and its 2FA seed in the same vault, you have folded two locks into one. I would keep the codes for internal tools there, not the ones for your main email.

If you work on more than one machine, you can sync the encrypted file through a git repository you own, after switching to password-based encryption so the other machine can read it. Git sees ciphertext and nothing else. For the day something goes wrong, one command takes a timestamped backup, and another exports your keys to a password-protected file you can import elsewhere.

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

## A new kind of user

There is one more reader of your private map now: the AI agent working in your terminal. It also needs to know where things are, and it should not be pasting your tokens into a chat to find out.

So the tool carries its own instructions. `o llms` prints what each kind of key does when run, which commands are safe to try, and the rule that a secret is passed straight to whatever needs it, never shown. Instructions are not a sandbox, but they beat an agent guessing.

## Start with one thing

Don't migrate your life into it on day one. Pick the single thing you look up most, the one you could find with your eyes closed and still resent finding. Give it a short name.

Opener is free, open source (MIT) and runs on Windows, macOS and Linux. Install instructions and the code are on [GitHub](https://github.com/chkrishna2001/openertool). It is young, and if it breaks or misses the thing you need, I would like to know.

What would you name first?
