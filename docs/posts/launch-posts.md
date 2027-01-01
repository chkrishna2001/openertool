# Launch drafts

Not posted. One community at a time, on different days; read each one's rules first.

## The ask (test and feedback)

Do not ask for stars or upvotes anywhere. Ask for one small thing, with a true reason.

> Could you please try `o` with one link you open often (no secrets needed)? I have used it my own way for 14 years, so I can't see where a new user gets stuck. Tell me the first thing that tripped you up: https://github.com/chkrishna2001/openertool/discussions

For direct messages and the pinned Discussion. Not for Hacker News (see below).

## Getting people to try it

- Trust is the likely barrier for a new secrets tool. Lead with a use that needs no secret (a link), then secrets.
- Say what it protects first, then plainly and once what it does not, and, if it is true, that it has had no independent security review.
- Ask a few developers one at a time and fix what stops each one before posting widely.
- Stay to answer every comment; post again only for a real milestone.
- HN bans generated or AI-edited text in posts and comments: write the Show HN title and every reply by hand, using the points below only as a reminder. https://news.ycombinator.com/newsguidelines.html
- Show HN must be easy to try without signups, and friends must not be asked to upvote or comment. https://news.ycombinator.com/showhn.html

## Show HN

Post Tue-Thu, about 7-9am US Eastern. Link the GitHub repo. Stay to answer. Do not ask for upvotes.

Title: `Show HN: Opener – one command (o) for every link, secret, script and API you use daily`

First comment: write it in your own words. Points to cover:

- Open with: you have used this, in one form or another, for 14 years and finally decided to open source it. Leave jobs and employers out.
- The problem: ticket URLs in bookmarks, deploy commands in a notes file, API calls in an HTTP client, tokens in a password manager.
- `o jira PROJ-123` opens the ticket. One name, and `o <name>` opens, runs, copies or sends.
- What protects a secret: the vault is encrypted at rest; agents and scripts use it by name (`$(o openai-key -r)` passes it straight into the command that needs it); `o` won't print it to your terminal by accident; `o list` does not show `Data` values (other types show a preview).
- The limit, once: it is not a sandbox against code running as you, and neither are `.env` files or shell history. An agent that captures output sees what `-r` and `view` print. No independent security review.
- MIT, native binaries for Windows, macOS and Linux, no account, no server, no telemetry.
- macOS: say what you actually tested.
- Ask: what would you store in it, and what stops you trusting it with secrets?

## r/commandline

Title: `I built a one-letter CLI vault and launcher, feedback wanted`

Attach `assets/demo.gif`. Say it is your own project. Reply to every comment.

## r/dotnet

Angle: a Native AOT .NET CLI, also installable with `dotnet tool install --global com.chirravuris.opener`, DPAPI on Windows. Say what was awkward about AOT.

## GitHub Discussion (pin it)

Title: `Would you use this?`

> Tell me your OS, what you would store in `o`, and what stops you. If you installed it, where did you get stuck on the first run? Please do not paste any secrets.

## Ask 5-10 developers directly

> I made a small CLI called Opener (`o`). Could you install it and tell me the first place you got stuck? https://github.com/chkrishna2001/openertool
