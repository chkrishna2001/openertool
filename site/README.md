
## Versions

The docs are versioned by minor release (1.8, 1.9), using `starlight-versions`. The current
version label comes from `<Version>` in `Opener/Opener.csproj`.

Before the first docs change for a new minor release, save the current docs:

1. Add `{ slug: '1.8' }` (the version being left) at the top of the list in `versions.mjs`.
2. Run `npm run build` once. It copies the pages to `src/content/docs/1.8/` and writes
   `src/content/versions/1.8.json`.
3. Commit those files with `versions.mjs`, then edit the pages outside `1.8/`.

Patch releases need none of this.
