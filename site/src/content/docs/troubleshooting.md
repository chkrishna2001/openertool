---
title: Troubleshooting
description: Error messages and what to do about them.
---

| You see | Cause and fix |
|---|---|
| `o: command not found` | Open a new terminal; check the [install folder](/openertool/install/) is on `PATH`. |
| `Key 'x' not found.` | `o list -s x`. Check `o config show` points at the vault you expect, and whether `OPENER_HOME` or `OPENER_DATA_DIR` is set. |
| `Key 'x' already exists. Use update command.` | `o update x ...`; `o change-type x <type>` changes its type. |
| `The vault is locked.` | Run `o list` in your own terminal and enter the password. In 1.8.2 this message can appear twice. |
| `Failed to decrypt data. Ensure you are running as the same user...` | A vault from another machine or user, or the wrong mode. For a pulled or copied password vault run `o config set-encryption portable`. |
| `Failed to decrypt. Invalid password or corrupted data.` | Wrong export or vault password. |
| `Unable to copy ... to clipboard` | Linux: install `xsel`; over SSH there may be no clipboard. Use `-r`. |
| Nothing opens (`WebPath`) | Linux: set up `xdg-open` and a default browser. Test with `-r`. |
| A program runs but shows nothing | `LocalPath` does not capture output, see [LocalPath](/openertool/key-types/local-path/#what-it-does-not-do). |
| `Rest Error: Expected depth to be zero...` or similar | The stored JSON is invalid, often from shell quoting. `o view x`, then `o update x --from-file x.json`. |
| `Chain aborted: step 1 failed with status ...` | The last line names the keys used; update the credential. For a `400`, check [quotes in passwords](/openertool/key-types/rest/#passwords-with-quotes-or-backslashes). |
| `Warning: No value provided for <x>` | Pass it, or set a default. HTML in a `Template` also counts as placeholders. |
| `Failed to read input in non-interactive mode` | Add `-y`, or run it in a terminal. |
| `Status: Conflict` | [Sync conflict](/openertool/vault/sync/#conflict). |
| `Push failed: To ...` | The remote has changes you do not have (a conflict), or you lack permission. Run `o sync status`. |
| `Not authenticated with Microsoft Graph.` | `o config auth-graph`. |
| SMTP sending fails | Check server and port; many providers need an app password. From 1.10.0 a server without STARTTLS is refused unless set up with `--no-ssl`. Port 465 is not supported. |
| A meeting at the wrong time | See [start times](/openertool/key-types/calendar-event/#start-times). |
| `Error saving keys to ...` or `Unable to write storage file at ...` | The storage folder cannot be created or written to. `o config set-location <path>`. |

Still stuck? Ask in [Discussions](https://github.com/chkrishna2001/openertool/discussions) with `o --version`,
your system and the message, and **no secrets**.
