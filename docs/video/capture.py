"""Record real `o` runs through a Windows pseudo console into captures.json.

Usage:  py -3 docs/video/capture.py <path-to-o.exe>

Everything runs against a throwaway vault in a temp folder (OPENER_HOME and
OPENER_DATA_DIR), with fake data and a fake API on localhost. The clipboard is
saved and restored around the run (text only). Windows only, standard library only.
"""
import ctypes as C
import ctypes.wintypes as W
import http.server
import json
import os
import re
import shutil
import socket
import subprocess
import sys
import tempfile
import threading
import time

HERE = os.path.dirname(os.path.abspath(__file__))
COLS, ROWS = 96, 22
PORT = 8787
k32 = C.WinDLL("kernel32", use_last_error=True)


class COORD(C.Structure):
    _fields_ = [("X", W.SHORT), ("Y", W.SHORT)]


class STARTUPINFO(C.Structure):
    _fields_ = [("cb", W.DWORD), ("lpReserved", W.LPWSTR), ("lpDesktop", W.LPWSTR), ("lpTitle", W.LPWSTR),
                ("dwX", W.DWORD), ("dwY", W.DWORD), ("dwXSize", W.DWORD), ("dwYSize", W.DWORD),
                ("dwXCountChars", W.DWORD), ("dwYCountChars", W.DWORD), ("dwFillAttribute", W.DWORD),
                ("dwFlags", W.DWORD), ("wShowWindow", W.WORD), ("cbReserved2", W.WORD),
                ("lpReserved2", C.c_void_p), ("hStdInput", W.HANDLE), ("hStdOutput", W.HANDLE),
                ("hStdError", W.HANDLE)]


class STARTUPINFOEX(C.Structure):
    _fields_ = [("StartupInfo", STARTUPINFO), ("lpAttributeList", C.c_void_p)]


class PROCESS_INFORMATION(C.Structure):
    _fields_ = [("hProcess", W.HANDLE), ("hThread", W.HANDLE), ("dwProcessId", W.DWORD), ("dwThreadId", W.DWORD)]


k32.CreatePseudoConsole.argtypes = [COORD, W.HANDLE, W.HANDLE, W.DWORD, C.POINTER(C.c_void_p)]
k32.CreatePseudoConsole.restype = C.c_long
k32.ClosePseudoConsole.argtypes = [C.c_void_p]
k32.UpdateProcThreadAttribute.argtypes = [C.c_void_p, W.DWORD, C.c_size_t, C.c_void_p, C.c_size_t,
                                          C.c_void_p, C.c_void_p]


def run_pty(argv, env, cwd, keys=(), timeout=30):
    """Run argv under ConPTY. keys = [(delay_seconds, text)]. Returns [[t, chunk]], [[t, key]]."""
    in_r, in_w, out_r, out_w = W.HANDLE(), W.HANDLE(), W.HANDLE(), W.HANDLE()
    k32.CreatePipe(C.byref(in_r), C.byref(in_w), None, 0)
    k32.CreatePipe(C.byref(out_r), C.byref(out_w), None, 0)
    hpc = C.c_void_p()
    if k32.CreatePseudoConsole(COORD(COLS, ROWS), in_r, out_w, 0, C.byref(hpc)) != 0:
        raise OSError("CreatePseudoConsole failed")

    size = C.c_size_t()
    k32.InitializeProcThreadAttributeList(None, 1, 0, C.byref(size))
    attrs = C.create_string_buffer(size.value)
    k32.InitializeProcThreadAttributeList(attrs, 1, 0, C.byref(size))
    k32.UpdateProcThreadAttribute(attrs, 0, 0x00020016, hpc, C.sizeof(C.c_void_p), None, None)

    si = STARTUPINFOEX()
    si.StartupInfo.cb = C.sizeof(si)
    si.StartupInfo.dwFlags = 0x100  # STARTF_USESTDHANDLES with null handles: use the pseudo console
    si.lpAttributeList = C.cast(attrs, C.c_void_p)
    pi = PROCESS_INFORMATION()
    block = C.create_unicode_buffer("".join(f"{k}={v}\0" for k, v in env.items()) + "\0")
    cmd = C.create_unicode_buffer(subprocess.list2cmdline(argv))
    if not k32.CreateProcessW(argv[0], cmd, None, None, False, 0x00080000 | 0x400, block, cwd,
                              C.byref(si), C.byref(pi)):
        raise C.WinError(C.get_last_error())

    # drop our copies of the console's ends, or the reader never sees end of file
    k32.CloseHandle(in_r)
    k32.CloseHandle(out_w)
    chunks, sent, start = [], [], time.perf_counter()

    def reader():
        buf, n = C.create_string_buffer(65536), W.DWORD()
        while k32.ReadFile(out_r, buf, len(buf), C.byref(n), None) and n.value:
            chunks.append([time.perf_counter() - start, buf.raw[:n.value]])

    t = threading.Thread(target=reader, daemon=True)
    t.start()
    for delay, text in keys:
        time.sleep(delay)
        data, n = text.encode(), W.DWORD()
        sent.append([time.perf_counter() - start, text])
        k32.WriteFile(in_w, data, len(data), C.byref(n), None)
    if k32.WaitForSingleObject(pi.hProcess, int(timeout * 1000)) != 0:
        k32.TerminateProcess(pi.hProcess, 1)
        raise TimeoutError(f"{argv} did not exit")
    time.sleep(0.5)
    k32.ClosePseudoConsole(hpc)
    t.join(5)
    for h in (in_w, out_r, pi.hProcess, pi.hThread):
        k32.CloseHandle(h)

    # decode incrementally so a UTF-8 character split across reads survives
    import codecs
    dec = codecs.getincrementaldecoder("utf-8")("replace")
    return [[round(t, 3), dec.decode(b)] for t, b in chunks], [[round(t, 3), k] for t, k in sent]


class FakeApi(http.server.BaseHTTPRequestHandler):
    def log_message(self, *a):
        pass

    def reply(self, code, obj):
        body = json.dumps(obj).encode()
        self.send_response(code)
        self.send_header("Content-Type", "application/json")
        self.send_header("Content-Length", str(len(body)))
        self.end_headers()
        self.wfile.write(body)

    def do_POST(self):
        self.rfile.read(int(self.headers.get("Content-Length", 0)))
        self.reply(200, {"access_token": "demo-session-token"})

    def do_GET(self):
        auth = self.headers.get("Authorization", "")
        if self.path == "/tickets" and auth == "Bearer demo-session-token":
            self.reply(200, {"open": [{"id": "PROJ-123", "title": "Fix login redirect"},
                                      {"id": "PROJ-131", "title": "Add dark mode"}]})
        elif self.path == "/me" and auth == "Bearer demo-api-token-not-real":
            self.reply(200, {"user": "demo", "role": "developer"})
        else:
            self.reply(401, {"error": "unauthorized"})


DEPLOY_PS1 = r'''param([string]$target = "dev")
$lines = @(
  "Deploying to $target ...",
  "  [1/3] build    ok",
  "  [2/3] upload   ok",
  "  [3/3] restart  ok",
  "Done. $target is up to date."
)
$lines | Set-Content -Encoding utf8 (Join-Path $PSScriptRoot "deploy.log")
$lines
Start-Sleep -Milliseconds 300
'''


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    exe = os.path.abspath(sys.argv[1])
    work = tempfile.mkdtemp(prefix="o-video-")
    demo = os.path.join(work, "demo")
    os.makedirs(demo)
    env = dict(os.environ)
    env.update(OPENER_HOME=os.path.join(work, "home"), OPENER_DATA_DIR=os.path.join(work, "data"))
    env.pop("NO_COLOR", None)
    with open(os.path.join(demo, "deploy.ps1"), "w") as f:
        f.write(DEPLOY_PS1)

    # listen on both loopback addresses: with IPv4 only, "localhost" stalls on the IPv6 attempt
    class ServerV6(http.server.ThreadingHTTPServer):
        address_family = socket.AF_INET6

    servers = [http.server.ThreadingHTTPServer(("127.0.0.1", PORT), FakeApi), ServerV6(("::1", PORT), FakeApi)]
    for server in servers:
        threading.Thread(target=server.serve_forever, daemon=True).start()
    base = f"http://localhost:{PORT}"

    version = subprocess.run([exe, "--version"], env=env, capture_output=True, text=True).stdout.strip()
    out = {"version": version.split("+")[0], "cols": COLS, "rows": ROWS, "runs": {}}

    def run(name, *args, shown=None, keys=()):
        chunks, sent = run_pty([exe, *args], env, demo, keys)
        # drop window-title sequences: they carry local paths and are never drawn
        chunks = [[t, re.sub("\x1b\\][^\x07\x1b]*(\x07|\x1b\\\\)", "", c)] for t, c in chunks]
        cmd = shown or " ".join(["o", *[f'"{a}"' if " " in a or "{" in a else a for a in args]])
        out["runs"][name] = {"cmd": cmd, "chunks": chunks, "keys": sent}
        print(f"--- {name}: {cmd}\n" + "".join(c for _, c in chunks).replace("\x1b", "^["), flush=True)

    saved = subprocess.run(["powershell", "-NoProfile", "-Command",
                            "[Console]::OutputEncoding=[Text.Encoding]::UTF8; Get-Clipboard -Raw"],
                           capture_output=True).stdout.decode("utf-8", "replace")
    try:
        run("add", "add", "jira", "https://jira.example.com/browse/{0}", "-t", "WebPath")
        run("url", "jira", "PROJ-123", "-r")

        def add(key, value, kind):
            r = subprocess.run([exe, "add", key, value, "-t", kind], env=env, capture_output=True, text=True,
                               cwd=demo)
            if "added" not in r.stdout.lower():
                raise RuntimeError(f"add {key}: {r.stdout}{r.stderr}")

        add("deploy", r".\deploy.ps1", "LocalPath")
        add("githubtoken", "ghp_DEMO_not_a_real_token", "Data")
        add("github", "JBSWY3DPEHPK3PXP", "Totp")
        add("apitoken", "demo-api-token-not-real", "Data")
        add("tickets", json.dumps({"steps": [
            {"url": base + "/login", "method": "POST", "body": "{\"user\":\"demo\"}",
             "extract": {"token": "access_token"}},
            {"url": base + "/tickets", "headers": {"Authorization": "Bearer {{token}}"}}]}), "Rest")
        add("whoami", json.dumps({"url": base + "/me",
                                  "headers": {"Authorization": "Bearer {{key:apitoken}}"}}), "Rest")
        add("staging", json.dumps({"region": "us", "replicas": 2, "debug": False}), "JsonData")

        run("list", "list")
        log = os.path.join(demo, "deploy.log")
        run("script", "deploy", "staging")
        for _ in range(100):
            if os.path.exists(log) and os.path.getsize(log):
                break
            time.sleep(0.2)
        time.sleep(0.5)
        with open(log, encoding="utf-8-sig") as f:
            out["scriptWindow"] = f.read().splitlines()
        run("secret", "githubtoken")
        run("totp", "github", "-r")
        run("chain", "tickets")
        run("view", "view", "whoami")
        run("keyref", "whoami")
        # picker: move down twice, filter to "stag", press Enter
        run("picker", keys=[(2.0, "\x1b[B"), (0.5, "\x1b[B"), (0.8, "s"), (0.25, "t"), (0.25, "a"),
                            (0.25, "g"), (1.2, "\r")])
        llms = subprocess.run([exe, "llms"], env=env, capture_output=True, text=True, encoding="utf-8").stdout
        out["llms"] = llms.splitlines()
    finally:
        for server in servers:
            server.shutdown()
        subprocess.run(["powershell", "-NoProfile", "-Command",
                        "[Console]::InputEncoding=[Text.Encoding]::UTF8; "
                        "$t=[Console]::In.ReadToEnd(); if($t){Set-Clipboard -Value $t.TrimEnd(\"`r`n\")}else{Set-Clipboard -Value $null}"],
                       input=saved.encode("utf-8"))
        shutil.rmtree(work, ignore_errors=True)

    with open(os.path.join(HERE, "captures.json"), "w", encoding="utf-8") as f:
        json.dump(out, f, ensure_ascii=False, indent=1)
    with open(os.path.join(HERE, "captures.js"), "w", encoding="utf-8") as f:
        f.write("window.CAPTURES = " + json.dumps(out) + ";\n")
    os.remove(os.path.join(HERE, "captures.json"))


if __name__ == "__main__":
    main()
