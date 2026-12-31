---
title: Install
description: Every way to install Opener, where it puts files, and how to update
  or remove it.
slug: 1.8/install
---

Every method gives you the command `o`. Pick one, so you do not end up with two copies on your `PATH`.

## Install script

Downloads the latest release binary and checks it against the release's `SHA256SUMS`.

Windows (PowerShell):

```powershell
powershell -c "irm https://chkrishna2001.github.io/openertool/install.ps1 | iex"
```

This installs `o.exe` in `%USERPROFILE%\.opener` and adds that folder to your user `PATH`. Open a new
terminal if `o` is not found.

macOS and Linux:

```bash
curl -fsSL https://chkrishna2001.github.io/openertool/install.sh | sh
```

This installs `o` in `/usr/local/bin` if you can write there, otherwise in `~/.local/bin` (and tells you
to add that to your `PATH`).

You can read the scripts before running them: [install.ps1](https://chkrishna2001.github.io/openertool/install.ps1),
[install.sh](https://chkrishna2001.github.io/openertool/install.sh).

## Homebrew (macOS and Linux)

```bash
brew tap chkrishna2001/openertool https://github.com/chkrishna2001/openertool
brew trust chkrishna2001/openertool
brew install chkrishna2001/openertool/opener
```

## Scoop (Windows)

```powershell
scoop bucket add openertool https://github.com/chkrishna2001/openertool
scoop install openertool/opener
```

## .NET global tool

Needs the .NET 8 or .NET 10 SDK.

```bash
dotnet tool install --global com.chirravuris.opener
```

## Manual download

Get the archive for your system from [GitHub Releases](https://github.com/chkrishna2001/openertool/releases),
check it against `SHA256SUMS`, extract `o` and put it somewhere on your `PATH`.

| System | File |
|---|---|
| Windows x64 / ARM64 | `opener-windows-x64.zip` / `opener-windows-arm64.zip` |
| Linux x64 / ARM64 | `opener-linux-x64.tar.gz` / `opener-linux-arm64.tar.gz` |
| macOS Intel / Apple silicon | `opener-darwin-x64.tar.gz` / `opener-darwin-arm64.tar.gz` |

## System requirements

* **Linux binaries** need glibc 2.35 or newer (Ubuntu 22.04 and later). RHEL 9 ships 2.34, which is older:
  use the .NET tool there.
* **Linux clipboard** needs `xsel`. Without it, commands that copy fail; `-r` still works.
* **Linux opening** URLs and files uses `xdg-open`.
* **git** is needed only for [vault sync](/openertool/1.8/vault/sync/).

## Check it works

```text
$ o --version
1.8.7+<commit>
```

## Update

Run the install script again, or `brew upgrade opener`, `scoop update opener`,
`dotnet tool update --global com.chirravuris.opener`.

## Uninstall

Remove the program the same way you added it (`brew uninstall`, `scoop uninstall`,
`dotnet tool uninstall --global com.chirravuris.opener`, or delete the `o` binary).

Your data is separate and stays behind:

| What | Where |
|---|---|
| Vault (your keys) | Windows `%LOCALAPPDATA%\Opener\`, Linux `~/.local/share/Opener/`, macOS `~/Library/Application Support/Opener/` |
| Settings, sync copy, and on Linux/macOS the local-mode key | `~/.opener/` (`%USERPROFILE%\.opener\` on Windows) |

:::danger
On Linux and macOS, `~/.opener/.machine_key` is what decrypts a local-mode vault. Delete it and the vault
cannot be opened again. On Windows the script installs `o.exe` into the same folder as your settings, so
delete only `o.exe` if you plan to reinstall. [Export](/openertool/1.8/vault/backup/) first if in doubt.
:::
