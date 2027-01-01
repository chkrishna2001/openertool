---
title: Totp
description: Generate the current 2FA code from a stored seed.
---

## What it does

Stores a TOTP seed and produces the current 6-digit code (RFC 6238, SHA-1, 30 seconds), as authenticator
apps do. The value is a base32 secret or an `otpauth://` URI, from which only the secret is kept.

It is a convenience for codes you need at the terminal. Keep banking and primary accounts in an
authenticator app.

## The seed is never displayed

From 1.10.0, `o` never displays a TOTP seed:

- `o view` and `o <key> -v` refuse for a `Totp` key, whether or not the output is a terminal.
  `--force-print` does not change that.
- [`change-type`](/openertool/reference/commands/#changing-a-type) does not turn a `Totp` key into another type.
- A `Template` or `Rest` key that points at a `Totp` key with `{{key:name}}` fails, and nothing is sent or copied.

`o <key>` and `-r` still give the current code. `export`, `import`, `backup` and sync still carry the seed,
so the key works on your other machines. If you need the seed again, for example to set up a phone, take it
from the site that issued it: `o` will not show it.

This holds within `o`'s own commands. It is not a sandbox: code running as you can decrypt the vault.
An older `o` reading the same vault still shows seeds, so update every machine that shares it.

## What it does not do

- No 8-digit codes, other periods or SHA-256/512: those settings in a URI are ignored, so such codes are wrong.
- No HOTP, no QR code scanning.
- It does not enroll the account; you still complete the site's setup.

## Example

`JBSWY3DPEHPK3PXP` is a public demo secret.

```text
$ o add gh-totp "otpauth://totp/Example:sam?secret=JBSWY3DPEHPK3PXP&issuer=Example" -t Totp
Key 'gh-totp' added successfully!

$ o gh-totp -r
909624
```

Your code will differ: it changes every 30 seconds. Without `-r` it prints `TOTP code copied to clipboard!`
and `Valid for ~Ns`. *(Copying was not run here.)*

A bad secret is refused:

```text
$ o add bad-totp 'abc!' -t Totp
Invalid TOTP secret: '!' is not a valid base32 character in the TOTP secret.
```

## Common mistakes

- **Keeping a password and its 2FA seed in the same vault.** Whoever opens the vault has both factors, so
  never do it for the email or git account that protects the vault itself.
- **Removing your authenticator app** before checking the codes work, or without saving recovery codes.
- **A wrong system clock** gives wrong codes.
- **Keeping no other copy of the recovery codes or seed.** `o` will not show the seed again.
