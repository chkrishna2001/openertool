---
title: Totp
description: Generate the current 2FA code from a stored seed.
slug: 1.9/key-types/totp
---

## What it does

Stores a TOTP seed and produces the current 6-digit code (RFC 6238, SHA-1, 30 seconds), as authenticator
apps do. The value is a base32 secret or an `otpauth://` URI, from which only the secret is kept.

It is a convenience for codes you need at the terminal. Keep banking and primary accounts in an
authenticator app.

## What it does not do

* No 8-digit codes, other periods or SHA-256/512: those settings in a URI are ignored, so such codes are wrong.
* No HOTP, no QR code scanning.
* It does not enroll the account; you still complete the site's setup.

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

* **Keeping a password and its 2FA seed in the same vault.** Whoever opens the vault has both factors, so
  never do it for the email or git account that protects the vault itself.
* **Removing your authenticator app** before checking the codes work, or without saving recovery codes.
* **A wrong system clock** gives wrong codes.
* `o view` and `o gh-totp -v` show the seed itself. In a terminal they need `--force-print` (from 1.9.0);
  the code from `-r` always prints.
