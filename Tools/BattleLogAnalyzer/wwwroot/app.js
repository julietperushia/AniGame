// AniGame Battle Log Analyzer: the page talks to the same API that Swagger documents (/api/...).
const $ = (s, el = document) => el.querySelector(s);
const esc = s => String(s ?? "").replace(/[&<>"']/g, c => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[c]));
const n0 = v => Math.round(v ?? 0).toLocaleString("en-US");
const pc = v => (Math.round((v ?? 0) * 10) / 10) + "%";

const KIND_COLORS = {
  Normal: "#7c8aa5", Critical: "#e0a100", Skill: "#6b4fd8", True: "#2bb3c0", Burn: "#e8590c", Poison: "#40a840",
  Bleed: "#c2255c", Reflect: "#9c6ade", Recoil: "#868e96",
};
const kindColor = k => KIND_COLORS[k] || "#a0a7b5";

// ------------------------------------------------------------------ tabs + status
document.querySelectorAll(".tab").forEach(b => b.addEventListener("click", () => {
  document.querySelectorAll(".tab").forEach(x => x.classList.toggle("on", x === b));
  document.querySelectorAll(".panel").forEach(p => p.classList.toggle("on", p.id === "tab-" + b.dataset.tab));
  if (b.dataset.tab === "talents") loadTalents();
  if (b.dataset.tab === "history") renderHistory();
}));
function showTab(name) { document.querySelector(`.tab[data-tab="${name}"]`)?.click(); }

fetch("/api/status").then(r => r.json()).then(s => {
  const el = $("#status");
  el.textContent = s.projectFound ? `Game data: ${s.talents} talents · game ${s.gameVersion ?? "?"}` : "Project not found (see appsettings.json)";
  el.className = "status " + (s.projectFound ? "ok" : "bad");
  el.title = s.projectPath;
}).catch(() => { $("#status").textContent = "API offline"; $("#status").className = "status bad"; });

// ------------------------------------------------------------------ tooltip
const tip = $("#tip");
function showTip(e, text) { tip.textContent = text; tip.hidden = false; moveTip(e); }
function moveTip(e) {
  const x = Math.min(e.clientX + 14, window.innerWidth - tip.offsetWidth - 8);
  const y = Math.min(e.clientY + 14, window.innerHeight - tip.offsetHeight - 8);
  tip.style.left = x + "px"; tip.style.top = y + "px";
}
document.addEventListener("mouseover", e => { const t = e.target.closest("[data-tip]"); if (t) showTip(e, t.dataset.tip); });
document.addEventListener("mousemove", e => { if (!tip.hidden) moveTip(e); });
document.addEventListener("mouseout", e => { if (e.target.closest("[data-tip]")) tip.hidden = true; });

// ------------------------------------------------------------------ analyze
const drop = $("#drop"), fileInput = $("#file");
drop.addEventListener("click", () => fileInput.click());
drop.addEventListener("keydown", e => { if (e.key === "Enter" || e.key === " ") { e.preventDefault(); fileInput.click(); } });
drop.addEventListener("dragover", e => { e.preventDefault(); drop.classList.add("over"); });
drop.addEventListener("dragleave", () => drop.classList.remove("over"));
drop.addEventListener("drop", e => { e.preventDefault(); drop.classList.remove("over"); if (e.dataTransfer.files[0]) analyze(e.dataTransfer.files[0]); });
fileInput.addEventListener("change", () => { if (fileInput.files[0]) analyze(fileInput.files[0]); fileInput.value = ""; });

document.querySelectorAll("[data-sample]").forEach(a => a.addEventListener("click", async e => {
  e.preventDefault();
  const name = a.dataset.sample;
  const text = await fetch("samples/" + name).then(r => r.text());
  analyze(new File([text], name, { type: "text/plain" }));
}));

/** Analyzes a log file. opts.history = false skips saving it (re-opened from history); opts.origin labels where it came from. */
async function analyze(file, opts = {}) {
  showTab("analyze");
  $("#error").hidden = true; $("#busy").hidden = false; $("#report").hidden = true;
  try {
    const text = await file.text();
    const fd = new FormData(); fd.append("file", new File([text], file.name, { type: "text/plain" }));
    const r = await fetch("/api/analyze", { method: "POST", body: fd });
    if (r.status === 429) throw new Error("too many analyses in a minute, wait a moment and try again");
    const body = await r.json();
    if (!r.ok) throw new Error(body.detail || body.title || r.statusText);
    render(body, file.name, opts.origin);
    drop.classList.add("compact");
    if (opts.history !== false && (body.rounds > 0 || body.hasDataBlock)) History.add(text, body, file.name, opts.origin).catch(() => {});
  } catch (err) {
    $("#error").textContent = "Couldn't analyze the file: " + err.message; $("#error").hidden = false;
  } finally { $("#busy").hidden = true; }
}

// ------------------------------------------------------------------ sent from the game (ANALYZE IN BROWSER): /?log=<id>
(async () => {
  const id = new URLSearchParams(location.search).get("log");
  if (!id) return;
  history.replaceState(null, "", location.pathname); // a refresh shouldn't fetch it again
  $("#busy").textContent = "Loading the battle sent from the game..."; $("#busy").hidden = false;
  try {
    const r = await fetch("/api/inbox/" + encodeURIComponent(id));
    if (!r.ok) { const b = await r.json().catch(() => ({})); throw new Error(b.detail || r.statusText); }
    const text = await r.text();
    await analyze(new File([text], "battle from the game.txt", { type: "text/plain" }), { origin: "game" });
  } catch (err) {
    $("#error").textContent = "Couldn't open the battle sent from the game: " + err.message; $("#error").hidden = false;
  } finally { $("#busy").hidden = true; $("#busy").textContent = "Analyzing…"; }
})();

function render(a, fileName, origin) {
  const out = $("#report");
  out.innerHTML = [
    verdictCard(a, fileName, origin),
    reasonsCard(a),
    `<div class="grid2 row-cards">${sideCard(a.you, "you", a)}${sideCard(a.enemy, "enemy", a)}</div>`,
    replayCard(a),
    timelineCard(a),
    `<div class="grid2 row-cards">${statsCard(a)}${damageCard(a)}</div>`,
    sourcesCard(a),
    cardsCard(a),
    suggestionsCard(a),
    counterplayCard(a),
    matchupsCard(a),
    changesCard(a.changes),
  ].join("");
  out.hidden = false;
  wireChart(a);
  wireReplay(a);
}

function verdictCard(a, fileName, origin) {
  const chips = [
    origin === "game" && "sent from the game",
    a.headline, a.mode, a.savedAt && "saved " + a.savedAt, a.gameVersion && "game " + a.gameVersion,
    `${a.rounds} round${a.rounds === 1 ? "" : "s"}`, fileName,
  ].filter(Boolean).map(c => `<span class="chip">${esc(c)}</span>`).join("");
  const dataChip = a.hasDataBlock ? `<span class="chip">exact data</span>` : `<span class="chip warn">text only (older log)</span>`;
  const warns = a.warnings?.length ? `<ul class="warns">${a.warnings.map(w => `<li>${esc(w)}</li>`).join("")}</ul>` : "";
  const series = a.series?.notes?.length ? `<div class="meta">${a.series.notes.map(s => `<span class="chip">${esc(s)}</span>`).join("")}</div>` : "";
  return `<div class="card"><div class="verdict"><span class="badge ${esc(a.result)}">${esc(a.result)}</span><p>${esc(a.verdict)}</p></div>
    <div class="meta">${chips}${dataChip}</div>${series}${warns}</div>`;
}

function reasonsCard(a) {
  if (!a.reasons?.length) return "";
  const max = Math.max(...a.reasons.map(r => r.weight), 1);
  const rows = a.reasons.map(r => `<div class="reason ${esc(r.favors)}"><div class="bar"></div>
      <div><div class="t">${esc(r.title)}</div><div class="d">${esc(r.detail)}</div></div>
      <div class="w">${esc(r.category)}<span class="weight" data-tip="How much this decided the battle"><i style="width:${Math.round(100 * r.weight / max)}%"></i></span></div></div>`).join("");
  return `<div class="card"><h2>Why ${a.result === "VICTORY" ? "you won" : a.result === "DEFEAT" ? "you lost" : "it ended this way"}</h2>
    <div class="legend"><span><i class="dot you"></i>helped you</span><span><i class="dot enemy"></i>helped the enemy</span><span><i class="dot none"></i>neutral</span></div>${rows}</div>`;
}

function talentChip(t) {
  const flag = t.dataStatus && t.dataStatus !== "same" && t.dataStatus !== "unknown" ? `<span class="flag ${esc(t.dataStatus)}">${esc(t.dataStatus)}</span>` : "";
  const tipText = [t.name + (t.active ? " (active)" : " (passive)"), t.series && "Series: " + t.series, t.owner && "Card: " + t.owner,
    t.description, t.triggers ? `Worked ${t.triggers} time${t.triggers === 1 ? "" : "s"} in this battle` : "Not seen working in the log"].filter(Boolean).join("\n");
  return `<span class="tal" data-tip="${esc(tipText)}">${t.series ? `<span class="series">${esc(t.series)}</span> ` : ""}${esc(t.name)}${t.triggers ? ` <span class="x">×${t.triggers}</span>` : ""}${flag}</span>`;
}

function sideCard(s, who, a) {
  const st = s.stats || {};
  const members = s.cards?.length ? `<ul class="members">${s.cards.map(c => `<li><b>${esc(c.name)}</b> <span class="muted">${esc(c.rarity)} · ${esc(c.element)} · HP ${n0(c.stats.hp)} ATK ${n0(c.stats.atk)} DEF ${n0(c.stats.def)} SPD ${n0(c.stats.spd)}</span></li>`).join("")}</ul>` : "";
  const label = who === "you" ? "YOU" : "ENEMY";
  return `<div class="card side ${who}"><h2><span class="who">${label}</span>${esc(s.name)} <span class="muted small">${esc([s.rarity, (s.elements || []).join("/")].filter(Boolean).join(" · "))}</span></h2>
    <div class="small muted">HP at the end: ${n0(s.endHp)} / ${n0(s.maxHp)} (${pc(s.endHpPercent)})</div>
    <div class="hpbar"><i style="width:${Math.max(0, Math.min(100, s.endHpPercent))}%"></i></div>
    <div class="kv"><div><span>${s.team ? "Team HP" : "Max HP"}</span><b>${n0(st.maxHp)}</b></div><div><span>ATK</span><b>${n0(st.atk)}</b></div><div><span>DEF</span><b>${n0(st.def)}</b></div><div><span>SPD</span><b>${n0(st.spd)}</b></div></div>
    ${members}
    <h3>Talents</h3><div class="talents">${(s.talents || []).map(talentChip).join("") || '<span class="muted small">none</span>'}</div></div>`;
}

function statsCard(a) {
  const y = a.you, e = a.enemy;
  const rows = [
    ["Damage dealt", y.damageDealt, e.damageDealt, true],
    ["Damage per round", y.damagePerRound, e.damagePerRound, true],
    ["Damage taken", y.damageTaken, e.damageTaken, false],
    ["Healing", y.healing, e.healing, true],
    ["Self damage", y.selfDamage, e.selfDamage, false],
    ["Attacks", y.attacks, e.attacks, null],
    ["Critical hits", `${y.crits} (${pc(y.critRate)})`, `${e.crits} (${pc(e.critRate)})`, null, y.critRate, e.critRate, true],
    ["Attacks dodged / missed", y.attacksAvoided, e.attacksAvoided, false],
    ["Dodges", y.dodges, e.dodges, true],
    ["Turns lost", sum(y.turnsSkipped), sum(e.turnsSkipped), false],
    ["Element (avg)", "x" + (y.averageElement ?? 1).toFixed(3), "x" + (e.averageElement ?? 1).toFixed(3), null, y.averageElement, e.averageElement, true],
    ["Biggest hit", y.biggestHit ? `${n0(y.biggestHit.amount)} (R${y.biggestHit.round})` : "-", e.biggestHit ? `${n0(e.biggestHit.amount)} (R${e.biggestHit.round})` : "-", null, y.biggestHit?.amount ?? 0, e.biggestHit?.amount ?? 0, true],
  ];
  const body = rows.map(([label, yv, ev, higherBetter, ys, es, hb2]) => {
    let a1 = typeof yv === "number" ? yv : ys, b1 = typeof ev === "number" ? ev : es, hb = higherBetter ?? hb2;
    let yb = "", eb = "";
    if (hb != null && a1 != null && b1 != null && a1 !== b1) { const youBetter = hb ? a1 > b1 : a1 < b1; (youBetter ? (yb = "better") : (eb = "better")); }
    const f = v => typeof v === "number" ? n0(v) : esc(v);
    return `<tr><td>${label}</td><td class="you-c ${yb}">${f(yv)}</td><td class="foe-c ${eb}">${f(ev)}</td></tr>`;
  }).join("");
  const skills = skillLines(a);
  return `<div class="card"><h2>Battle numbers</h2><table><thead><tr><th></th><th class="you-c">You</th><th class="foe-c">Enemy</th></tr></thead><tbody>${body}</tbody></table>${skills}</div>`;
}
const sum = o => Object.values(o || {}).reduce((s, v) => s + v, 0);
function skillLines(a) {
  const part = (s, cls) => Object.entries(s.skills || {}).map(([k, v]) => `<span class="chip ${cls}">${esc(k)} ×${v}</span>`).join(" ");
  const y = part(a.you, "you-c"), e = part(a.enemy, "foe-c");
  return y || e ? `<h3>Skills cast</h3><div class="meta">${y}${e}</div>` : "";
}

function damageCard(a) {
  const kinds = new Set([...Object.keys(a.you.damageByKind || {}), ...Object.keys(a.enemy.damageByKind || {})]);
  const bar = (s, label) => {
    const total = Math.max(1, s.damageDealt);
    const segs = Object.entries(s.damageByKind || {}).map(([k, v]) => `<i style="width:${100 * v / total}%;background:${kindColor(k)}" data-tip="${esc(k)}: ${n0(v)} (${pc(100 * v / total)})"></i>`).join("");
    return `<div class="dmg"><div class="lbl"><span>${label}</span><span>${n0(s.damageDealt)}</span></div><div class="stack">${segs}</div></div>`;
  };
  const keys = [...kinds].map(k => `<span><i class="sw" style="background:${kindColor(k)}"></i>${esc(k)}</span>`).join("");
  const big = (s, who) => s.biggestHit?.text ? `<div class="small muted" style="margin-top:6px">${who} biggest hit (round ${s.biggestHit.round}): ${esc(s.biggestHit.text)}</div>` : "";
  return `<div class="card"><h2>Where the damage came from</h2>${bar(a.you, "You dealt")}${bar(a.enemy, "Enemy dealt")}<div class="keys">${keys}</div>${big(a.you, "Your")}${big(a.enemy, "Enemy's")}</div>`;
}

// ------------------------------------------------------------------ HP timeline (SVG)
function timelineCard(a) {
  const pts = a.timeline || [];
  if (pts.length < 2) return "";
  // drawn at the card's real width so the labels stay 11px on any screen
  const w = Math.max(320, Math.min(1100, document.querySelector("main").clientWidth - 76));
  const h = w < 500 ? 200 : 250, l = 40, r = 96, t = 14, b = 28, iw = w - l - r, ih = h - t - b;
  const x = i => l + (pts.length === 1 ? 0 : i * iw / (pts.length - 1));
  const y = v => t + ih - (v / 100) * ih;
  const path = key => pts.map((p, i) => `${i ? "L" : "M"}${x(i).toFixed(1)},${y(p[key]).toFixed(1)}`).join("");
  const grid = [0, 25, 50, 75, 100].map(v => `<line class="grid" x1="${l}" x2="${l + iw}" y1="${y(v)}" y2="${y(v)}"/><text class="axis" x="${l - 6}" y="${y(v) + 4}" text-anchor="end">${v}%</text>`).join("");
  const step = Math.max(1, Math.ceil(pts.length / 12));
  const xl = pts.map((p, i) => i % step === 0 || i === pts.length - 1 ? `<text class="axis" x="${x(i)}" y="${h - 8}" text-anchor="middle">R${p.round}</text>` : "").join("");
  let tp = "";
  const ti = a.turningPoint ? pts.findIndex(p => p.round === a.turningPoint.round) : -1;
  if (ti >= 0) tp = `<line class="tp" x1="${x(ti)}" x2="${x(ti)}" y1="${t}" y2="${t + ih}"/><text class="tpl" x="${x(ti) + 4}" y="${t + ih - 6}">turning point</text>`;
  const last = pts[pts.length - 1];
  const ends = `<text class="axis youf" x="${l + iw + 6}" y="${y(last.youHpPercent) + 4}">You ${pc(last.youHpPercent)}</text>
    <text class="axis foef" x="${l + iw + 6}" y="${y(last.enemyHpPercent) + 4 + (Math.abs(last.youHpPercent - last.enemyHpPercent) < 7 ? 12 : 0)}">Enemy ${pc(last.enemyHpPercent)}</text>`;
  const hovers = pts.map((p, i) => {
    const half = iw / Math.max(1, pts.length - 1) / 2;
    return `<rect class="hover" x="${x(i) - half}" y="${t}" width="${half * 2}" height="${ih}" data-tip="Round ${p.round}\nYou: ${pc(p.youHpPercent)} HP, dealt ${n0(p.youDamage)}\nEnemy: ${pc(p.enemyHpPercent)} HP, dealt ${n0(p.enemyDamage)}"/>`;
  }).join("");
  return `<div class="card"><h2>HP race (end of each round)</h2>
    <svg class="chart" viewBox="0 0 ${w} ${h}" role="img" aria-label="HP of both sides per round">${grid}${xl}${tp}
      <path d="${path("enemyHpPercent")}" class="foe" fill="none" stroke-width="2.5" stroke-linejoin="round"/>
      <path d="${path("youHpPercent")}" class="you" fill="none" stroke-width="2.5" stroke-linejoin="round"/>${ends}${hovers}</svg>
    ${a.turningPoint ? `<div class="tp-text"><b>Turning point:</b> ${esc(a.turningPoint.detail)}</div>` : ""}</div>`;
}
function wireChart() { /* hover handled by the shared data-tip tooltip */ }

// ------------------------------------------------------------------ suggestions + data changes
function suggestionsCard(a) {
  if (!a.suggestions?.length) return "";
  return `<div class="card"><h2>${a.result === "VICTORY" ? "To win even faster" : "What could turn it around"}</h2>${a.suggestions.map(s =>
    `<div class="sugg"><span class="k">${esc(s.kind)}</span><b>${esc(s.title)}</b><div class="d">${esc(s.detail)}</div>
      ${s.answers?.length ? `<div class="answers">answers: ${s.answers.map(x => `<span class="chip">${esc(x)}</span>`).join("")}</div>` : ""}
      ${s.measured ? `<div class="measured">${esc(s.measured)}</div>` : ""}
      ${s.description ? `<div class="desc">${esc(s.description)}</div>` : ""}</div>`).join("")}</div>`;
}

function ctrChip(o, against) {
  const pct = o.matrixWinRate != null ? Math.round(o.matrixWinRate) : null;
  const tipText = o.talent + " (" + o.kind + "): " + o.why + (pct != null && !o.fromMatrix ? `\nMeasured 1v1 (talent alone): ${pct}% vs ${against}` : "") + (o.youHave ? "\nYou already have it." : "");
  return `<span class="ctr ${o.youHave ? "have" : ""} ${esc(o.kind)} ${o.fromMatrix ? "matrix" : ""}" data-tip="${esc(tipText)}">${esc(o.talent)}${pct != null ? ` <span class="pct ${pct >= 60 ? "hi" : pct < 45 ? "lo" : ""}">${pct}%</span>` : ""}${o.youHave ? " ✓" : ""}</span>`;
}

function counterplayCard(a) {
  if (!a.counterplay?.length) return "";
  const rows = a.counterplay.map(e => `<div class="cp"><div class="cp-t">${e.series ? `<span class="series">${esc(e.series)}</span> ` : ""}<b>${esc(e.talent)}</b>${e.triggers ? ` <span class="x">×${e.triggers}</span>` : ""}</div>
    <div class="cp-o">${e.options.map(o => ctrChip(o, e.talent)).join("")}</div></div>`).join("");
  return `<div class="card"><h2>How to counter the enemy's talents</h2><div class="small muted" style="margin-bottom:6px">Hover a counter to see why it works. Blue outline = active talent, dashed = an element, dotted = found by the talent matrix, % = measured 1v1 win rate against that talent (each alone), ✓ = your side already has it.</div>${rows}</div>`;
}

function sumClass(s) { return s === "likely nerfed" ? "nerf" : s === "likely buffed" ? "buff" : s === "mixed" ? "mixed" : "other"; }
function fieldList(fields) {
  return `<div class="fields">${(fields || []).map(f => `<span class="f ${esc(f.effect)}" data-tip="${f.effect === "?" ? "Can't tell if this helps" : "Likely a " + f.effect + " (a guess from the name)"}">${esc(f.field)}: ${esc(f.then)} → ${esc(f.now)}</span>`).join("")}</div>`;
}
function changeRows(list) {
  return list.map(c => `<div class="change"><b>${esc(c.talent)}</b>${c.nowName ? ` → <b>${esc(c.nowName)}</b>` : ""} <span class="muted small">(${esc(c.side)})</span>
    <span class="flag ${esc(c.status)}">${esc(c.status)}</span>${c.summary && c.status !== "removed" ? `<span class="sum ${sumClass(c.summary)}">${esc(c.summary)}</span>` : ""}
    ${c.status === "removed" ? `<div class="small muted">${esc(c.summary)}</div>` : fieldList(c.fields)}</div>`).join("");
}
function changesCard(ch) {
  if (!ch) return "";
  const rules = ch.rules?.length ? `<h3>Rules (GameBalance)</h3>${fieldList(ch.rules)}` : "";
  return `<div class="card"><h2>Changed since this battle</h2><div class="small muted">${esc(ch.note)}</div>
    ${ch.talents?.length ? changeRows(ch.talents) : ""}${rules}</div>`;
}

// ------------------------------------------------------------------ compare
$("#compareBtn").addEventListener("click", async () => {
  const o = $("#older").files[0], n = $("#newer").files[0];
  const err = $("#compareError"); err.hidden = true;
  if (!o || !n) { err.textContent = "Pick both logs first."; err.hidden = false; return; }
  const fd = new FormData(); fd.append("older", o); fd.append("newer", n);
  try {
    const r = await fetch("/api/compare", { method: "POST", body: fd });
    const c = await r.json();
    if (!r.ok) throw new Error(c.detail || c.title || r.statusText);
    $("#compareOut").innerHTML = `<div class="card"><h2>${esc(c.olderSavedAt ?? "older")} (${esc(c.olderResult)}) → ${esc(c.newerSavedAt ?? "newer")} (${esc(c.newerResult)})</h2>
      ${(c.notes || []).map(x => `<div class="small muted">${esc(x)}</div>`).join("")}
      ${changeRows(c.talents || [])}${c.rules?.length ? `<h3>Rules (GameBalance)</h3>${fieldList(c.rules)}` : ""}</div>`;
  } catch (e) { err.textContent = "Couldn't compare: " + e.message; err.hidden = false; }
});

// ------------------------------------------------------------------ talents now
let talentTimer = null, talentsLoaded = false, counterTable = null, situationTable = null;
function loadTalents() {
  if (talentsLoaded) return; talentsLoaded = true; queryTalents();
}
$("#search").addEventListener("input", () => { clearTimeout(talentTimer); talentTimer = setTimeout(queryTalents, 200); });
$("#kind").addEventListener("change", queryTalents);
async function queryTalents() {
  const q = new URLSearchParams();
  if ($("#search").value.trim()) q.set("search", $("#search").value.trim());
  if ($("#kind").value) q.set("active", $("#kind").value);
  const list = await fetch("/api/talents?" + q).then(r => r.json()).catch(() => []);
  counterTable = counterTable || await fetch("/api/counters").then(r => r.json()).catch(() => ({}));
  situationTable = situationTable || await fetch("/api/counters/situations").then(r => r.json()).catch(() => ({}));
  const ctr = t => (counterTable[t.name] || []).map(o => ctrChip(o, t.name)).join("");
  // what this talent is good against: enemy talents it answers, then battle situations
  const good = t => [...Object.entries(counterTable), ...Object.entries(situationTable)]
    .map(([k, opts]) => [k, opts.find(o => o.talent === t.name)]).filter(([, o]) => o)
    .map(([k, o]) => `<span class="ctr ${situationTable[k] ? "situation" : ""}" data-tip="${esc(o.why)}">${esc(k)}</span>`).join("");
  $("#talentList").innerHTML = list.length ? list.map(t => `<div class="card"><b>${esc(t.name)}</b> <span class="muted small">${t.active ? "active" : "passive"} · ${esc(t.className)}${t.group ? " · " + esc(t.group) : ""}</span>
    ${t.series ? `<div class="small" style="color:var(--accent);font-weight:700">${esc(t.series)}</div>` : ""}
    <div class="small">${esc(t.description || "")}</div>
    <div class="fields">${Object.entries(t.fields || {}).map(([k, v]) => `<span class="f">${esc(k)}: ${esc(v)}</span>`).join("")}</div>
    ${good(t) ? `<div class="cp-o" style="margin-top:6px"><span class="small muted">Good against:</span> ${good(t)}</div>` : ""}
    ${ctr(t) ? `<div class="cp-o" style="margin-top:6px"><span class="small muted">Countered by:</span> ${ctr(t)}</div>` : ""}</div>`).join("")
    : `<div class="muted">No talents found${$("#search").value ? " for that search" : " (is the project path right?)"}.</div>`;
}

// ------------------------------------------------------------------ damage & healing by source (log v2: exact per talent)
function sourcesCard(a) {
  const side = (s, who) => {
    const list = (s.contributions || []).filter(c => c.damage + c.healing > 0);
    if (!list.length) return "";
    const max = Math.max(...list.map(c => Math.max(c.damage, c.healing)), 1);
    const rows = list.map(c => `<div class="src-row"><span class="src-name ${c.isTalent ? "tal-name" : ""}">${esc(c.source)}</span>
      <span class="src-bars">${c.damage ? `<i class="dmg-b ${who}" style="width:${100 * c.damage / max}%" data-tip="${esc(c.source)}: ${n0(c.damage)} damage (${pc(c.damageShare)} of ${who === "you" ? "yours" : "its"})"></i>` : ""}
      ${c.healing ? `<i class="heal-b" style="width:${100 * c.healing / max}%" data-tip="${esc(c.source)}: ${n0(c.healing)} healing"></i>` : ""}</span>
      <span class="src-num">${c.damage ? n0(c.damage) : ""}${c.damage && c.healing ? " / " : ""}${c.healing ? `<span class="heal-t">+${n0(c.healing)}</span>` : ""}</span></div>`).join("");
    return `<div><h3>${who === "you" ? "You" : "Enemy"}</h3>${rows}</div>`;
  };
  const exact = a.replay?.some(f => f.src);
  const y = side(a.you, "you"), e = side(a.enemy, "enemy");
  if (!y && !e) return "";
  return `<div class="card"><h2>Damage and healing by source</h2>
    <div class="small muted">${exact ? "Exact: every event in this log names the talent that made it." : "Estimated from damage types (logs saved before the update don't name talents)."} <span class="sw dmg-key"></span>damage <span class="sw heal-key"></span>healing</div>
    <div class="grid2" style="margin-top:8px">${y}${e}</div></div>`;
}

// ------------------------------------------------------------------ 3v3: each card
function cardsCard(a) {
  const table = (s, who) => {
    if (!s.cardStats?.length) return "";
    const rows = s.cardStats.map(c => `<tr><td>${c.mvp ? '<span class="mvp" data-tip="Most damage + healing on the team">MVP</span> ' : ""}<b>${esc(c.name)}</b> <span class="muted small">${esc(c.element || "")}</span>
      <div class="small muted">${esc((c.talents || []).join(" + "))}</div></td>
      <td>${n0(c.damage)}<div class="share"><i class="${who}" style="width:${c.damageShare}%"></i></div></td><td>${pc(c.damageShare)}</td>
      <td>${c.healing ? n0(c.healing) : "-"}</td><td>${c.attacks}</td><td>${c.crits}</td><td>${c.dodged}</td><td>${c.skills}</td><td>${c.turnsLost}</td></tr>`).join("");
    return `<h3>${who === "you" ? "Your team" : "Enemy team"}</h3><table class="cards-t"><thead><tr><th>Card</th><th>Damage</th><th>Share</th><th>Healing</th><th>Attacks</th><th>Crits</th><th>Dodged</th><th>Skills</th><th>Turns lost</th></tr></thead><tbody>${rows}</tbody></table>`;
  };
  const html = table(a.you, "you") + table(a.enemy, "enemy");
  return html ? `<div class="card"><h2>Each card's part (3v3)</h2><div class="small muted">The team shares one HP pool, so this shows what each card did.</div><div class="scroll-x">${html}</div></div>` : "";
}

// ------------------------------------------------------------------ matchups from the 1v1 talent matrix
function matchupsCard(a) {
  if (!a.matchups?.length) return a.matrixNote ? "" : "";
  const you = [...new Set(a.matchups.map(m => m.you))], foe = [...new Set(a.matchups.map(m => m.enemy))];
  const get = (y, e) => a.matchups.find(m => m.you === y && m.enemy === e);
  const cell = m => { if (!m) return `<td class="muted">-</td>`; const v = m.winRate; const cls = v >= 60 ? "good" : v <= 40 ? "bad" : "even";
    return `<td class="wr ${cls}" data-tip="${esc(`${m.you} vs ${m.enemy}: ${Math.round(v)}% (each alone on equal cards)`)}">${Math.round(v)}%</td>`; };
  return `<div class="card"><h2>Talent matchups (1v1 talent matrix)</h2><div class="small muted">${esc(a.matrixNote || "")} Each talent alone on equal cards, so it shows raw strength, not how they work together.</div>
    <div class="scroll-x"><table class="mx"><thead><tr><th>You \\ Enemy</th>${foe.map(f => `<th>${esc(f)}</th>`).join("")}</tr></thead>
    <tbody>${you.map(y => `<tr><td><b>${esc(y)}</b></td>${foe.map(f => cell(get(y, f))).join("")}</tr>`).join("")}</tbody></table></div></div>`;
}

// ------------------------------------------------------------------ battle replay
const MOON = ["NEW MOON", "CRESCENT", "FULL MOON", "CRESCENT"];
let replayState = null;
function replayCard(a) {
  if (!a.replay?.length) return "";
  const rounds = a.replay[a.replay.length - 1].r;
  return `<div class="card" id="replay"><h2>Battle replay</h2>
    <div class="rp-bars">
      <div class="rp-side you"><div class="rp-name">${esc(a.you.name)}</div><div class="rp-hp"><i class="hp"></i><i class="sh"></i></div><div class="rp-mp"><i></i></div><div class="rp-num small"></div></div>
      <div class="rp-mid"><div class="rp-round"></div><div class="rp-series small muted"></div></div>
      <div class="rp-side enemy"><div class="rp-name">${esc(a.enemy.name)}</div><div class="rp-hp"><i class="hp"></i><i class="sh"></i></div><div class="rp-mp"><i></i></div><div class="rp-num small"></div></div>
    </div>
    <div class="rp-controls">
      <button class="rp-btn" data-rp="start" aria-label="Start" data-tip="Start">⏮</button>
      <button class="rp-btn" data-rp="prevRound" aria-label="Previous round" data-tip="Previous round">«</button>
      <button class="rp-btn" data-rp="prev" aria-label="Step back" data-tip="Step back (←)">‹</button>
      <button class="rp-btn play" data-rp="play" aria-label="Play">▶</button>
      <button class="rp-btn" data-rp="next" aria-label="Step forward" data-tip="Step forward (→)">›</button>
      <button class="rp-btn" data-rp="nextRound" aria-label="Next round" data-tip="Next round">»</button>
      <button class="rp-btn" data-rp="end" aria-label="End" data-tip="End">⏭</button>
      <input type="range" class="rp-slider" min="0" max="${a.replay.length - 1}" value="0" aria-label="Replay position">
      <select class="rp-speed" aria-label="Speed"><option value="250">1x</option><option value="120" selected>2x</option><option value="50">5x</option></select>
      ${a.turningPoint ? `<button class="rp-btn tp-btn" data-rp="tp" data-tip="Jump to the turning point">Turning point (R${a.turningPoint.round})</button>` : ""}
    </div>
    <div class="rp-log" aria-live="polite"></div>
    <div class="small muted">${a.replay.length} steps over ${rounds} rounds. Click a log line to jump to it.</div></div>`;
}

function wireReplay(a) {
  const root = $("#replay");
  if (replayState?.timer) clearInterval(replayState.timer);
  if (!root) { replayState = null; return; }
  const frames = a.replay, slider = root.querySelector(".rp-slider");
  const st = replayState = { i: 0, timer: null };
  const bar = (side, f) => {
    const el = root.querySelector(`.rp-side.${side}`), o = side === "you" ? 0 : 2;
    const hp = f.hp[o], max = Math.max(1, f.hp[o + 1]), sh = f.sh ? f.sh[side === "you" ? 0 : 1] : 0;
    el.querySelector(".hp").style.width = Math.max(0, Math.min(100, 100 * hp / max)) + "%";
    el.querySelector(".sh").style.width = Math.max(0, Math.min(100, 100 * sh / max)) + "%";
    const mp = f.mp ? 100 * f.mp[o] / Math.max(1, f.mp[o + 1]) : 0;
    el.querySelector(".rp-mp i").style.width = Math.max(0, Math.min(100, mp)) + "%";
    el.querySelector(".rp-num").textContent = `${n0(hp)} / ${n0(max)} HP${sh ? ` · shield ${n0(sh)}` : ""}${f.mp ? ` · mana ${f.mp[o]}` : ""}`;
  };
  const line = (f, i) => `<div class="rp-line ${f.a || ""} ${i === st.i ? "now" : ""}" data-i="${i}"><span class="rp-r">R${f.r}</span>${f.m ? `<span class="chip">${esc(f.m)}</span>` : ""}${f.src ? `<span class="rp-src">${esc(f.src)}</span>` : ""}${esc(f.x || f.t)}</div>`;
  const show = i => {
    st.i = Math.max(0, Math.min(frames.length - 1, i));
    const f = frames[st.i];
    slider.value = st.i;
    bar("you", f); bar("enemy", f);
    root.querySelector(".rp-round").textContent = `Round ${f.r}`;
    const series = [f.moon != null && f.moon >= 0 ? `🌙 ${MOON[((f.moon % 4) + 4) % 4]}` : "", f.bal != null ? `Balance ${f.bal < 0 ? "YIN " + -f.bal : f.bal > 0 ? "YANG " + f.bal : "0"}` : "",
                    f.notes ? `Notes ${f.notes[0]} / ${f.notes[1]}` : ""].filter(Boolean).join(" · ");
    root.querySelector(".rp-series").textContent = series;
    const from = Math.max(0, st.i - 6), to = Math.min(frames.length, st.i + 3);
    root.querySelector(".rp-log").innerHTML = frames.slice(from, to).map((g, k) => line(g, from + k)).join("");
  };
  const stop = () => { if (st.timer) { clearInterval(st.timer); st.timer = null; } root.querySelector(".play").textContent = "▶"; root.querySelector(".play").setAttribute("aria-label", "Play"); };
  const play = () => {
    if (st.timer) return stop();
    if (st.i >= frames.length - 1) show(0);
    root.querySelector(".play").textContent = "⏸"; root.querySelector(".play").setAttribute("aria-label", "Pause");
    st.timer = setInterval(() => { if (st.i >= frames.length - 1) return stop(); show(st.i + 1); }, +root.querySelector(".rp-speed").value);
  };
  const roundStart = (r, dir) => {
    if (dir < 0) { const k = frames.findIndex(f => f.r === r); return k < 0 ? 0 : k; }
    const k = frames.findIndex(f => f.r > r); return k < 0 ? frames.length - 1 : k;
  };
  root.addEventListener("click", e => {
    const b = e.target.closest("[data-rp]"), l = e.target.closest(".rp-line");
    if (l) { stop(); return show(+l.dataset.i); }
    if (!b) return;
    const f = frames[st.i];
    switch (b.dataset.rp) {
      case "start": stop(); show(0); break;
      case "end": stop(); show(frames.length - 1); break;
      case "prev": stop(); show(st.i - 1); break;
      case "next": stop(); show(st.i + 1); break;
      case "prevRound": stop(); show(roundStart(st.i > 0 && frames[st.i - 1].r === f.r && frames.findIndex(x => x.r === f.r) < st.i ? f.r : f.r - 1, -1)); break;
      case "nextRound": stop(); show(roundStart(f.r, 1)); break;
      case "play": play(); break;
      case "tp": stop(); show(roundStart(a.turningPoint.round, -1)); break;
    }
  });
  slider.addEventListener("input", () => { stop(); show(+slider.value); });
  root.querySelector(".rp-speed").addEventListener("change", () => { if (st.timer) { stop(); play(); } });
  show(0);
}

// ------------------------------------------------------------------ history (kept in this browser only: IndexedDB)
const History = (() => {
  const DB = "anigame-battle-analyzer", STORE = "battles", MAX = 200;
  let dbp = null, memory = [];
  const open = () => dbp ??= new Promise((res, rej) => {
    try {
      const r = indexedDB.open(DB, 1);
      r.onupgradeneeded = () => r.result.createObjectStore(STORE, { keyPath: "id", autoIncrement: true });
      r.onsuccess = () => res(r.result); r.onerror = () => rej(r.error);
    } catch (e) { rej(e); }
  });
  const run = async (mode, fn) => {
    const db = await open();
    return new Promise((res, rej) => {
      const t = db.transaction(STORE, mode), req = fn(t.objectStore(STORE));
      t.oncomplete = () => res(req?.result); t.onerror = () => rej(t.error);
    });
  };
  const summary = (text, a, name, origin) => ({
    at: Date.now(), name, origin: origin || "file", result: a.result, headline: a.headline, mode: a.mode, rounds: a.rounds, verdict: a.verdict,
    you: a.you.name, enemy: a.enemy.name, youTalents: a.you.talents.map(t => t.name), enemyTalents: a.enemy.talents.map(t => t.name),
    reasons: a.reasons.slice(0, 4).map(r => ({ title: r.title, favors: r.favors, category: r.category })), text,
  });
  return {
    async add(text, a, name, origin) {
      const item = summary(text, a, name, origin);
      try {
        await run("readwrite", s => s.add(item));
        const all = await this.list();
        for (const old of all.slice(MAX)) await this.remove(old.id);
      } catch { item.id = Date.now(); memory.unshift(item); memory = memory.slice(0, MAX); }
    },
    async list() {
      try { return ((await run("readonly", s => s.getAll())) || []).sort((x, y) => y.at - x.at); }
      catch { return memory; }
    },
    async remove(id) { try { await run("readwrite", s => s.delete(id)); } catch { memory = memory.filter(m => m.id !== id); } },
    async clear() { try { await run("readwrite", s => s.clear()); } catch { memory = []; } },
  };
})();

async function renderHistory() {
  const box = $("#historyList"), stats = $("#historyStats");
  const items = await History.list();
  if (!items.length) { stats.innerHTML = ""; box.innerHTML = `<div class="muted">No battles yet. Every log you analyze here is kept in this browser (nothing is stored on the server).</div>`; return; }
  const wins = items.filter(i => i.result === "VICTORY").length, losses = items.filter(i => i.result === "DEFEAT").length, draws = items.filter(i => i.result === "DRAW").length;
  const count = arr => Object.entries(arr.reduce((m, k) => (m[k] = (m[k] || 0) + 1, m), {})).sort((x, y) => y[1] - x[1]);
  const lost = items.filter(i => i.result !== "VICTORY");
  const CAT = { damage: "Out-damaged", element: "Element disadvantage", control: "Lost turns (Stun, Freeze, Sleep)", crit: "Their critical hits",
    healing: "Their healing", speed: "They were faster", stats: "Stat gaps", evasion: "Misses and dodges", "damage type": "Burn / skill / true damage",
    "self damage": "Your own self damage", weather: "Weather", length: "Long fights / round limit", talents: "Their busiest talents", counter: "A counter to your talents" };
  const lossReasons = count(lost.flatMap(i => i.reasons.filter(r => r.favors === "enemy").map(r => CAT[r.category] || r.category))).slice(0, 6);
  const lossTalents = count(lost.flatMap(i => [...new Set(i.enemyTalents)])).slice(0, 8);
  const top = (list, label) => list.length ? `<div><h3>${label}</h3>${list.map(([k, v]) => `<div class="hs-row"><span>${esc(k)}</span><span class="hs-bar"><i style="width:${100 * v / list[0][1]}%"></i></span><span class="muted small">${v}</span></div>`).join("")}</div>` : "";
  stats.innerHTML = `<div class="kv hs-kv"><div><span>Battles</span><b>${items.length}</b></div><div><span>Win rate</span><b>${pc(100 * wins / items.length)}</b></div><div><span>Wins / losses</span><b>${wins} / ${losses}</b></div><div><span>Draws</span><b>${draws}</b></div></div>
    <div class="grid2" style="margin-top:12px">${top(lossReasons, "What beat you most (losses)")}${top(lossTalents, "Enemy talents in your losses")}</div>`;
  box.innerHTML = `<table class="hist"><thead><tr><th>When</th><th>Result</th><th>Battle</th><th>Rounds</th><th></th></tr></thead><tbody>${items.map(i => `<tr>
    <td class="small">${new Date(i.at).toLocaleString()}</td><td><span class="badge small-badge ${esc(i.result)}">${esc(i.result)}</span></td>
    <td><b>${esc(i.you)}</b> vs <b>${esc(i.enemy)}</b><div class="small muted">${esc(i.headline || i.name)}${i.origin === "game" ? " · sent from the game" : ""}</div></td>
    <td>${i.rounds}</td><td class="hist-act"><button class="btn small-btn" data-open="${i.id}">Open</button> <button class="link-btn" data-del="${i.id}" aria-label="Delete">Delete</button></td></tr>`).join("")}</tbody></table>`;
}
document.addEventListener("click", async e => {
  const o = e.target.closest("[data-open]"), d = e.target.closest("[data-del]");
  if (o) { const item = (await History.list()).find(i => String(i.id) === o.dataset.open); if (item) analyze(new File([item.text], item.name || "battle.txt"), { history: false, origin: item.origin }); }
  if (d) { await History.remove(isNaN(+d.dataset.del) ? d.dataset.del : +d.dataset.del); renderHistory(); }
  if (e.target.closest("#historyClear") && confirmClear()) { await History.clear(); renderHistory(); }
});
function confirmClear() { const b = $("#historyClear"); if (b.dataset.armed) { delete b.dataset.armed; b.textContent = "Clear history"; return true; } b.dataset.armed = "1"; b.textContent = "Click again to clear"; setTimeout(() => { delete b.dataset.armed; b.textContent = "Clear history"; }, 3000); return false; }
document.addEventListener("keydown", e => {
  if (!replayState || !$("#replay") || ["INPUT", "SELECT", "TEXTAREA"].includes(document.activeElement?.tagName)) return;
  if (e.key === "ArrowRight") $("#replay [data-rp=next]")?.click();
  if (e.key === "ArrowLeft") $("#replay [data-rp=prev]")?.click();
});
