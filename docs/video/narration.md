# YouTube video: script, title and chapters

The recorded voice-over text is `narration.txt`; the table below is the earlier planning draft.

One video, a little over 3 minutes. Times are targets; the final timing follows the recorded voice.
Sync is explained, not demonstrated. The explanation comes from the README and source; it has not been run.

| Time | On screen | Narration |
|---|---|---|
| **Hook** 0:00 | `o jira PROJ-123` typed large | What if opening a ticket, running a deploy script or calling an API all took one short command? |
| **Problem** 0:08 | New: a link, a script, a token and a curl command drifting apart in bookmarks, folders, a notes file, shell history | Think about where your daily tools live. The ticket link is in your bookmarks. The deploy script is in some folder. The token is in a notes file, and that long curl command is somewhere in your shell history. Each time, you stop working and go looking. And the secrets often sit in plain text. |
| **Solution** 0:32 | New: the four items fly into one vault; "Opener" title | Opener is a free, open-source command line tool that keeps all of them in one encrypted vault. You save something once, give it a name, and type `o` and the name. It doesn't just hand the value back. It acts on it. |
| **Demo 1: open and run** 0:47 | URL, script | Save a URL with a blank in it, and fill the blank when you call it. Point a name at a script, and it runs, with your arguments passed along. |
| **Demo 2: secrets** 1:02 | List, copy, TOTP | Secrets are encrypted on your machine, and masked when you list them. Copy a token without it ever appearing on screen. It can generate your two-factor codes too. |
| **How safe** 1:15 | New: one locked file; lock, key and password graphic | So how is it stored? Your whole vault is one encrypted file. On Windows it's locked to your user account. On macOS and Linux it uses a key file on your machine. Either way it only opens on that computer. Want it elsewhere? Switch to a password, and it's encrypted with AES-256. This protects the file. It doesn't protect you from programs already running as you. |
| **Demo 3: APIs** 1:45 | Rest chain, `{{key:name}}` | For APIs, one name can log in, take the token from the response, and use it in the next call. And because requests refer to a stored secret by name, you change a token in one place. |
| **Daily use** 2:01 | Picker, `o llms` | Forgot what you called something? Type `o` on its own and search. If you work with a coding agent, `o llms` tells it how to use the vault safely. |
| **Backup and sync** 2:15 | New diagram: your laptop, a private GitHub repository, a second computer; arrows labelled `o sync push` and `o sync pull` | You can back up your vault to a private GitHub repository, and use it on another computer. Switch to a password first, because the default vault only opens on the computer that made it. Then push from one machine and pull on the other. GitHub only ever sees the encrypted file. Auto-sync can push every change for you, but pulling is up to you, and if both machines changed, you choose which copy to keep. The setup commands are in the README. |
| **Call to action** 3:00 | Closing card with install commands | Opener runs on Windows, macOS and Linux, and installs with one line. Save the link you open most, and tell me what's missing. It's on GitHub, at chkrishna2001, slash openertool. |

## YouTube title and description (draft)

**Title:** Stop hunting for links, scripts and tokens: one CLI command for all of them

**Description:** Opener (`o`) is a free, open-source key vault for your terminal that acts on what it stores.
Code and install: https://github.com/chkrishna2001/openertool

**Chapters** (paste into the description, then correct to the final timing)

```
0:00 The problem
0:27 What Opener does
0:42 Demo: links and scripts
0:51 Demo: secrets
1:02 How your data is stored
1:29 Demo: APIs
1:51 Back up and sync
2:20 Get it
```
