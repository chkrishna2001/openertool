# Product video

`opener.mp4`: 89 s, 1920x1080, 30 fps, no audio. Captions carry the whole story.

| File | What it is |
|---|---|
| `scene.html` | Design, captions and timing. Open it in a browser to preview (`?t=40` freezes a frame). |
| `captures.js` | Recorded output of real `o` runs (v1.6.0) on a throwaway vault with fake data. |
| `capture.py` | Re-records `captures.js`. Windows only. |
| `render.mjs` | Renders `scene.html` to `opener.mp4`. Needs Node 22+, ffmpeg and Chromium or Edge. |

```bash
node docs/video/render.mjs                    # re-render after editing scene.html
py -3 docs/video/capture.py path/to/o.exe     # re-record after the CLI changes, then re-render
node docs/video/render.mjs --stills 4,40,80   # check single frames (docs/video/stills/)
```

Re-recording runs a local demo API on port 8787, opens a short-lived PowerShell window for the
script demo, and uses the clipboard (text is restored afterwards, images or files are not).

What in the video is not terminal output: titles, captions, the typed command lines and prompt,
the window frames, the address bar under the URL demo, the large TOTP digits and the key caps.
The "new window" panel shows the lines the demo script really wrote when `o` launched it.
