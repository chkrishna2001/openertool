// Renders the demo GIFs from real `o` output. See README.md in this folder.
//
// Every command runs in a pseudo-terminal against a throwaway vault in .work/:
// OPENER_HOME and OPENER_DATA_DIR are always set, so the real vault is never touched.
// Rest keys call a fake API started here on 127.0.0.1; sync pushes to a local bare
// repo. Nothing copies to the clipboard, sends email or creates a calendar event.

import { spawn } from '@lydell/node-pty';
import xterm from '@xterm/headless';
import { createCanvas, GlobalFonts } from '@napi-rs/canvas';
import { execFileSync } from 'node:child_process';
import { createServer } from 'node:http';
import { existsSync, mkdirSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const HERE = dirname(fileURLToPath(import.meta.url));
const REPO = resolve(HERE, '..', '..');
const WORK = join(HERE, '.work');
const PORT = Number(process.env.DEMO_PORT ?? 4815);
const COLS = 100;
const ROWS = 28;
const FONT_SIZE = 15;
const LINE = 20;
const PAD = 16;
const WIDTH = 940;
const HEIGHT = PAD * 2 + ROWS * LINE;

const O = process.env.O_BIN ?? join(REPO, 'Opener', 'bin', 'Release', 'net10.0', process.platform === 'win32' ? 'Opener.exe' : 'Opener');
if (!existsSync(O)) throw new Error(`Build first: dotnet build Opener/Opener.csproj -c Release -f net10.0 (missing ${O})`);

const FONT = process.env.DEMO_FONT ?? 'C:/Windows/Fonts/CascadiaMono.ttf';
if (existsSync(FONT)) GlobalFonts.registerFromPath(FONT, 'DemoMono');
const FAMILY = existsSync(FONT) ? 'DemoMono' : 'monospace';

// ---------------------------------------------------------------- fake API
const server = createServer((req, res) => {
  const send = (code, body) => {
    res.writeHead(code, { 'Content-Type': 'application/json' });
    res.end(JSON.stringify(body));
  };
  if (req.url === '/health') return send(200, { status: 'ok' });
  if (req.url === '/login' && req.method === 'POST') return send(200, { access_token: 'demo-session-42' });
  const ticket = req.url.match(/^\/tickets\/([\w-]+)$/);
  if (ticket && req.headers.authorization === 'Bearer demo-session-42') {
    return send(200, { id: ticket[1], title: 'Login page times out', status: 'In review' });
  }
  send(404, { error: 'not found' });
});
await new Promise((ok) => server.listen(PORT, '127.0.0.1', ok));
const API = `http://127.0.0.1:${PORT}`;

// ---------------------------------------------------------------- sandbox
let box;
let env;
function sandbox(name) {
  box = join(WORK, name);
  rmSync(box, { recursive: true, force: true });
  mkdirSync(join(box, 'scripts'), { recursive: true });
  const remote = join(box, 'vault.git');
  execFileSync('git', ['init', '-q', '--bare', '-b', 'main', remote]);
  writeFileSync(
    join(box, 'scripts', 'deploy.ps1'),
    'param($Env, $Port)\nAdd-Content "$PSScriptRoot\\deploy.log" "deployed to $Env on port $Port"\n',
  );
  env = {
    ...process.env,
    // Relative on purpose: `o` prints these paths, and they must not show a user name.
    OPENER_HOME: 'home',
    OPENER_DATA_DIR: 'data',
    // The demo shows a made-up remote; git rewrites it to the local bare repo.
    GIT_CONFIG_COUNT: '1',
    GIT_CONFIG_KEY_0: `url.${remote.replaceAll('\\', '/')}.insteadOf`,
    GIT_CONFIG_VALUE_0: 'git@git.example.com:you/opener-vault.git',
  };
}

// ---------------------------------------------------------------- terminal
function newTerm() {
  return new xterm.Terminal({ cols: COLS, rows: 300, allowProposedApi: true });
}

/** Styled lines of a headless terminal: each line is a list of {text, fg, bold, inverse}. */
function grab(term) {
  const buf = term.buffer.active;
  const out = [];
  for (let y = 0; y < buf.length; y++) {
    const line = buf.getLine(y);
    const runs = [];
    for (let x = 0; x < COLS; x++) {
      const cell = line.getCell(x);
      if (!cell || cell.getWidth() === 0) continue;
      const fg = cell.isFgDefault() ? null : cell.isFgRGB() ? `#${cell.getFgColor().toString(16).padStart(6, '0')}` : cell.getFgColor();
      const style = { fg, bold: !!cell.isBold(), inverse: !!cell.isInverse(), dim: !!cell.isDim() };
      const last = runs.at(-1);
      const ch = cell.getChars() || ' ';
      if (last && last.fg === style.fg && last.bold === style.bold && last.inverse === style.inverse && last.dim === style.dim) last.text += ch;
      else runs.push({ text: ch, ...style });
    }
    out.push(runs);
  }
  const blank = (runs) => runs.every((r) => !r.text.trim() && !r.inverse);
  while (out.length && blank(out.at(-1))) out.pop();
  return out;
}

const sleep = (ms) => new Promise((ok) => setTimeout(ok, ms));
const flush = (term) => new Promise((ok) => term.write('', ok));

function start(args) {
  const term = newTerm();
  const pty = spawn(O, args, { cols: COLS, rows: 300, cwd: box, env, name: 'xterm-256color' });
  let raw = '';
  pty.onData((d) => {
    raw += d;
    term.write(d);
  });
  const exited = new Promise((ok) => pty.onExit(ok));
  return { pty, term, exited, raw: () => raw };
}

async function run(args) {
  const p = start(args);
  const timer = setTimeout(() => p.pty.kill(), 20000);
  await p.exited;
  clearTimeout(timer);
  await sleep(150);
  await flush(p.term);
  return grab(p.term);
}

// ---------------------------------------------------------------- drawing
const PALETTE = ['#484f58', '#ff7b72', '#7ee787', '#e3b341', '#79c0ff', '#d2a8ff', '#76e3ea', '#c9d1d9',
  '#8b949e', '#ffa198', '#a5f3a5', '#f2cc60', '#a5d6ff', '#e2c5ff', '#b3f0ff', '#ffffff'];
const BG = '#0d1117';
const FG = '#c9d1d9';

function draw(lines, title) {
  const canvas = createCanvas(WIDTH, HEIGHT);
  const ctx = canvas.getContext('2d');
  ctx.fillStyle = BG;
  ctx.fillRect(0, 0, WIDTH, HEIGHT);
  ctx.textBaseline = 'middle';
  ctx.font = `${FONT_SIZE}px ${FAMILY}`;
  const cw = ctx.measureText('M').width;
  lines.slice(-ROWS).forEach((runs, row) => {
    let col = 0;
    const y = PAD + row * LINE;
    for (const r of runs) {
      let color = typeof r.fg === 'number' ? PALETTE[r.fg] ?? FG : r.fg ?? FG;
      if (r.dim) color = '#8b949e';
      const chars = [...r.text];
      if (r.inverse) {
        ctx.fillStyle = color;
        ctx.fillRect(PAD + col * cw, y, chars.length * cw, LINE);
        color = BG;
      }
      ctx.fillStyle = color;
      ctx.font = `${r.bold ? 'bold ' : ''}${FONT_SIZE}px ${FAMILY}`;
      for (const ch of chars) {
        const x = PAD + col * cw;
        // Box-drawing lines are drawn as rectangles so table borders have no gaps.
        if (!box2d(ctx, ch, x, y, cw)) ctx.fillText(ch, x, y + LINE / 2 + 1);
        col++;
      }
    }
  });
  if (title) {
    ctx.font = `12px ${FAMILY}`;
    ctx.fillStyle = '#6e7681';
    ctx.fillText(title, WIDTH - PAD - ctx.measureText(title).width, HEIGHT - PAD / 2 - 1);
  }
  return canvas.toBuffer('image/png');
}

// up, right, down, left
const BOX = {
  '─': '0101', '│': '1010', '┌': '0110', '┐': '0011', '└': '1100', '┘': '1001',
  '├': '1110', '┤': '1011', '┬': '0111', '┴': '1101', '┼': '1111',
  '╭': '0110', '╮': '0011', '╰': '1100', '╯': '1001',
};
function box2d(ctx, ch, x, y, cw) {
  const d = BOX[ch];
  if (!d) return false;
  const cx = Math.round(x + cw / 2);
  const cy = Math.round(y + LINE / 2);
  if (d[0] === '1') ctx.fillRect(cx, y, 1, cy - y + 1);
  if (d[1] === '1') ctx.fillRect(cx, cy, Math.ceil(x + cw) - cx, 1);
  if (d[2] === '1') ctx.fillRect(cx, cy, 1, y + LINE - cy);
  if (d[3] === '1') ctx.fillRect(Math.floor(x), cy, cx - Math.floor(x) + 1, 1);
  return true;
}

// ---------------------------------------------------------------- recorder
const run_ = (text, extra = {}) => ({ text, fg: null, bold: false, inverse: false, dim: false, ...extra });
const prompt = (typed, comment) => [
  run_('$ ', { fg: 2, bold: true }),
  run_(typed, { fg: 15 }),
  ...(comment ? [run_(`   # ${comment}`, { fg: 8 })] : []),
];

let frames;
let lines;
let title;
let stillFrame;
const shot = (ms, view = lines) => frames.push({ png: draw(view, title), ms });

const quote = (a) => (/^[\w./=:{}@<>-]+$/.test(a) && !/[<>{}]/.test(a) ? a : a.includes("'") ? `"${a}"` : `'${a}'`);
const show = (args) => ['o', ...args.map(quote)].join(' ');

/** Appends `$ typed`, animating it, and returns once the command line is on screen. */
function type(typed, comment, speed) {
  if (lines.length) lines.push([]);
  const at = lines.length;
  lines.push(prompt(''));
  const chunk = typed.length > 60 ? 5 : 2;
  for (let i = chunk; i < typed.length + chunk; i += chunk) {
    lines[at] = prompt(typed.slice(0, i));
    shot(speed);
  }
  lines[at] = prompt(typed, comment);
  shot(350);
}

/** Wraps a long prompt the way a shell would. */
function wrap() {
  const last = lines.pop();
  let row = [];
  let used = 0;
  for (const r of last) {
    let text = r.text;
    while (used + text.length > COLS) {
      const take = COLS - used;
      row.push({ ...r, text: text.slice(0, take) });
      lines.push(row);
      row = [];
      used = 0;
      text = text.slice(take);
    }
    row.push({ ...r, text });
    used += text.length;
  }
  lines.push(row);
}

const steps = {
  /** Run `o ...args` and show what it prints. */
  async o(args, { note, hold = 1800, typed, head, speed = 35 } = {}) {
    type(typed ?? show(args), note, speed);
    wrap();
    let out = await run(args);
    if (head) out = out.slice(0, head);
    lines.push(...out);
    shot(hold);
  },
  /** Show a file the previous command wrote. */
  async cat(file, { note, hold = 1800 } = {}) {
    type(`cat ${file}`, note, 35);
    const path = join(box, file);
    for (let i = 0; i < 100 && !existsSync(path); i++) await sleep(100);
    for (const l of readFileSync(path, 'utf8').trim().split(/\r?\n/)) lines.push([run_(l)]);
    shot(hold);
  },
  /** Run `o` with no arguments, type a filter into the picker and press Enter. */
  async picker(search, { note, hold = 3000 } = {}) {
    type('o', note, 120);
    const before = [...lines];
    const p = start([]);
    const view = async (ms) => {
      await sleep(600);
      await flush(p.term);
      shot(ms, [...before, ...grab(p.term)]);
    };
    await sleep(900);
    await view(1800);
    for (const ch of search) {
      p.pty.write(ch);
      await view(350);
    }
    await view(900);
    p.pty.write('\r');
    const timer = setTimeout(() => p.pty.kill(), 15000);
    await p.exited;
    clearTimeout(timer);
    await sleep(200);
    await flush(p.term);
    lines = [...before, ...grab(p.term)];
    shot(hold);
  },
  /** Use the current screen as assets/demo.png. */
  still() {
    stillFrame = frames.at(-1).png;
  },
  clear() {
    lines = [];
  },
};

// ---------------------------------------------------------------- content
const add = (key, value, type_, ...rest) => ['add', key, value, '-t', type_, ...rest];
const chain = JSON.stringify({
  steps: [
    { url: `${API}/login`, method: 'POST', extract: { token: 'access_token' } },
    { url: `${API}/tickets/{0}`, headers: { Authorization: 'Bearer {{token}}' } },
  ],
});
const SEED = {
  jira: add('jira', 'https://jira.example.com/browse/{0}', 'WebPath'),
  api: add('api', 'https://api<env>.example.com/<region>/<user>', 'WebPath'),
  apitoken: add('apitoken', 'demo-token-not-real', 'Data'),
  appsettings: add('appsettings', '{"retries":3,"region":"eu"}', 'JsonData'),
  greet: add('greet', 'Hi <name>, ticket {0} is ready', 'Template'),
  '2fa': add('demo-2fa', 'JBSWY3DPEHPK3PXP', 'Totp'),
  health: add('health', JSON.stringify({ url: `${API}/health` }), 'Rest'),
  ticket: add('ticket', chain, 'Rest'),
  alert: add('alert', '{"to":"oncall@example.com","subject":"Alert: <level>","body":"Details: <details>"}', 'EmailTemplate'),
  standup: add('standup', '{"subject":"Standup","body":"Daily sync","invitees":"team@example.com","durationMinutes":15,"startTime":"tomorrow 10:00"}', 'CalendarEvent'),
  deploy: add('deploy', 'scripts\\deploy.ps1 -Env <env> -Port <port>', 'LocalPath', '--default-params', '{"env":"dev","port":"8080"}'),
};
const ALIASES = ['config', 'set-url-aliases', 'env', 'd=-dev', 'u=-uat', 'p='];
const USER = ['config', 'set-default-params', 'user', 'sam'];

const CLIPS = [
  {
    name: 'headline', file: join(REPO, 'assets', 'demo.gif'), label: 'o - one command for everything you look up daily',
    seed: ['api', 'apitoken', '2fa', 'health', 'deploy', 'alert', 'standup', 'appsettings'],
    async script(s) {
      await s.o(SEED.jira, { note: 'store a link once', hold: 700, speed: 25 });
      await s.o(['jira', 'PROJ-123', '-r'], { note: 'without -r it opens your browser', hold: 2200, speed: 70 });
      await s.o(SEED.greet, { note: 'or a snippet', hold: 600, speed: 20 });
      await s.o(['greet', 'PROJ-123', 'name=Sam', '-r'], { hold: 1500 });
      s.clear();
      await s.o(SEED.ticket, { note: 'or a login-then-fetch API call', hold: 600, speed: 10 });
      await s.o(['ticket', 'PROJ-123'], { hold: 3000 });
      s.clear();
      await s.o(['demo-2fa', '-r'], { note: '2FA codes too', hold: 1600 });
      await s.o(['list'], { note: 'encrypted vault, secrets masked', hold: 3000 });
      s.still();
      s.clear();
      await s.picker('health', { note: 'forgot the name? search', hold: 3000 });
    },
  },
  {
    name: 'links', label: 'WebPath and LocalPath: placeholders and aliases', seed: [],
    async script(s) {
      await s.o(SEED.api, { note: 'WebPath with named placeholders' });
      await s.o(ALIASES, { note: 'aliases for <env>' });
      await s.o(USER, { note: 'a default for <user>' });
      await s.o(['api', 'd', 'us', '-r']);
      await s.o(['api', 'region=eu', 'u', '-r'], { hold: 2500 });
      s.clear();
      await s.o(SEED.deploy, { note: 'LocalPath: a script with stored arguments' });
      await s.o(['deploy', '-r'], { note: 'show the command' });
      await s.o(['deploy', 'prod', 'port=9000'], { note: 'run it (.ps1 opens in PowerShell)', hold: 1200 });
      await s.cat('scripts/deploy.log', { hold: 3000 });
    },
  },
  {
    name: 'values', label: 'Data, JsonData, Template, {{key:name}} and Totp', seed: [],
    async script(s) {
      await s.o(SEED.apitoken, { note: 'Data: a secret (fake here)' });
      await s.o(['apitoken', '-r'], { note: 'print it, e.g. inside $(...)' });
      await s.o(SEED.appsettings, { note: 'JsonData' });
      await s.o(['appsettings', '-r']);
      s.clear();
      await s.o(add('curl-me', 'curl -H "Authorization: Bearer {{key:apitoken}}" https://api.example.com/{0}', 'Template'),
        { note: 'Template that borrows another key' });
      await s.o(['curl-me', 'users', '-r'], { hold: 3000 });
      await s.o(SEED['2fa'], { note: 'Totp: a base32 seed or otpauth:// URI' });
      await s.o(['demo-2fa', '-r'], { note: 'current 6-digit code', hold: 2000 });
      await s.o(['list'], { hold: 3500 });
    },
  },
  {
    name: 'rest', label: 'Rest: single requests and login-then-call chains', seed: [],
    async script(s) {
      await s.o(SEED.ticket, { note: 'step 1 logs in, step 2 uses the token', speed: 15 });
      await s.o(['ticket', 'PROJ-123'], { note: 'one command', hold: 4000 });
      s.clear();
      await s.o(SEED.apitoken, { note: 'or keep a long-lived token in its own key' });
      await s.o(add('health', JSON.stringify({ url: `${API}/health`, headers: { Authorization: 'Bearer {{key:apitoken}}' } }), 'Rest'), { speed: 15 });
      await s.o(['health'], { hold: 3500 });
    },
  },
  {
    name: 'email-calendar', label: 'EmailTemplate and CalendarEvent', seed: [],
    async script(s) {
      await s.o(SEED.alert, { note: 'EmailTemplate', speed: 15 });
      await s.o(['alert', 'level=P1', 'details=disk full', '-r'], { note: 'preview the body; without -r it opens a mail draft', hold: 2800 });
      s.clear();
      await s.o(SEED.standup, { note: 'CalendarEvent', speed: 15 });
      await s.o(['standup', '-r'], { note: 'preview; without -r it creates the event', hold: 2800 });
      await s.o(['view', 'standup'], { hold: 4000 });
    },
  },
  {
    name: 'picker', label: 'Search and the interactive picker', seed: Object.keys(SEED),
    async script(s) {
      await s.o(['list', '-s', 'api'], { note: 'filter the list', hold: 2500 });
      await s.o(['jir', '-s', 'PROJ-123', '-r'], { note: 'partial name, single match', hold: 2500 });
      s.clear();
      await s.picker('health', { note: 'no key: pick one', hold: 4000 });
    },
  },
  {
    name: 'sync', label: 'Git sync and backup', seed: ['jira', 'greet', 'apitoken'],
    async script(s) {
      await s.o(['config', 'set-sync-remote', 'git@git.example.com:you/opener-vault.git'], { note: 'any git remote' });
      await s.o(['sync', 'push'], { note: 'only the encrypted file leaves the machine' });
      await s.o(['update', 'greet', 'Hello <name>, ticket {0} is ready']);
      await s.o(['sync', 'status'], { hold: 3000 });
      s.clear();
      await s.o(['sync', 'push']);
      await s.o(['sync', 'pull'], { note: 'backs up first', hold: 2000 });
      await s.o(['backup'], { note: 'or snapshot any time', hold: 3500 });
    },
  },
  {
    name: 'agents', label: 'o llms: instructions for AI agents', seed: [],
    async script(s) {
      await s.o(['llms'], { typed: 'o llms | head -n 21', note: 'ships inside the binary', head: 21, hold: 7000 });
    },
  },
];

// ---------------------------------------------------------------- render
const only = process.argv.slice(2);
try {
  for (const clip of CLIPS.filter((c) => !only.length || only.includes(c.name))) {
    sandbox(clip.name);
    for (const key of clip.seed) await run(SEED[key]);
    if (clip.seed.includes('api')) {
      await run(ALIASES);
      await run(USER);
    }
    frames = [];
    lines = [];
    title = clip.label;
    await clip.script(steps);

    const dir = join(box, 'frames');
    mkdirSync(dir, { recursive: true });
    let list = '';
    frames.forEach((f, i) => {
      const name = `${String(i).padStart(4, '0')}.png`;
      writeFileSync(join(dir, name), f.png);
      list += `file '${name}'\nduration ${f.ms / 1000}\n`;
    });
    list += `file '${String(frames.length - 1).padStart(4, '0')}.png'\n`;
    writeFileSync(join(dir, 'frames.txt'), list);

    const file = clip.file ?? join(HERE, `${clip.name}.gif`);
    execFileSync('ffmpeg', ['-v', 'error', '-y', '-f', 'concat', '-i', join(dir, 'frames.txt'), '-vf',
      'split[a][b];[a]palettegen=max_colors=64:stats_mode=full[p];[b][p]paletteuse=dither=none', '-fps_mode', 'vfr', file]);
    if (clip.name === 'headline') writeFileSync(join(REPO, 'assets', 'demo.png'), stillFrame);
    const seconds = frames.reduce((n, f) => n + f.ms, 0) / 1000;
    console.log(`${clip.name}: ${seconds.toFixed(1)}s, ${frames.length} frames -> ${file}`);
  }
} finally {
  server.close();
}
process.exit(0);
