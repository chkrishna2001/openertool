// Render scene.html to an MP4 with a headless Chromium (over the DevTools protocol) and ffmpeg.
// No npm packages. Node 22+.
//
//   node docs/video/render.mjs                 -> docs/video/opener.mp4 (silent)
//   node docs/video/render.mjs --narrated      -> docs/video/opener-narrated.mp4 (needs audio/narration.mp3)
//   node docs/video/render.mjs --stills 3,12   -> PNG frames at those seconds in docs/video/stills/
//
// Set CHROME to a Chromium/Edge/Chrome executable if the default is not found.
import { spawn } from "node:child_process";
import { existsSync, mkdirSync, mkdtempSync, readdirSync, rmSync, writeFileSync } from "node:fs";
import { once } from "node:events";
import { tmpdir } from "node:os";
import path from "node:path";
import { fileURLToPath, pathToFileURL } from "node:url";

const here = path.dirname(fileURLToPath(import.meta.url));
const FPS = 30, WORKERS = 4;
const narrated = process.argv.includes("--narrated");
const arg = name => { const i = process.argv.indexOf(name); return i < 0 ? null : process.argv[i + 1]; };

function findChrome() {
  if (process.env.CHROME) return process.env.CHROME;
  const pw = path.join(process.env.LOCALAPPDATA ?? "", "ms-playwright");
  if (existsSync(pw)) {
    for (const d of readdirSync(pw).filter(n => n.startsWith("chromium_headless_shell")).sort().reverse()) {
      for (const sub of ["chrome-headless-shell-win64/chrome-headless-shell.exe", "chrome-win/headless_shell.exe"]) {
        const p = path.join(pw, d, sub);
        if (existsSync(p)) return p;
      }
    }
  }
  const found = ["C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe",
    "C:/Program Files/Google/Chrome/Application/chrome.exe",
    "/Applications/Google Chrome.app/Contents/MacOS/Google Chrome", "/usr/bin/chromium"].find(existsSync);
  if (!found) throw new Error("No Chromium found; set CHROME");
  return found;
}

async function openPage() {
  const profile = mkdtempSync(path.join(tmpdir(), "o-video-chrome-"));
  const chrome = spawn(findChrome(), ["--headless", "--remote-debugging-port=0", `--user-data-dir=${profile}`,
    "--hide-scrollbars", "--force-device-scale-factor=1", "--window-size=1920,1080", "about:blank"]);
  const url = await new Promise((resolve, reject) => {
    let log = "";
    chrome.stderr.on("data", d => { log += d; const m = log.match(/ws:\/\/\S+/); if (m) resolve(m[0]); });
    chrome.on("exit", () => reject(new Error("browser exited: " + log)));
  });
  const ws = new WebSocket(url);
  await once(ws, "open");
  let id = 0;
  const pending = new Map();
  ws.addEventListener("message", e => {
    const msg = JSON.parse(e.data);
    const p = pending.get(msg.id);
    if (!p) return;
    pending.delete(msg.id);
    msg.error ? p.reject(new Error(msg.error.message)) : p.resolve(msg.result);
  });
  let sessionId;
  const send = (method, params = {}) => new Promise((resolve, reject) => {
    pending.set(++id, { resolve, reject });
    ws.send(JSON.stringify({ id, method, params, sessionId }));
  });
  const { targetId } = await send("Target.createTarget", { url: "about:blank" });
  ({ sessionId } = await send("Target.attachToTarget", { targetId, flatten: true }));
  await send("Emulation.setDeviceMetricsOverride", { width: 1920, height: 1080, deviceScaleFactor: 1, mobile: false });
  await send("Page.enable");
  await send("Page.navigate", { url: pathToFileURL(path.join(here, "scene.html")).href + (narrated ? "?render&narrated" : "?render") });
  const evaluate = async expression => {
    const r = await send("Runtime.evaluate", { expression, returnByValue: true, awaitPromise: true });
    if (r.exceptionDetails) throw new Error(r.exceptionDetails.exception?.description ?? r.exceptionDetails.text);
    return r.result.value;
  };
  for (let i = 0; !(await evaluate("document.readyState === 'complete' && !!window.render")); i++) {
    if (i > 100) throw new Error("scene.html did not load");
    await new Promise(r => setTimeout(r, 100));
  }
  await evaluate("document.fonts.ready.then(() => true)");
  return {
    evaluate,
    shot: async () => Buffer.from((await send("Page.captureScreenshot", { format: "png", optimizeForSpeed: true })).data, "base64"),
    async close() {
      const gone = once(chrome, "exit");
      await send("Browser.close").catch(() => {});
      chrome.kill();
      await gone;
      try { rmSync(profile, { recursive: true, force: true, maxRetries: 5, retryDelay: 200 }); } catch { /* temp dir */ }
    },
  };
}

function ffmpeg(args) {
  const p = spawn("ffmpeg", ["-hide_banner", "-loglevel", "error", "-y", ...args], { stdio: ["pipe", "inherit", "inherit"] });
  p.done = new Promise((resolve, reject) => p.on("exit", c => c === 0 ? resolve() : reject(new Error("ffmpeg " + c))));
  return p;
}

async function segment(first, end, file) {
  const page = await openPage();
  const enc = ffmpeg(["-f", "image2pipe", "-framerate", String(FPS), "-i", "-", "-c:v", "libx264", "-preset", "slow",
    "-crf", "19", "-tune", "animation", "-pix_fmt", "yuv420p", "-r", String(FPS), file]);
  let png;
  for (let f = first; f < end; f++) {
    if (await page.evaluate(`render(${f / FPS})`) || !png) png = await page.shot();
    if (!enc.stdin.write(png)) await once(enc.stdin, "drain");
  }
  enc.stdin.end();
  await enc.done;
  await page.close();
}

const stills = arg("--stills");
if (stills) {
  const dir = path.resolve(arg("--out") ?? path.join(here, "stills"));
  mkdirSync(dir, { recursive: true });
  const page = await openPage();
  for (const t of stills.split(",").map(Number)) {
    await page.evaluate(`render(${t})`);
    writeFileSync(path.join(dir, `t${String(t).padStart(5, "0")}.png`), await page.shot());
  }
  await page.close();
} else {
  const probe = await openPage();
  const duration = await probe.evaluate("DURATION");
  await probe.close();
  const total = Math.round(duration * FPS), size = Math.ceil(total / WORKERS);
  const work = mkdtempSync(path.join(tmpdir(), "o-video-seg-"));
  const parts = Array.from({ length: WORKERS }, (_, i) => path.join(work, `part${i}.mp4`));
  await Promise.all(parts.map((file, i) => segment(i * size, Math.min(total, (i + 1) * size), file)));
  const list = path.join(work, "parts.txt");
  writeFileSync(list, parts.map(p => `file '${p.replaceAll("\\", "/")}'`).join("\n"));
  const out = path.join(here, narrated ? "opener-narrated.mp4" : "opener.mp4");
  // voice starts 0.4 s in (LEAD in narrated.js) and is levelled to YouTube's usual loudness
  const sound = narrated ? ["-i", path.join(here, "audio", "narration.mp3"), "-af", "adelay=400,loudnorm=I=-14:TP=-1.5",
    "-c:a", "aac", "-b:a", "192k", "-ar", "48000"] : [];
  await ffmpeg(["-f", "concat", "-safe", "0", "-i", list, ...sound, "-c:v", "copy", "-movflags", "+faststart", out]).done;
  rmSync(work, { recursive: true, force: true });
  console.log(`${out}  ${duration}s, ${total} frames`);
}
