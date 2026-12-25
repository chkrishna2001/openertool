// Renders the story's header image (assets/hero.png). Output lines are what `o` prints
// for these commands with the demo data; see render.mjs for the live recordings.
import { createCanvas, GlobalFonts } from '@napi-rs/canvas';
import { existsSync, writeFileSync } from 'node:fs';

const FONT = process.env.DEMO_FONT ?? 'C:/Windows/Fonts/CascadiaMono.ttf';
if (existsSync(FONT)) GlobalFonts.registerFromPath(FONT, 'DemoMono');
const [W, H] = [2400, 1350];
const canvas = createCanvas(W, H);
const ctx = canvas.getContext('2d');

const bg = ctx.createLinearGradient(0, 0, W, H);
bg.addColorStop(0, '#1b2a4a');
bg.addColorStop(1, '#0d1117');
ctx.fillStyle = bg;
ctx.fillRect(0, 0, W, H);

ctx.textBaseline = 'middle';
ctx.textAlign = 'center';
ctx.fillStyle = '#ffffff';
ctx.font = 'bold 92px DemoMono';
ctx.fillText('Name it once. Run it by name.', W / 2, 170);

const [x, y, w, h] = [220, 310, 1960, 900];
ctx.shadowColor = 'rgba(0,0,0,0.55)';
ctx.shadowBlur = 60;
ctx.shadowOffsetY = 24;
ctx.fillStyle = '#0d1117';
ctx.beginPath();
ctx.roundRect(x, y, w, h, 28);
ctx.fill();
ctx.shadowColor = 'transparent';
['#ff5f57', '#febc2e', '#28c840'].forEach((c, i) => {
  ctx.fillStyle = c;
  ctx.beginPath();
  ctx.arc(x + 52 + i * 48, y + 50, 14, 0, Math.PI * 2);
  ctx.fill();
});

ctx.textAlign = 'left';
ctx.font = '46px DemoMono';
const lines = [
  ['o jira PROJ-123 -r', '# a link'],
  'https://jira.example.com/browse/PROJ-123',
  '',
  ['o greet PROJ-123 name=Sam -r', '# a snippet'],
  'Hi Sam, ticket PROJ-123 is ready',
  '',
  ['o ticket PROJ-123', '# log in, then call an API'],
  '(2/2) Status: 200',
  '   "status": "In review"',
  '',
  ['o demo-2fa -r', '# a 2FA code'],
  '801842',
];
lines.forEach((line, i) => {
  const ly = y + 140 + i * 62;
  let lx = x + 70;
  const put = (text, color) => {
    ctx.fillStyle = color;
    ctx.fillText(text, lx, ly);
    lx += ctx.measureText(text).width;
  };
  if (Array.isArray(line)) {
    put('$ ', '#7ee787');
    put(line[0], '#ffffff');
    put(`   ${line[1]}`, '#8b949e');
  } else put(line, '#a5d6ff');
});

writeFileSync(new URL('../hero.png', import.meta.url), canvas.toBuffer('image/png'));
