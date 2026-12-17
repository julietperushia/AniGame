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
}));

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

async function analyze(file) {
  $("#error").hidden = true; $("#busy").hidden = false; $("#report").hidden = true;
  try {
    const fd = new FormData(); fd.append("file", file);
    const r = await fetch("/api/analyze", { method: "POST", body: fd });
    if (r.status === 429) throw new Error("too many analyses in a minute, wait a moment and try again");
    const body = await r.json();
    if (!r.ok) throw new Error(body.detail || body.title || r.statusText);
    render(body, file.name);
    drop.classList.add("compact");
  } catch (err) {
    $("#error").textContent = "Couldn't analyze the file: " + err.message; $("#error").hidden = false;
  } finally { $("#busy").hidden = true; }
}

function render(a, fileName) {
  const out = $("#report");
  out.innerHTML = [
    verdictCard(a, fileName),
    reasonsCard(a),
    `<div class="grid2 row-cards">${sideCard(a.you, "you", a)}${sideCard(a.enemy, "enemy", a)}</div>`,
    timelineCard(a),
    `<div class="grid2 row-cards">${statsCard(a)}${damageCard(a)}</div>`,
    suggestionsCard(a),
    counterplayCard(a),
    changesCard(a.changes),
  ].join("");
  out.hidden = false;
  wireChart(a);
}

function verdictCard(a, fileName) {
  const chips = [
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
      ${s.description ? `<div class="desc">${esc(s.description)}</div>` : ""}</div>`).join("")}</div>`;
}

function counterplayCard(a) {
  if (!a.counterplay?.length) return "";
  const rows = a.counterplay.map(e => `<div class="cp"><div class="cp-t">${e.series ? `<span class="series">${esc(e.series)}</span> ` : ""}<b>${esc(e.talent)}</b>${e.triggers ? ` <span class="x">×${e.triggers}</span>` : ""}</div>
    <div class="cp-o">${e.options.map(o => `<span class="ctr ${o.youHave ? "have" : ""} ${esc(o.kind)}" data-tip="${esc(o.talent + " (" + o.kind + "): " + o.why + (o.youHave ? "\nYou already have it." : ""))}">${esc(o.talent)}${o.youHave ? " ✓" : ""}</span>`).join("")}</div></div>`).join("");
  return `<div class="card"><h2>How to counter the enemy's talents</h2><div class="small muted" style="margin-bottom:6px">Hover a counter to see why it works. Blue outline = active talent, dashed = an element, ✓ = your side already has it.</div>${rows}</div>`;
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
  const ctr = t => (counterTable[t.name] || []).map(o => `<span class="ctr ${esc(o.kind)}" data-tip="${esc(o.why)}">${esc(o.talent)}</span>`).join("");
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
