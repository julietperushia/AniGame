// Battle Simulator tab (Dec 2026): re-runs a saved battle many times with the game's own battle engine (POST /api/simulate).
// Uses $, esc, n0, pc, showTab, analyze, History and lastLog from app.js.
(() => {
  const SAMPLES = [
    ["sample_v3_1v1_gamble.txt", "Sample: 1v1 with Gamble (replays exactly)"],
    ["sample_v3_3v3_new_series.txt", "Sample: 3v3 Alchemy & Poker Hand (replays exactly)"],
    ["sample_1v1.txt", "Sample: 1v1 battle"],
    ["sample_1v1_weather.txt", "Sample: 1v1 with weather"],
    ["sample_3v3.txt", "Sample: 3v3 battle"],
    ["sample_changed_numbers.txt", "Sample: older talent numbers"],
  ];
  const pick = $("#simPick"), out = $("#simOut");
  let custom = null;   // a file chosen or text pasted here: { text, name }
  let lastRun = null;  // the last result (its sample battle can be opened in Analyze)
  const tlink = name => `<a class="tlink" href="#wiki/${encodeURIComponent(name)}" data-wiki="${esc(name)}">${esc(name)}</a>`;

  /** Fills the log list: the log open in Analyze, a chosen file or paste, the History battles and the samples. */
  async function fill(select) {
    const keep = select ?? pick.value;
    const opts = [];
    if (custom) opts.push([`custom`, `${custom.name} (chosen here)`]);
    if (lastLog?.hasData) opts.push(["last", `Open in Analyze: ${lastLog.title} (${lastLog.result})`]);
    let items = [];
    try { items = (await History.list()).filter(i => i.text?.includes("=== ANIGAME BATTLE DATA")).slice(0, 30); } catch { }
    const hist = items.map(i => [`hist:${i.id}`, `${i.you} vs ${i.enemy} · ${i.result} · ${new Date(i.at).toLocaleDateString()}`]);
    const group = (label, list) => list.length ? `<optgroup label="${esc(label)}">${list.map(([v, t]) => `<option value="${esc(v)}">${esc(t)}</option>`).join("")}</optgroup>` : "";
    pick.innerHTML = group("This battle", opts) + group("History (this browser)", hist) + group("Samples", SAMPLES.map(([f, t]) => [`sample:${f}`, t]));
    if (keep && [...pick.options].some(o => o.value === keep)) pick.value = keep;
  }

  async function textOf(value) {
    if (value === "custom") return custom;
    if (value === "last") return lastLog;
    if (value.startsWith("hist:")) {
      const id = value.slice(5);
      const item = (await History.list()).find(i => String(i.id) === id);
      return item ? { text: item.text, name: item.name || "battle.txt" } : null;
    }
    if (value.startsWith("sample:")) {
      const f = value.slice(7);
      return { text: await fetch("samples/" + f).then(r => r.text()), name: f };
    }
    return null;
  }

  async function run() {
    const box = $("#simError");
    box.hidden = true;
    const src = await textOf(pick.value);
    if (!src?.text) { box.textContent = "Pick a battle log first."; box.hidden = false; return; }
    const seedText = $("#simSeed").value.trim();
    const body = { text: src.text, battles: +$("#simCount").value, numbers: $("#simNumbers").value, seed: seedText === "" ? null : +seedText };
    $("#simBusy").hidden = false; $("#simGo").disabled = true; out.innerHTML = "";
    try {
      const r = await fetch("/api/simulate", { method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify(body) });
      if (r.status === 429) throw new Error("6 simulations a minute at most: wait a moment and try again");
      const res = await r.json().catch(() => ({}));
      if (!r.ok) throw new Error(res.detail || res.title || r.statusText);
      lastRun = { res, name: src.name, seed: body.seed };
      render(res, src.name);
    } catch (err) {
      box.textContent = "Couldn't simulate the battle: " + err.message; box.hidden = false;
    } finally { $("#simBusy").hidden = true; $("#simGo").disabled = false; }
  }

  // ------------------------------------------------------------------ results
  function render(s, name) {
    const team = s.team ? "3v3" : "1v1";
    const head = `<div class="card"><div class="verdict"><span class="badge ${esc(s.originalResult)}">${esc(s.originalResult)}</span>
        <p>In the saved battle you ${s.originalResult === "VICTORY" ? "won" : s.originalResult === "DEFEAT" ? "lost" : "drew"}${s.originalRounds ? ` in ${s.originalRounds} round${s.originalRounds === 1 ? "" : "s"}` : ""}.
        Here it was fought again ${n0(s.runs[0]?.battles)} time${s.runs[0]?.battles === 1 ? "" : "s"}${s.runs.length > 1 ? " with each set of numbers" : ""}.</p></div>
      <div class="meta">${[s.headline, s.mode, team, name, s.gameVersion && "engine: game " + s.gameVersion, s.elapsedMs < 1000 ? `${s.elapsedMs} ms` : `${(s.elapsedMs / 1000).toFixed(1)} s`].filter(Boolean).map(c => `<span class="chip">${esc(c)}</span>`).join("")}</div>
      ${s.notes?.length ? `<ul class="warns">${s.notes.map(n => `<li>${esc(n)}</li>`).join("")}</ul>` : ""}</div>`;
    const runs = `<div class="${s.runs.length > 1 ? "grid2" : ""} row-cards">${s.runs.map(r => runCard(r, s)).join("")}</div>`;
    const replay = s.replay ? replayCard(s.replay, s) : "";
    const diff = s.runs.length === 2 ? diffCard(s.runs) : "";
    const sides = `<div class="grid2 row-cards">${sideCard(s.you, "you")}${sideCard(s.enemy, "enemy")}</div>`;
    const dmg = s.runs.map(r => damageCard(r, s.runs.length > 1)).join("");
    const sample = s.sampleLog ? `<div class="card"><h2>Watch one simulated battle</h2>
      <p class="small muted" style="margin:0 0 8px">The first simulated battle${s.runs.length > 1 ? " (today's numbers)" : ""} as a full battle log: open it in Analyze for the replay, the timeline and why it was won or lost. It isn't added to your History.</p>
      <button class="btn small-btn" data-sim-open>Open in Analyze</button> <button class="btn ghost small-btn" data-sim-save>Save the log (.txt)</button></div>` : "";
    out.innerHTML = head + replay + runs + diff + sides + dmg + sample;
  }

  function replayCard(r, s) {
    const hp = (a, b) => a === b ? n0(a) : `${n0(b)} → ${n0(a)}`;
    const text = r.identical
      ? `Fought again with its own random seed and the battle's numbers, it ends exactly the same: ${r.result === "VICTORY" ? "you win" : r.result === "DEFEAT" ? "you lose" : "a draw"} in ${r.rounds} rounds with the same HP left. The simulator runs the same engine as the game.`
      : `Fought again with its own seed and numbers it ends differently (${esc(r.result)} in ${r.rounds} rounds, HP you ${hp(r.youHp, r.originalYouHp)}, enemy ${hp(r.enemyHp, r.originalEnemyHp)}): something in this battle isn't in the log yet, so the simulations are close, not exact.`;
    return `<div class="card sim-replay ${r.identical ? "ok" : "off"}"><h2>${r.identical ? "✓" : "≈"} Your battle, replayed</h2>
      <p style="margin:0">${text}</p>
      <p class="small muted" style="margin:6px 0 0">Seed ${esc(r.seed)} · ${esc(r.result)} · ${r.rounds} rounds · HP left: you ${n0(r.youHp)}, enemy ${n0(r.enemyHp)}
        <button class="btn ghost small-btn" data-sim-replay style="margin-left:8px">Open the replay in Analyze</button></p></div>`;
  }

  function runCard(r, s) {
    const seg = (v, cls, label) => v > 0 ? `<i class="${cls}" style="width:${v}%" data-tip="${label}: ${pc(v)}"></i>` : "";
    const same = (s.originalResult === "VICTORY" && r.winRate >= 50) || (s.originalResult === "DEFEAT" && r.lossRate >= 50);
    const verdict = r.battles === 0 ? "No battle could be run." :
      r.winRate >= 75 ? "You win this matchup most of the time." :
      r.winRate >= 55 ? "You're the favorite, but it can go either way." :
      r.winRate >= 45 ? "A coin flip." :
      r.winRate >= 25 ? "The enemy is the favorite." : "The enemy wins this matchup most of the time.";
    const luck = r.battles >= 20 && !same && (s.originalResult === "VICTORY" || s.originalResult === "DEFEAT")
      ? `<p class="small sim-luck">${s.originalResult === "VICTORY" ? "Your win was the lucky outcome" : "Your loss was the unlucky outcome"} with these numbers.</p>` : "";
    return `<div class="card sim-run"><h2>${esc(r.label)} <span class="muted small">${n0(r.battles)} battles</span></h2>
      <div class="sim-big"><b>${pc(r.winRate)}</b><span>win rate</span></div>
      <div class="sim-bar">${seg(r.winRate, "w", "You win")}${seg(r.drawRate, "d", "Draw")}${seg(r.lossRate, "l", "Enemy wins")}</div>
      <p class="sim-verdict">${verdict}</p>${luck}
      <div class="kv"><div><span>Wins</span><b>${n0(r.wins)}</b></div><div><span>Losses</span><b>${n0(r.losses)}</b></div><div><span>Draws</span><b>${n0(r.draws)}</b></div>
        <div><span>Rounds</span><b>${r.avgRounds}</b><span class="small muted">${r.minRounds}–${r.maxRounds}</span></div>
        <div data-tip="Your HP left at the end of the battles you won"><span>HP left (wins)</span><b>${r.wins ? pc(r.avgHpLeftWhenWinning) : "–"}</b></div>
        <div data-tip="The enemy's HP left at the end of the battles you lost"><span>Enemy HP (losses)</span><b>${r.losses ? pc(r.avgEnemyHpLeftWhenLosing) : "–"}</b></div></div></div>`;
  }

  function diffCard([now, then]) {
    const d = Math.round((now.winRate - then.winRate) * 10) / 10;
    const changed = [...lastRun.res.you.talents, ...lastRun.res.enemy.talents].filter(t => t.changes?.length);
    const text = Math.abs(d) < 3 ? "About the same as on the day of the battle: the talent changes since then barely matter here."
      : d > 0 ? `Today's numbers help you: ${pc(d)} more wins than with the battle's numbers.`
      : `Today's numbers hurt you: ${pc(-d)} fewer wins than with the battle's numbers.`;
    const list = changed.length ? `<ul class="sim-changes">${changed.map(t => `<li>${tlink(t.name)}${t.owner ? ` <span class="muted small">(${esc(t.owner)})</span>` : ""}: ${t.changes.map(c => `<code>${esc(c)}</code>`).join(" ")}</li>`).join("")}</ul>`
      : `<p class="small muted" style="margin:6px 0 0">No talent number in this battle changed since then${now.winRate !== then.winRate ? "; a difference comes from the rules (GameBalance)" : ""}.</p>`;
    return `<div class="card"><h2>Today vs then</h2><p style="margin:0">${text}</p>${list}</div>`;
  }

  function sideCard(side, who) {
    const cards = side.cards.map(c => `<li><b>${esc(c.name)}</b> <span class="muted small">${esc(c.rarity)} · ${esc(c.element)} · HP ${n0(c.hp)} ATK ${n0(c.atk)} DEF ${n0(c.def)} SPD ${n0(c.spd)}</span>
      <div>${c.talents.length ? c.talents.map(t => {
        const info = side.talents.find(x => x.name === t && (!x.owner || x.owner === c.name));
        const gone = info && !info.inGameNow ? ` <span class="chip warn" data-tip="Not in the game any more: simulated with the numbers saved in the log">removed</span>` : "";
        const chg = info?.changes?.length ? ` <span class="chip" data-tip="${esc(info.changes.join(" · "))}">changed since</span>` : "";
        return tlink(t) + gone + chg;
      }).join(", ") : `<span class="muted small">no talent</span>`}</div></li>`).join("");
    return `<div class="card side ${who}"><h2><span class="who">${who === "you" ? "YOU" : "ENEMY"}</span>${esc(side.name)}</h2><ul class="members sim-members">${cards}</ul></div>`;
  }

  function damageCard(r, labelled) {
    const side = (list, who) => {
      if (!list?.length) return `<div><h3>${who === "you" ? "You" : "Enemy"}</h3><p class="muted small">No damage.</p></div>`;
      const max = Math.max(...list.map(x => x.average), 1);
      return `<div><h3>${who === "you" ? "You" : "Enemy"}</h3>${list.map(x => `<div class="src-row"><span class="src-name ${x.isTalent ? "tal-name" : ""}">${x.isTalent ? tlink(x.source) : esc(x.source)}</span>
        <span class="src-bars"><i class="dmg-b ${who}" style="width:${100 * x.average / max}%" data-tip="${esc(x.source)}: ${n0(x.average)} damage per battle (${pc(x.share)})"></i></span>
        <span class="src-num">${n0(x.average)} <span class="muted">${pc(x.share)}</span></span></div>`).join("")}</div>`;
    };
    return `<div class="card"><h2>Damage per battle by source${labelled ? ` <span class="muted small">(${esc(r.label.toLowerCase())})</span>` : ""}</h2>
      <div class="grid2" style="margin-top:8px">${side(r.youDamage, "you")}${side(r.enemyDamage, "enemy")}</div></div>`;
  }

  // ------------------------------------------------------------------ wiring
  $("#simGo").addEventListener("click", run);
  $("#simFileLink").addEventListener("click", e => { e.preventDefault(); $("#simFile").click(); });
  $("#simFile").addEventListener("change", async () => {
    const f = $("#simFile").files[0];
    if (!f) return;
    custom = { text: await f.text(), name: f.name };
    $("#simFile").value = "";
    await fill("custom");
  });
  $("#simPasteLink").addEventListener("click", e => { e.preventDefault(); const t = $("#simPaste"); t.hidden = !t.hidden; if (!t.hidden) t.focus(); });
  $("#simPaste").addEventListener("input", async () => {
    const text = $("#simPaste").value;
    custom = text.trim() ? { text, name: "pasted log" } : null;
    await fill(custom ? "custom" : undefined);
  });
  document.addEventListener("click", async e => {
    if (e.target.closest("[data-simulate-last]")) { showTab("simulator"); await fill("last"); run(); return; }
    const h = e.target.closest("[data-simulate-hist]");
    if (h) { showTab("simulator"); await fill("hist:" + h.dataset.simulateHist); run(); return; }
    if (e.target.closest("[data-sim-replay]") && lastRun?.res.replay?.log)
      analyze(new File([lastRun.res.replay.log], "replayed battle.txt", { type: "text/plain" }), { history: false, origin: "simulator" });
    if (e.target.closest("[data-sim-open]") && lastRun?.res.sampleLog)
      analyze(new File([lastRun.res.sampleLog], "simulated battle.txt", { type: "text/plain" }), { history: false, origin: "simulator" });
    if (e.target.closest("[data-sim-save]") && lastRun?.res.sampleLog) {
      const a = document.createElement("a");
      a.href = URL.createObjectURL(new Blob([lastRun.res.sampleLog], { type: "text/plain" }));
      a.download = "simulated battle.txt";
      a.click();
      setTimeout(() => URL.revokeObjectURL(a.href), 1000);
    }
  });
  window.addEventListener("tabshown", e => { if (e.detail === "simulator") fill(); });
  fill();
})();
