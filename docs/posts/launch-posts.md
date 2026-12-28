# Launch drafts

Not posted. One community at a time, on different days; read each one's rules first.

## The ask (test, feedback, star)

Give a true, specific reason with each request. Ask for the test and feedback first; the star is optional and last. Never offer anything in return for a star.

> Could you please try `o` for five minutes? I have used it my own way for 14 years, so I can't see where a new user gets stuck. Tell me the first thing that tripped you up: https://github.com/chkrishna2001/openertool/discussions
>
> If you find it useful, a star helps, because it makes other developers more likely to find it and trust it enough to try.

Use it in direct messages, the pinned Discussion and r/commandline. On Show HN, ask for feedback only: no star or upvote request.

## Show HN

Post Tue-Thu, about 7-9am US Eastern. Link the GitHub repo. Stay to answer. Do not ask for upvotes.

Title: `Show HN: Opener – one command (o) for every link, secret, script and API you use daily`

First comment: write it in your own words. Points to cover:

- Open with: you have used this, in one form or another, for 14 years and finally decided to open source it. Leave jobs and employers out.
- The problem: ticket URLs in bookmarks, deploy commands in a notes file, API calls in an HTTP client, tokens in a password manager.
- `o jira PROJ-123` opens the ticket. One name, and `o <name>` opens, runs, copies or sends.
- Agents and scripts can use a secret by name: `$(o openai-key -r)` passes it straight into the command that needs it. `-r` on its own prints the value, so an agent that runs it bare does see it.
- What it does not protect against: anything running as your user can read the vault through `o`.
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
