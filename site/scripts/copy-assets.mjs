// The installers and llms.txt are served from the site root. Copy them from their
// one source in the repo so the URLs stay the same and the content cannot drift.
import { copyFileSync } from 'node:fs';
import { fileURLToPath } from 'node:url';

const repo = (p) => fileURLToPath(new URL(`../../${p}`, import.meta.url));
for (const [from, to] of [
  ['scripts/install.sh', 'site/public/install.sh'],
  ['scripts/install.ps1', 'site/public/install.ps1'],
  ['llms.txt', 'site/public/llms.txt'],
]) copyFileSync(repo(from), repo(to));
