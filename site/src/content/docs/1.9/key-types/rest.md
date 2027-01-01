---
title: Rest
description: Stored HTTP requests, including login-then-call chains.
slug: 1.9/key-types/rest
---

## What it does

Sends the stored HTTP request, or a chain of requests, then prints each step's method, URL and status
followed by the last response body.

## What shows on screen

`Rest` keys are not covered by the [terminal guard](/openertool/1.9/vault/security/#printing-in-a-terminal):

* `{{key:name}}` is stored, viewed and printed as written, so it exposes nothing. Keep tokens in a
  `Data` key and refer to them.
* A token typed literally into a `Rest` key is shown by `view`, `o list` and, in a URL, every run.
* The response is printed, so a token or login request puts the token on screen. Capture or redirect
  the output if that matters.

## What it does not do

* `-r` and `-c` do not stop it: **a `Rest` key always sends**.
* It does not print only the body. Method, URL and status lines go to stdout too.
* The response is formatted for the screen, and long lines are wrapped. Do not parse it: when piped, a long
  JSON string can be broken across lines. For scripts, store the token with Opener and call `curl` or
  `Invoke-RestMethod` yourself.
* No file upload, cookies, retries, custom timeout or saved responses.
* It does not refresh tokens for you, except by logging in again in a chain.

## Try it with a local API

The examples use [demo-api.mjs](https://chkrishna2001.github.io/openertool/demo-api.mjs), a small server that
listens only on your machine. Download it and run `node demo-api.mjs` in another terminal.

## One request

`user.json`:

```json
{ "url": "http://127.0.0.1:8765/users/{0}", "method": "GET" }
```

```text
$ o add api-user --from-file user.json -t Rest
Key 'api-user' added successfully! File contents were copied into the vault; later edits to the file don't change the key.

$ o api-user sam
GET http://127.0.0.1:8765/users/sam
Status: 200
{
   "login": "sam",
   "id": 42
}
```

## Fields

| Field | Meaning |
|---|---|
| `url` | Required. Takes `{0}` and `<name>` arguments. |
| `method` | Default `GET`. |
| `headers` | Object of name to value. |
| `body` | A string. Sent as `application/json` unless you set a `Content-Type` header. |
| `params` | `true` to fill arguments in `headers` and `body` too. Default `false`. |
| `extract` | In a chain: variable name to response path. |
| `steps` | An array of requests, instead of a single one. |

## Chains: `steps` and `extract`

Log in, read the account, then fetch its first project. Keep the password in its own `Data` key and
refer to it with [`{{key:name}}`](/openertool/1.9/guides/key-references/).

```bash
o add api-password --from-clipboard      # here the password is: demo-password
```

`project.json`:

```json
{
  "steps": [
    { "url": "http://127.0.0.1:8765/login", "method": "POST",
      "body": "{\"user\":\"sam\",\"password\":\"{{key:api-password}}\"}",
      "extract": { "token": "data.token" } },
    { "url": "http://127.0.0.1:8765/me",
      "headers": { "Authorization": "Bearer {{token}}" },
      "extract": { "project": "projects[0].id" } },
    { "url": "http://127.0.0.1:8765/projects/{{project}}",
      "headers": { "Authorization": "Bearer {{token}}" } }
  ]
}
```

```text
$ o add my-project --from-file project.json -t Rest
$ o my-project
(1/3) POST http://127.0.0.1:8765/login
(1/3) Status: 200
(2/3) GET http://127.0.0.1:8765/me
(2/3) Status: 200
(3/3) GET http://127.0.0.1:8765/projects/p-7
(3/3) Status: 200
{
   "id": "p-7",
   "open": 3
}
```

An `extract` path is dot-separated property names, each optionally with one index: `data.token`,
`projects[0].id`. It is not full JSONPath, and it cannot start at a top-level array.

## Passwords with quotes or backslashes

`{{key:name}}` and `{{var}}` values are inserted **exactly as stored, without JSON escaping**. A password
such as `s3cr3t"pw` therefore produces a broken body:

```text
$ o my-project
(1/3) POST http://127.0.0.1:8765/login
(1/3) Status: 400
Chain aborted: step 1 failed with status 400.
Keys used: my-project -> api-password
```

Store the JSON-escaped form instead (`s3cr3t\"pw`; a backslash as `\\`), in a key used for JSON bodies:

```bash
o update api-password 's3cr3t\"pw'
```

## Failed steps

A non-final step with an error status stops the chain. The exit code is non-zero, and the last line names
the keys that were read, never their values:

```text
$ o my-project            # with a wrong password
(1/3) POST http://127.0.0.1:8765/login
(1/3) Status: 401
Chain aborted: step 1 failed with status 401.
Keys used: my-project -> api-password
```

A failed **last** step still prints the response body:

```text
$ o missing-page
GET http://127.0.0.1:8765/nope
Status: 404
Request failed with status 404.
{
   "error": "not found"
}
Keys used: missing-page
```

A missing `extract` path is only a warning; the next step then sends the literal `{{token}}` and usually fails:

```text
Warning: Could not extract 'token' using path 'data.nope' from step 1's response.
```

## Arguments in headers and body: `params`

`create.json`:

```json
{ "url": "http://127.0.0.1:8765/{0}/users", "method": "POST",
  "headers": { "X-Request-Id": "{1}" },
  "body": "{\"name\":\"<name>\"}",
  "params": true }
```

```text
$ o create-user acme req-7 'name=Sam "S" Lee'
POST http://127.0.0.1:8765/acme/users
Status: 201
{
   "path": "/acme/users",
   "received": {
      "name": "Sam \"S\" Lee"
   },
   "requestId": "req-7"
}
```

Without `"params": true`, the server receives `<name>` and `{1}` literally. Put `params` next to `steps` to
turn it on for every step. It is off by default so XML tags in bodies stay as written.

Arguments are assigned once for the whole request, across url, headers, body and all steps. What you type
on the command line is:

* percent-encoded in the URL path and query (`a/b?c` becomes `a%2Fb%3Fc`); `.` and `..` are refused in the path,
* refused in the host part if it contains `/ \ ? # @`,
* escaped in bodies to match the `Content-Type` (JSON, XML or form-urlencoded),
* inserted as typed into headers.

A URL that *starts* with a placeholder takes the base URL as typed, and stored aliases and defaults are
never encoded.

## Common mistakes

* **Typing a token into the URL** itself: it is printed with every run. Store it in a `Data` key and
  refer to it with `{{key:...}}`, which is printed as written (from 1.8.7).
* **Inlining secrets** in the JSON: `o list` shows the start of a `Rest` value unmasked.
* **Writing `{{api-password}}`** instead of `{{key:api-password}}`: the first means a chain variable.
* **Typing the JSON inline** and fighting shell quoting. Use `--from-file`.
* **Invalid JSON** is accepted by `add` and fails at run time with `Rest Error: ...`.
