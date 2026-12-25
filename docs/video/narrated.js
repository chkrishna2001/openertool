"use strict";
/* The narrated cut. All cue times are seconds into audio/narration.mp3, read off its pauses. */
window.narratedScenes = function (S) {
  const LEAD = .4, END = 155.5;

  /* reuse a silent-cut scene, stretching its own clock: warp = [[seconds into scene, scene's clock], ...] */
  const reuse = (i, warp) => t => {
    let k = 1;
    while (k < warp.length - 1 && t > warp[k][0]) k++;
    const [a, A] = warp[k - 1], [b, B] = warp[k];
    return S[i].draw(Math.max(0, A + (t - a) * (B - A) / (b - a)));
  };

  const card = (x, y, w, color, label, body, style) =>
    `<div class="abs" style="left:${x}px;top:${y}px;width:${w}px;border-radius:18px;background:#121629;border:1.5px solid ${color}66;box-shadow:0 30px 70px #0009;padding:24px 30px;${style}">
      <div style="font-size:23px;font-weight:700;letter-spacing:3px;color:${color}">${label}</div>
      <div style="margin-top:12px;font-size:28px;color:#d7dcee">${body}</div></div>`;
  const big = (y, html, style, size = 58) => `<div class="center" style="top:${y}px;font-size:${size}px;font-weight:700;${style}">${html}</div>`;
  const mono = (s, size = 26) => `<span class="mono" style="font-size:${size}px">${s}</span>`;

  /* ---- the problem ---- */
  function problem(at) {
    const items = [
      [10.4, 150, 330, "#5eead4", "BOOKMARKS", "Ticket link", mono("jira.example.com/browse/…")],
      [12.5, 1030, 290, "#fcd34d", "SOME FOLDER", "Deploy script", mono("…\\tools\\old\\deploy.ps1")],
      [14.7, 250, 640, "#ff9ecb", "A NOTES FILE", "API token", mono("token = ghp_DEMO_not_real")],
      [16.8, 970, 600, "#7aa2ff", "SHELL HISTORY", "That long curl command", mono('curl -H "Authorization: …" https://…', 23)],
    ];
    return t => {
      const now = at + t;
      return head(t, "THE PROBLEM", "#ff9ecb", "Where do your daily tools live?", "")
        + items.map(([cue, x, y, color, where, what, detail], i) => {
          const k = ease((now - cue) / .7);
          const drift = Math.sin(now * .8 + i * 1.7) * 7;
          return card(x, y, 740, color, where, `<b>${what}</b><br>${detail}`,
            `opacity:${k.toFixed(3)};transform:translateY(${((1 - k) * 40 + drift).toFixed(1)}px) rotate(${[-2, 1.6, 1.4, -1.8][i]}deg)`);
        }).join("")
        + big(905, "Each time, you stop and go looking.", appear(now, 20.4), 46)
        + big(985, `<span style="color:#ff9ecb">And secrets often sit in plain text.</span>`, appear(now, 23.9), 36);
    };
  }

  /* ---- the answer ---- */
  function solution(at) {
    const items = [["link", "#5eead4", 300, 250], ["script", "#fcd34d", 1400, 250], ["token", "#ff9ecb", 300, 820], ["API call", "#7aa2ff", 1400, 820]];
    return t => {
      const now = at + t, k = ease((now - 30.2) / 1.6);
      const pills = items.map(([name, color, x, y]) => {
        const px = x + (850 - x) * k, py = y + (500 - y) * k;
        return `<div class="abs mono" style="left:${px.toFixed(1)}px;top:${py.toFixed(1)}px;width:220px;text-align:center;padding:16px 0;border-radius:40px;border:2px solid ${color};color:${color};background:#101426;font-size:32px;opacity:${(1 - ease((k - .7) / .3)).toFixed(3)}">${name}</div>`;
      }).join("");
      const verbs = ["opens", "runs", "copies", "calls"];
      return `<div class="center" style="top:90px;font-size:130px;font-weight:800;letter-spacing:-3px;${appear(now, 27.6)}"><span class="grad">Opener</span></div>
        <div class="center sub" style="top:268px;font-size:36px;${appear(now, 28.6)}">A free, open-source command line tool</div>${pills}
        <div class="abs" style="left:760px;top:420px;width:400px;height:220px;border-radius:30px;border:2.5px solid #8b9cff;background:#141933;box-shadow:0 0 90px #5b6bff55;text-align:center;font-size:36px;font-weight:700;padding-top:52px;${appear(now, 31.4)}">One encrypted<br>vault</div>
        <div class="center mono" style="top:712px;font-size:64px;font-weight:700;${appear(now, 34.4)}"><span class="prompt">❯ </span><span class="grad">o</span> &lt;name&gt;</div>
        <div class="center" style="top:852px;font-size:40px;${appear(now, 39.1)}">It doesn't just hand the value back. It acts on it.</div>
        <div class="center" style="top:940px;display:flex;justify-content:center;gap:24px">${verbs.map((v, i) =>
          `<span style="padding:8px 30px;border-radius:30px;background:#ffffff10;border:1px solid #ffffff2a;font-size:30px;${appear(now, 40.4 + i * .18, .4, 20)}">${v}</span>`).join("")}</div>`;
    };
  }

  /* ---- how it is stored ---- */
  function storage(at) {
    return t => {
      const now = at + t;
      const portable = now > 78.3;
      const file = `<div class="abs" style="left:770px;top:315px;width:380px;height:200px;border-radius:24px;background:#171c38;border:2.5px solid ${portable ? "#d8a0ff" : "#8b9cff"};text-align:center;box-shadow:0 0 80px #5b6bff44;${appear(now, 64)}">
          <div class="mono" style="font-size:44px;font-weight:700;margin-top:38px">opener.dat</div>
          <div style="font-size:27px;color:#a7b0cc;margin-top:12px">your whole vault, encrypted</div></div>`;
      return head(t, "HOW IT IS STORED", "#8b9cff", "One encrypted file on your machine.", "") + file
        + card(150, 575, 760, "#5eead4", "WINDOWS · DEFAULT", "Locked to your user account (DPAPI)", appear(now, 67.1))
        + card(1010, 575, 760, "#5eead4", "macOS · LINUX · DEFAULT", `A key file on your machine<br>${mono("~/.opener/.machine_key")}`, appear(now, 69.9))
        + big(770, "Either way, it opens only on that computer.", appear(now, 73.5), 38)
        + card(380, 850, 1160, "#d8a0ff", "WANT IT ELSEWHERE? SWITCH TO A PASSWORD", `AES-256-GCM, with the key derived from your password`, appear(now, 78.3))
        + big(1012, `Protects the file. <span style="color:#ff9ecb">Not against programs already running as you.</span>`, appear(now, 83), 30);
    };
  }

  /* ---- backup and sync, explained ---- */
  function sync(at) {
    const arrow = (x, color, label, flip, style) => `<div class="abs" style="left:${x}px;top:470px;width:280px;text-align:center;${style}">
        <div class="mono" style="font-size:30px;color:${color}">${label}</div>
        <svg width="280" height="60" style="transform:${flip ? "scaleX(-1)" : "none"}"><path d="M10 30H255M230 10l28 20-28 20" fill="none" stroke="${color}" stroke-width="6" stroke-linecap="round"/></svg></div>`;
    const node = (x, color, title, sub, style) => `<div class="abs" style="left:${x}px;top:390px;width:360px;height:250px;border-radius:26px;background:#131830;border:2px solid ${color};text-align:center;padding-top:62px;${style}">
        <div style="font-size:36px;font-weight:700">${title}</div><div style="font-size:26px;color:#a7b0cc;margin-top:14px">${sub}</div></div>`;
    return t => {
      const now = at + t;
      return head(t, "BACKUP AND SYNC", "#86efac", "Your vault, on another computer.", "Through a private GitHub repository that you own.")
        + node(130, "#5eead4", "Your laptop", "opener.dat", appear(now, 111.5))
        + node(780, "#8b9cff", "GitHub", "private repository<br>encrypted file only", appear(now, 113.5))
        + node(1430, "#d8a0ff", "Second computer", "same password", appear(now, 115.4))
        + arrow(495, "#5eead4", "o sync push", false, appear(now, 122.3))
        + arrow(1145, "#d8a0ff", "o sync pull", false, appear(now, 123.9))
        + card(460, 690, 1000, "#fcd34d", "FIRST: SWITCH TO A PASSWORD", mono("o config set-encryption portable", 30), appear(now, 116.8))
        + big(865, "Auto-sync can push every change. Pulling is up to you.", appear(now, 129), 34)
        + big(930, "Both machines changed? You choose which copy to keep.", appear(now, 133.7), 34)
        + big(1000, `<span style="color:#86efac">Setup steps are in the README.</span>`, appear(now, 137.6), 32);
    };
  }

  const cuts = [
    [0, () => reuse(0, [[0, 0], [7, 7]])],
    [7.0, problem],
    [27.0, solution],
    [42.4, () => reuse(1, [[0, 0], [.6, .6], [4.0, 7.6], [4.4, 8]])],
    [46.6, () => reuse(3, [[0, 0], [.5, .5], [4.6, 6.2], [5, 6.6]])],
    [51.4, () => reuse(2, [[0, 0], [4, 4]])],
    [55.4, () => reuse(4, [[0, 0], [3.6, 4.2]])],
    [59.0, () => reuse(5, [[0, .3], [2.8, 4]])],
    [61.8, storage],
    [88.4, () => reuse(6, [[0, 0], [6.6, 6.6]])],
    [95.0, () => reuse(7, [[0, .4], [1.3, 2.4], [2, 5.2], [4, 7.6], [6.2, 10]])],
    [101.2, () => reuse(8, [[0, .3], [4.2, 6.6], [4.7, 7.1]])],
    [105.9, () => reuse(9, [[0, 0], [5, 4]])],
    [110.8, sync],
    [139.5, () => reuse(10, [[0, 0], [16, 16]])],
  ];
  return cuts.map(([at, make], i) => {
    const start = i ? at + LEAD : 0, next = i < cuts.length - 1 ? cuts[i + 1][0] + LEAD : END;
    const draw = make(start - LEAD);
    return {start, dur: next - start, draw};
  });
};
