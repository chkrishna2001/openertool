# Product video

Two cuts, both 1920x1080, 30 fps. The MP4s and the voice recording are not in git.

- `opener.mp4`: 89 s, silent. Captions carry the whole story (dev.to, README).
- `opener-narrated.mp4`: 156 s with voice-over (YouTube). Title and chapters are in `narration.md`.

| File | What it is |
|---|---|
| `scene.html` | Design, captions and timing. Open it in a browser to preview (`?t=40` freezes a frame). |
| `narrated.js` | Extra scenes and cue times for the voice-over cut (`scene.html?narrated`). |
| `narration.txt` | The voice-over text. The audio goes in `audio/narration.mp3`; new audio needs new cue times. |
| `captures.js` | Recorded output of real `o` runs (built from `main` at cf2fab8, version 1.6.0 plus unreleased fixes) on a throwaway vault with fake data. |
| `capture.py` | Re-records `captures.js`. Windows only. |
| `render.mjs` | Renders `scene.html` to `opener.mp4`. Needs Node 22+, ffmpeg and Chromium or Edge. |

```bash
node docs/video/render.mjs                    # silent cut
node docs/video/render.mjs --narrated         # voice-over cut
py -3 docs/video/capture.py path/to/o.exe     # re-record after the CLI changes, then re-render
node docs/video/render.mjs --stills 4,40,80   # check single frames (docs/video/stills/)
```

Re-recording runs a local demo API on port 8787, opens a short-lived PowerShell window for the
script demo, and uses the clipboard (text is restored afterwards, images or files are not).

What in the video is not terminal output: titles, captions, the typed command lines and prompt,
the window frames, the address bar under the URL demo, the large TOTP digits and the key caps.
The "new window" panel shows the lines the demo script really wrote when `o` launched it.
