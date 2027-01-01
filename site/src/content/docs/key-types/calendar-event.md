---
title: CalendarEvent
description: Create one new calendar event from a template. It does not read or sync your calendar.
---

:::caution[This creates one new event. It does not read or sync a calendar.]
Each run makes a **new** event: an `.ics` file for the `system` provider, or a Microsoft Graph request for
`graph`. Opener never reads your calendar, checks for conflicts, updates or deletes an event. Running the key
twice creates two events.
:::

## What it does

- `system` (default): writes an `.ics` file to a private folder in your temp folder and opens it, so your calendar app can
  import it. Whether it is saved and whether invitations go out is up to that app.
- `graph`: creates the event directly in your Microsoft 365 calendar. Listed invitees are added as required
  attendees, so **expect them to be invited**.

## What it does not do

- No calendar reading or sync, no recurring events, no time-zone field (times are your machine's local time).
- No Teams or other online meeting is created. The `.ics` location reads `Online Meeting`; the Graph
  location reads `Teams Meeting`, which is only a label.
- No confirmation before creating.

## Value

```json
{
  "subject": "Standup <team>",
  "body": "Daily standup",
  "invitees": "a@example.com,b@example.com",
  "durationMinutes": 15,
  "availability": "busy",
  "provider": "system",
  "startTime": "tomorrow 10:00"
}
```

`availability` is `busy` (default), `free`, `tentative` or `oof`; in `.ics` files only `free` differs from
the rest. `durationMinutes` defaults to 30. Placeholders work in `subject`, `body`, `invitees` and
`startTime`; as with email, use `name=value`, because each field is filled on its own.

## Example

```bash
o add standup --from-file standup.json -t CalendarEvent
```

`-r` prints the filled text and creates nothing:

```text
$ o standup team=core -r
Standup core (tomorrow 10:00) - Daily standup
```

`-r` shows `startTime` as written, not the date it turns into. `o standup team=core` prints the subject and
the calculated start and end, then creates the event. *(Creating events was not run while writing these
docs.)* For `graph`, sign in as described for [email](/openertool/key-types/email-template/#graph-microsoft-365).

## Start times

These results come from the program's time parser, with "now" set to Tuesday 2026-12-29 14:20:

| `startTime` | Becomes |
|---|---|
| empty | Tue 29 Dec 15:00 (next full hour) |
| `today 3pm` | Tue 29 Dec 15:00 |
| `10am` | Tue 29 Dec 10:00 |
| `tomorrow` | Wed 30 Dec 10:00 |
| `tomorrow 10am` | Wed 30 Dec 10:00 |
| `friday` | Fri 1 Jan 10:00 |
| `tuesday 9am` | Tue 5 Jan 09:00 (never today) |
| `next monday 10:30` | Mon 4 Jan 10:30 |
| `2027-01-15 09:30` | Fri 15 Jan 09:30 |

:::danger[Text it does not understand does not cause an error]
| `startTime` | Becomes |
|---|---|
| `tomorrow at 3` | Wed 30 Dec **03:00** |
| `in 2 hours` | Tue 29 Dec **02:00**, in the past |
| `next week` | Tue 29 Dec **10:00**, today |

Use `am`/`pm` or 24-hour times, and read the printed time after running.
:::

## Common mistakes

- Expecting it to sync or show your calendar. It only creates.
- Relative phrases like the three above.
- Line breaks in `subject` or `body` with `system`: they are written into the `.ics` file unescaped and can
  break it. Keep them on one line.
- The `.ics` files, including invitee addresses, stay until a calendar event is run more than a day later.
  Files written before 1.10.0 are not removed.
