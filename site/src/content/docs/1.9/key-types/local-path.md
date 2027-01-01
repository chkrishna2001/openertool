---
title: LocalPath
description: Run a program or script, or open a file or folder.
slug: 1.9/key-types/local-path
---

## What it does

Runs the stored program or script, or opens the stored file or folder with its default application.
The value is a path, optionally followed by arguments.

## What it does not do

* It does **not** wait for the program, show its output in your terminal or return its exit code. On
  Windows a console program gets its own window, which closes when it finishes.
* It is not a shell. Pipes, `>`, `&&` and variables in the value are not interpreted. Put those in a script.
* It does not sandbox anything. The program runs as you.

## Example

A Windows batch file at `C:\tools\my tool.cmd` that records its arguments:

```bat
@echo off
echo %* > "%~dp0out.txt"
```

```powershell
o add ff 'C:\tools\my tool.cmd --port <port>' -t LocalPath --default-params '{ "port": "9339" }'
```

```text
$ o ff -r
"C:\tools\my tool.cmd" --port 9339

$ o ff port=9400 -r
"C:\tools\my tool.cmd" --port 9400
```

`-r` shows the filled command, without any extra arguments that would be appended.

Running it (no `-r`) starts the program. `out.txt` then holds:

| Command | Arguments the program received |
|---|---|
| `o ff` | `--port 9339` |
| `o ff -private` | `--port 9339 -private` |
| `o ff 9400 -private` | `--port 9400 -private` |

In Windows PowerShell 5.1, give `--default-params` a JSON file path.

## How the value is split

1. A value starting with `"` is split at spaces outside quotes (`""` inside quotes is a literal quote).
2. A value that exists on disk is one path, spaces and all.
3. Otherwise the longest leading part that is an existing file is the path, so
   `C:\Program Files\...\app.exe --flag` needs no quotes.
4. Otherwise a bare command name found through `PATH` is split from its arguments (`code --new-window`).

## Arguments

Positional arguments fill placeholders only until the first argument that starts with `-`. Everything left
over is appended after the stored arguments. `o` reads its own flags (`-r -c -s -e -v -h`) first; put `--`
before them to pass them to the program:

```bash
o ff2 -- -h            # the program receives -h
```

From PowerShell write `'--'`.

## Scripts, folders and elevation

* A `.ps1` file runs with `pwsh` (or `powershell`) using `-NoProfile -ExecutionPolicy Bypass -File`.
* A folder path opens in your file manager.
* `-e` when **running** (`o hosts -e`) or when **adding** (`o add hosts <path> -t LocalPath -e`) runs it
  elevated: a UAC prompt on Windows, `sudo` on Linux and macOS. If elevation fails, it is not retried
  without it. *(Elevation was not run while writing these docs.)*
* On Linux and macOS a script needs the execute bit and a `#!` line, otherwise it is opened like a document.

## Common mistakes

* **Expecting output in your terminal.** Store the command as a [`Template`](/openertool/1.9/key-types/template/)
  and run it yourself if you need the output, for example `bash -c "$(o mycmd -r)"`.
* **Storing a path that does not exist yet** with unquoted spaces: rule 3 cannot find the file.
* **A vault shared between machines** with paths that exist on only one of them.
