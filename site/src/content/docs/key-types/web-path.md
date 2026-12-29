---
title: WebPath
description: Open long URLs by a short name, with arguments.
---

## What it does

Fills in any [placeholders](/openertool/guides/placeholders/) and opens the result with your system's
default handler (the browser for `http` and `https`).

## What it does not do

- It does not check that the URL is valid or reachable.
- It does **not** URL-encode your arguments. Spaces and `&` go in as typed.
- It does not send headers or log you in. For API calls use [`Rest`](/openertool/key-types/rest/).

## Example

```text
$ o add jira "https://your-company.atlassian.net/browse/{0}" -t WebPath
Key 'jira' added successfully!

$ o jira PROJ-123 -r
https://your-company.atlassian.net/browse/PROJ-123
```

Without `-r`, `o jira PROJ-123` opens that page. `-c` copies the URL instead.

Named placeholders with short aliases and a default:

```bash
o add api "https://api<env>.example.com/<region>/<user>" -t WebPath \
  --url-aliases '{"env":{"d":"-dev","u":"-uat","p":""}}' \
  --default-params '{"user":"sam"}'
```

```text
$ o api d us -r
https://api-dev.example.com/us/sam

$ o api region=us env=u -r
https://api-uat.example.com/us/sam

$ o api p us -r
https://api.example.com/us/sam
```

In Windows PowerShell, pass the two JSON options as [files](/openertool/guides/placeholders/#aliases-and-defaults).

## Common mistakes

- **Forgetting an argument.** You get a warning and the placeholder stays in the URL:

  ```text
  $ o jira -r
  Warning: Some indexed placeholders were missing input values and were left unresolved.
  https://your-company.atlassian.net/browse/{0}
  ```

- **An argument containing `=`** is read as `name=value`, so it does not fill `{0}`:

  ```text
  $ o search a=b -r
  Warning: Some indexed placeholders were missing input values and were left unresolved.
  https://example.com/search?q={0}
  ```

- **Expecting encoding.** `o search 'hello world' -r` prints `https://example.com/search?q=hello world`.
  Encode it yourself if the site needs it.
- **Leaving the URL unquoted** when adding it: `&`, `<` and `>` mean something to your shell.
