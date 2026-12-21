// AniGame Battle Log Analyzer: Floor helper, Talent wiki, Ranking and 1v1 Matrix tabs (Dec 2026).
// Uses the helpers from app.js ($, esc, showTab, showTip, tip). Links: #floor/42/15, #wiki/Blaze, #ranking, #matrix/A/B.
(() => {
  const getJson = u => fetch(u).then(r => r.ok ? r.json() : Promise.reject(new Error(r.status === 404 ? "not found" : "HTTP " + r.status)));
  const enc = encodeURIComponent;
  const r1 = v => v == null ? "–" : (Math.round(v * 10) / 10).toString();
  const VERDICT = { "any-card": "Any card", "any-talent": "Any talent, strong stats", pick: "Pick a talent", none: "No talent clears it alone" };
  const store = {
    get(k) { try { return localStorage.getItem("bla." + k); } catch { return null; } },
    set(k, v) { try { localStorage.setItem("bla." + k, v); } catch { /* private mode */ } },
  };
  const setHash = h => { try { history.replaceState(null, "", h ? "#" + h : location.pathname + location.search); } catch { /* ignore */ } };
  const tlink = (name, extra = "") => `<a class="tlink" href="#wiki/${enc(name)}" data-wiki="${esc(name)}">${esc(name)}${extra}</a>`;
  const tierBadge = (t, big) => `<span class="tier t-${esc(t === "?" ? "Q" : t)}${big ? " big" : ""}" data-tip="${t === "?" ? "Not measured yet" : "Tier " + t + " (see the Ranking tab)"}">${esc(t)}</span>`;

  // ------------------------------------------------------------------ shared data (loaded once)
  let rankingP = null, talentsP = null, matrixP = null;
  const ranking = () => rankingP ??= getJson("/api/ranking").catch(() => ({ rows: [] }));
  const talents = () => talentsP ??= getJson("/api/talents").catch(() => []);
  const matrixTable = () => matrixP ??= getJson("/api/matrix/table").catch(() => ({ found: false }));
  async function tierOf() {
    const r = await ranking();
    return Object.fromEntries((r.rows || []).map(x => [x.talent, x]));
  }

  // ------------------------------------------------------------------ tabs + links
  const init = {
    floors: async () => { await ensureFloors(); if (!fh.want) { const saved = (store.get("floor") || "").split("/").map(Number); openFloor(saved[0] || 1, saved[1] || 1, true); } },
    talents: async () => { await ensureWiki(); if (!wiki.name && wiki.list.length) openWiki(store.get("wiki") || wiki.list[0].name, true); },
    ranking: initRanking, matrix: initMatrix,
  };
  const started = new Set();
  let routing = false;
  window.addEventListener("tabshown", e => {
    const t = e.detail;
    if (!started.has(t) && init[t]) { started.add(t); init[t](); }
    if (!routing) setHash(t === "ranking" ? "ranking" : t === "floors" && fh.loc ? `floor/${fh.loc}/${fh.floor}` : t === "talents" && wiki.name ? "wiki/" + enc(wiki.name) : t === "matrix" ? "matrix" : "");
  });
  document.addEventListener("click", e => {
    const w = e.target.closest("[data-wiki]");
    if (w) { e.preventDefault(); openWiki(w.dataset.wiki); return; }
    const f = e.target.closest("[data-floor]");
    if (f) { e.preventDefault(); const [l, n] = f.dataset.floor.split("/").map(Number); openFloor(l, n); }
  });
  function route() {
    const h = decodeURIComponent(location.hash.replace(/^#/, ""));
    if (!h || new URLSearchParams(location.search).has("log")) return;
    const [kind, a, b] = h.split("/");
    routing = true;
    if (kind === "floor" && a) openFloor(+a, +b || 1);
    else if (kind === "wiki" && a) openWiki(a);
    else if (kind === "ranking") showTab("ranking");
    else if (kind === "matrix") { showTab("matrix"); if (a) matrixPick(a, b || ""); }
    else if (init[kind]) showTab(kind);
    routing = false;
  }
  window.addEventListener("hashchange", route);
  setTimeout(route, 0);

  // ================================================================== FLOOR HELPER
  const fh = { overview: null, locs: new Map(), loc: 0, floor: 0, want: null };
  let fhInit = null;
  const ensureFloors = () => fhInit ??= initFloors();

  async function initFloors() {
    try { fh.overview = await getJson("/api/floors"); } catch { fh.overview = { found: false }; }
    if (!fh.overview.found) {
      $("#fhOut").innerHTML = `<div class="card muted">No floor test yet. Run the bridge command <code>floorsim:6|1-100</code> in Unity: it copies its result into <code>Tools/BattleLogAnalyzer/data</code>.</div>`;
      return;
    }
    $("#fhNote").textContent = fh.overview.note || "";
    const last = fh.overview.locs.at(-1);
    $("#fhLoc").max = last.loc;
    $("#fhLocs").innerHTML = fh.overview.locs.map(l => {
      const seg = (n, cls) => n ? `<i class="${cls}" style="flex:${n}"></i>` : "";
      return `<button class="fh-loc" data-floor="${l.loc}/1" data-tip="${esc(`LOC ${l.loc}: ${l.floors} floors\n${l.anyCard} any card · ${l.anyTalent} any talent (strong stats) · ${l.pick} pick a talent · ${l.none} no talent alone\nHardest: ${l.hardest} (${r1(l.minPass)}% of talents clear it)`)}">
        <b>${l.loc}</b><span class="fh-mini">${seg(l.anyCard, "v-any-card")}${seg(l.anyTalent, "v-any-talent")}${seg(l.pick, "v-pick")}${seg(l.none, "v-none")}</span></button>`;
    }).join("");
  }

  async function locFloors(loc) {
    if (!fh.locs.has(loc)) fh.locs.set(loc, await getJson(`/api/floors/${loc}`).catch(() => null));
    return fh.locs.get(loc);
  }

  async function renderStrip(loc, floor) {
    const list = await locFloors(loc);
    $("#fhFloor").max = list ? list.length : 1;
    $("#fhStrip").innerHTML = list ? list.map(f => `<button class="fh-cell v-${esc(f.verdict)}${f.floor === floor ? " on" : ""}" data-floor="${loc}/${f.floor}"
      data-tip="${esc(`LOC ${loc} F${f.floor}: ${f.enemy} (${f.element})${f.enemyTalents.length ? "\nTalents: " + f.enemyTalents.join(" + ") : ""}\n${r1(f.passPercent)}% of talents clear it: ${VERDICT[f.verdict]}`)}">${f.floor}</button>`).join("") : "";
  }

  async function openFloor(loc, floor, quiet) {
    fh.want = [loc, floor];
    if (!quiet) showTab("floors");
    await ensureFloors();
    if (!fh.overview?.found) return;
    fh.loc = loc; fh.floor = floor;
    $("#fhLoc").value = loc; $("#fhFloor").value = floor;
    $("#fhError").hidden = true;
    renderStrip(loc, floor);
    let a;
    try { a = await getJson(`/api/floors/${loc}/${floor}`); }
    catch {
      $("#fhError").textContent = `LOC ${loc} F${floor} isn't in the floor test.`; $("#fhError").hidden = false; $("#fhOut").innerHTML = ""; return;
    }
    store.set("floor", `${loc}/${floor}`);
    if ($("#tab-floors").classList.contains("on")) setHash(`floor/${loc}/${floor}`);
    $("#fhPrev").disabled = a.prevLoc == null; $("#fhNext").disabled = a.nextLoc == null;
    $("#fhPrev").dataset.to = a.prevLoc != null ? `${a.prevLoc}/${a.prevFloor}` : "";
    $("#fhNext").dataset.to = a.nextLoc != null ? `${a.nextLoc}/${a.nextFloor}` : "";
    $("#fhOut").innerHTML = floorAdvice(a);
  }

  function statBox(label, v, card) {
    const cls = card == null ? "" : v > card * 1.15 ? "hi" : v < card * 0.85 ? "lo" : "";
    return `<div class="${cls}" ${card != null ? `data-tip="Test card: ${card}"` : ""}><b>${v.toLocaleString("en-US")}</b><span>${label}</span></div>`;
  }

  function pickRow(p, showWin) {
    const counter = p.counter ? `<span class="tagc" data-tip="${esc(p.why || "")}">counter</span>` : "";
    return `<li>${tlink(p.talent)} <span class="muted small">${p.active ? "active" : "passive"}</span> ${counter}
      <span class="pr-n">${showWin ? `<b class="${p.win >= 34 ? "warnc" : "badc"}">${r1(p.win)}% here</b> · ` : ""}<span data-tip="Floors it clears in the whole campaign (floor test)">${r1(p.floorClear)}% floors</span> · <span data-tip="Average 1v1 win rate (talent matrix)">${r1(p.matrixWin)}% 1v1</span></span></li>`;
  }

  function floorAdvice(a) {
    const enemyTalents = a.enemyTalents.length ? a.enemyTalents.map(t => tlink(t)).join(" + ") : "<span class='muted'>no talent</span>";
    const el = a.elementTip;
    const picksTitle = a.verdict === "any-card" ? "Any talent works. Strongest in the campaign:" : a.verdict === "any-talent" ? "Any talent works; these are the strongest:" : a.verdict === "none" ? "Nothing clears it alone" : "Use one of these";
    const picks = a.picks.length ? `<ul class="picks">${a.picks.map(p => pickRow(p, false)).join("")}</ul>${a.morePicks ? `<div class="muted small">…and ${a.morePicks} more talents clear it.</div>` : ""}`
      : `<p class="muted">No talent won at least half of its battles here on the test card.</p>`;
    const closeTitle = a.verdict === "any-talent" ? "The only talents that struggle here" : a.verdict === "none" ? "Closest tries (win % here)" : "Talents that don't clear it (closest first)";
    const close = a.close.length ? `<div class="card"><h2>${closeTitle}</h2><ul class="picks">${a.close.map(p => pickRow(p, true)).join("")}</ul>${a.moreClose ? `<div class="muted small">…and ${a.moreClose} more.</div>` : ""}</div>` : "";
    const byAgainst = {};
    a.counters.forEach(c => (byAgainst[c.against] ??= []).push(c));
    const counters = Object.keys(byAgainst).length ? `<div class="card"><h2>Counters to its talents</h2><div class="small muted" style="margin-bottom:6px">From the counter table. ✓ = it cleared this floor in the floor test, ✗ = it didn't, no mark = not tested (or an element).</div>
      ${Object.entries(byAgainst).map(([t, list]) => `<div class="cp"><div class="cp-t"><b>${tlink(t)}</b></div><div class="cp-o">${list.map(c =>
        `<span class="ctr ${esc(c.kind)}${c.clears ? " have" : ""}" data-tip="${esc(c.talent + ": " + c.why)}">${c.kind === "element" ? esc(c.talent) : tlink(c.talent)}${c.clears === true ? " ✓" : c.clears === false ? ` <span class="badc">✗</span>` : ""}</span>`).join("")}</div></div>`).join("")}</div>` : "";
    return `<div class="card fh-advice v-${esc(a.verdict)}">
        <div class="fh-head"><div class="fh-badge v-${esc(a.verdict)}"><b>${r1(a.passPercent)}%</b><small>of talents<br>clear it</small></div>
        <div><div class="muted small">${esc(a.name)} · ${a.passing} of ${a.tested} talents</div><h2 class="fh-h">${esc(a.headline)}</h2><p class="fh-d">${esc(a.detail)}</p></div></div></div>
      <div class="grid2 row-cards">
        <div class="card"><h2>The enemy: ${esc(a.enemy)}</h2>
          <div class="muted small">${esc(a.element)} · talents: ${enemyTalents}</div>
          <div class="kv">${statBox("HP", a.hp, a.cardHp)}${statBox("ATK", a.atk, a.cardStat)}${statBox("DEF", a.def, a.cardStat)}${statBox("SPD", a.spd, a.cardStat)}</div>
          ${a.statTips.length ? `<ul class="tips">${a.statTips.map(t => `<li>${esc(t)}</li>`).join("")}</ul>` : ""}
          ${el ? `<p class="small"><b>Element:</b> ${esc(el.text)}</p>` : ""}
          <div class="muted small">Coloured stats are well above (red) or below (green) the test card's.</div></div>
        <div class="card"><h2>${esc(picksTitle)}</h2>${picks}</div>
      </div>${counters}${close}`;
  }

  $("#fhGo").addEventListener("click", () => openFloor(Math.max(1, +$("#fhLoc").value || 1), Math.max(1, +$("#fhFloor").value || 1)));
  [$("#fhLoc"), $("#fhFloor")].forEach(i => i.addEventListener("keydown", e => { if (e.key === "Enter") $("#fhGo").click(); }));
  $("#fhLoc").addEventListener("change", () => { const l = +$("#fhLoc").value; if (l > 0) renderStrip(l, l === fh.loc ? fh.floor : 0); });
  ["#fhPrev", "#fhNext"].forEach(id => $(id).addEventListener("click", () => { const to = $(id).dataset.to; if (to) { const [l, n] = to.split("/").map(Number); openFloor(l, n); } }));

  // ================================================================== TALENT WIKI
  const wiki = { name: "", list: [] };
  let wikiInit = null;
  const ensureWiki = () => wikiInit ??= initWiki();

  async function initWiki() {
    const [list, series] = await Promise.all([talents(), getJson("/api/series").catch(() => ({}))]);
    wiki.list = list;
    $("#seriesPick").innerHTML = `<option value="">All series</option>` + Object.keys(series).map(s => `<option>${esc(s)}</option>`).join("");
    renderWikiList();
  }

  async function renderWikiList() {
    const q = $("#search").value.trim().toLowerCase(), kind = $("#kind").value, series = $("#seriesPick").value;
    const tiers = await tierOf();
    const shown = wiki.list.filter(t => (!q || [t.name, t.className, t.series, t.group, t.description].some(x => (x || "").toLowerCase().includes(q)))
      && (!kind || String(t.active) === kind) && (!series || t.series === series));
    $("#talentList").innerHTML = shown.length ? shown.map(t => `<button class="wl-item${t.name === wiki.name ? " on" : ""}" data-wiki="${esc(t.name)}">
        ${tierBadge(tiers[t.name]?.tier || "?")}<span class="wl-n"><b>${esc(t.name)}</b><span class="muted small">${t.active ? "active" : "passive"}${t.series ? " · " + esc(t.series) : ""}</span></span></button>`).join("")
      : `<div class="muted small" style="padding:8px">No talents found.</div>`;
  }
  let wikiTimer = null;
  $("#search").addEventListener("input", () => { clearTimeout(wikiTimer); wikiTimer = setTimeout(renderWikiList, 150); });
  $("#kind").addEventListener("change", renderWikiList);
  $("#seriesPick").addEventListener("change", renderWikiList);

  async function openWiki(name, quiet) {
    wiki.name = name;
    if (!quiet) showTab("talents");
    ensureWiki();
    document.querySelectorAll(".wl-item").forEach(b => b.classList.toggle("on", b.dataset.wiki === name));
    const box = $("#wikiPage");
    box.innerHTML = `<p class="muted">Loading ${esc(name)}…</p>`;
    let p;
    try { p = await getJson(`/api/wiki/${enc(name)}`); }
    catch { box.innerHTML = `<p class="error">No talent called “${esc(name)}”.</p>`; return; }
    wiki.name = p.talent.name;
    store.set("wiki", p.talent.name);
    if ($("#tab-talents").classList.contains("on")) setHash("wiki/" + enc(p.talent.name));
    document.querySelectorAll(".wl-item").forEach(b => b.classList.toggle("on", b.dataset.wiki === p.talent.name));
    box.innerHTML = wikiPage(p);
    if (window.innerWidth < 820 && !quiet) box.scrollIntoView({ behavior: "smooth", block: "start" });
  }

  function wikiPage(p) {
    const t = p.talent;
    const facts = [];
    if (p.overallRank) facts.push(`<span class="chip" data-tip="${esc("Overall place: the 1v1 matrix and the floor test together")}">#${p.overallRank} of ${p.rankedTalents} overall</span>`);
    if (p.matrix) facts.push(`<span class="chip">1v1: ${r1(p.matrix.average)}% average (#${p.matrix.rank} of ${p.matrix.of})</span>`);
    if (p.floors) facts.push(`<span class="chip">Campaign: ${r1(p.floors.percent)}% of floors (#${p.floors.rank} of ${p.floors.of})</span>`);
    const better = t.better || {};
    const numbers = Object.entries(t.fields || {}).map(([k, v]) => {
      const dir = better[k] === "lower" ? "lower is better" : better[k] === "tradeoff" ? "trade-off" : /^-?[\d.]+$/.test(v) ? "higher is better" : "";
      return `<tr><td>${esc(k)}</td><td>${esc(v)}</td><td class="muted small">${dir}</td></tr>`;
    }).join("");
    const wr = (list, cls) => list.map(x => `<span class="ctr">${tlink(x.talent)} <span class="pct ${cls}">${r1(x.winRate)}%</span></span>`).join("");
    const matrix = p.matrix ? `<h3>1v1 matrix</h3><p>Wins <b>${r1(p.matrix.average)}%</b> of its battles on average against every other talent (both alone on equal cards): #${p.matrix.rank} of ${p.matrix.of}.
        <a href="#matrix/${enc(t.name)}" data-mx="${esc(t.name)}">See every matchup</a></p>
        <div class="cp-o"><span class="small muted">Beats:</span> ${wr(p.matrix.best, "hi")}</div>
        <div class="cp-o" style="margin-top:6px"><span class="small muted">Loses to:</span> ${wr(p.matrix.worst, "lo")}</div>`
      : `<h3>1v1 matrix</h3><p class="muted">Not in the talent matrix yet.</p>`;
    const floors = p.floors ? `<h3>Campaign floor test</h3><p>Clears <b>${p.floors.cleared.toLocaleString("en-US")}</b> of ${p.floors.total.toLocaleString("en-US")} floors (${r1(p.floors.percent)}%) alone on the test card: #${p.floors.rank} of ${p.floors.of}.
        ${p.floors.firstLost ? `It clears every floor in a row until <a href="#" data-floor="${p.floors.firstLost.replace(/LOC (\d+) F(\d+)/, "$1/$2")}">${esc(p.floors.firstLost)}</a>.` : "It clears every floor."}</p>
        ${p.floors.struggleLocs.length ? `<div class="cp-o"><span class="small muted">Where it starts to struggle:</span> ${p.floors.struggleLocs.map(l => `<a class="ctr" href="#" data-floor="${l.loc}/1">LOC ${l.loc} <span class="pct lo">${r1(l.percent)}%</span></a>`).join("")}</div>` : ""}`
      : `<h3>Campaign floor test</h3><p class="muted">Not in the floor test yet (it was added after the last test).</p>`;
    const countered = p.counteredBy.length ? p.counteredBy.map(o => `<span class="ctr ${esc(o.kind)} ${o.fromMatrix ? "matrix" : ""}" data-tip="${esc(o.talent + ": " + o.why)}">${o.kind === "element" ? esc(o.talent) : tlink(o.talent)}${o.matrixWinRate != null ? ` <span class="pct ${o.matrixWinRate >= 60 ? "hi" : o.matrixWinRate < 45 ? "lo" : ""}">${Math.round(o.matrixWinRate)}%</span>` : ""}</span>`).join("") : `<span class="muted small">Nothing in the counter table.</span>`;
    const good = p.goodAgainst.length ? p.goodAgainst.map(g => `<span class="ctr ${g.situation ? "situation" : ""}" data-tip="${esc(g.why)}">${g.situation ? esc(g.target) : tlink(g.target)}${g.matrixWinRate != null ? ` <span class="pct ${g.matrixWinRate >= 60 ? "hi" : g.matrixWinRate < 45 ? "lo" : ""}">${Math.round(g.matrixWinRate)}%</span>` : ""}</span>`).join("") : `<span class="muted small">Nothing in the counter table.</span>`;
    return `<div class="wk-head">${tierBadge(p.tier, true)}<div><h2>${esc(t.name)}</h2>
        <div class="muted small">${t.active ? "Active" : "Passive"}${t.group ? " · " + esc(t.group) : ""} · class ${esc(t.className)}${t.series ? ` · <span class="series">${esc(t.series)}</span>` : ""}</div></div></div>
      ${t.description ? `<p class="wk-desc">${esc(t.description)}</p>` : ""}
      <div class="meta">${facts.join("")}</div>
      ${numbers ? `<h3>Numbers now</h3><table class="wk-num"><tbody>${numbers}</tbody></table>` : ""}
      ${matrix}${floors}
      <h3>Countered by</h3><div class="cp-o">${countered}</div>
      <h3>Good against</h3><div class="cp-o">${good}</div>
      ${p.seriesTalents.length ? `<h3>${esc(t.series)} series</h3><div class="cp-o">${p.seriesTalents.map(s => `<span class="ctr">${tlink(s)}</span>`).join("")}</div>` : ""}
      <p class="muted small" style="margin-top:14px">${[p.matrixNote, p.floorNote].filter(Boolean).map(esc).join("<br>")}</p>`;
  }

  // ================================================================== RANKING
  let rk = { rows: [], sort: "score" };
  async function initRanking() {
    const r = await ranking();
    rk.rows = r.rows || [];
    $("#rkRule").textContent = r.tierRule || "";
    $("#rkNotes").innerHTML = ["* = measured in only one of the two tests so far.", r.matrixNote, r.floorNote].filter(Boolean).map(esc).join("<br>");
    renderRanking();
  }
  function renderRanking() {
    const q = $("#rkSearch").value.trim().toLowerCase(), kind = $("#rkKind").value, sort = $("#rkSort").value;
    let rows = rk.rows.filter(r => (!q || r.talent.toLowerCase().includes(q) || (r.series || "").toLowerCase().includes(q)) && (!kind || (kind === "A") === r.active));
    const by = { score: r => -r.score, matrix: r => -(r.matrixWin ?? -1), floor: r => -(r.floorClear ?? -1), name: r => r.talent.toLowerCase() };
    rows = [...rows].sort((a, b) => { const x = by[sort](a), y = by[sort](b); return x < y ? -1 : x > y ? 1 : a.rank - b.rank; });
    const fl = rk.rows.map(r => r.floorClear).filter(v => v != null), fMin = Math.min(...fl), fMax = Math.max(...fl);
    const bar = (v, lo, hi) => v == null ? `<span class="muted">–</span>` : `<span class="rk-bar"><i style="width:${Math.max(4, Math.round(100 * (v - lo) / Math.max(0.1, hi - lo)))}%"></i></span><span class="rk-v">${r1(v)}%</span>`;
    $("#rkBody").innerHTML = rows.map(r => `<tr>
      <td>${r.rank}</td><td>${tierBadge(r.tier)}</td>
      <td>${tlink(r.talent)} <span class="muted small">${r.active ? "A" : "P"}</span></td>
      <td class="hide-sm muted small">${esc(r.series || "")}</td>
      <td data-tip="${r.matrixRank ? `#${r.matrixRank} in the 1v1 matrix` : "Not in the matrix"}">${bar(r.matrixWin, 0, 100)}</td>
      <td data-tip="${r.floorRank ? `#${r.floorRank} in the floor test` : "Not in the floor test"}">${bar(r.floorClear, fMin - 1, fMax)}</td>
      <td class="hide-sm small">${r.clearedInARow != null ? `${r.clearedInARow.toLocaleString("en-US")} floors${r.firstLost ? ` <a href="#" data-floor="${r.firstLost.replace(/LOC (\d+) F(\d+)/, "$1/$2")}" class="muted">(stops at ${esc(r.firstLost)})</a>` : ""}` : "–"}</td>
      <td class="hide-sm" ${r.score >= 0 && (r.matrixRank == null || r.floorRank == null) ? `data-tip="${r.floorRank == null ? "From the 1v1 matrix only: not in the floor test yet" : "From the floor test only: not in the matrix yet"}"` : ""}>${r.score >= 0 ? r1(r.score) + (r.matrixRank == null || r.floorRank == null ? "*" : "") : "–"}</td></tr>`).join("") || `<tr><td colspan="8" class="muted">No talents.</td></tr>`;
  }
  $("#rkSearch").addEventListener("input", renderRanking);
  $("#rkKind").addEventListener("change", renderRanking);
  $("#rkSort").addEventListener("change", renderRanking);

  // ================================================================== 1v1 MATRIX
  const mx = { data: null, idx: new Map(), cell: 6, hover: null };
  async function initMatrix() {
    mx.data = await matrixTable();
    if (!mx.data.found) { $("#mxNote").textContent = "No 1v1 talent matrix yet. Run the bridge command talentmatrix:40 in Unity."; return; }
    $("#mxNote").textContent = mx.data.note || "";
    mx.data.talents.forEach((t, i) => mx.idx.set(t.toLowerCase(), i));
    $("#mxTalents").innerHTML = mx.data.talents.map(t => `<option value="${esc(t)}">`).join("");
    drawMatrix();
    if (!$("#mxA").value) matrixPick(mx.data.talents[0], "");
    else renderPair();
  }
  function cssColor(name) {
    const v = getComputedStyle(document.documentElement).getPropertyValue(name).trim();
    const m = v.match(/^#([0-9a-f]{6})$/i);
    return m ? [parseInt(m[1].slice(0, 2), 16), parseInt(m[1].slice(2, 4), 16), parseInt(m[1].slice(4), 16)] : [128, 128, 128];
  }
  function heat(v, c) {
    if (v == null) return `rgb(${c.line.join(",")})`;
    const t = Math.max(0, Math.min(1, v / 100));
    const [a, b, k] = t < 0.5 ? [c.bad, c.mid, t / 0.5] : [c.mid, c.good, (t - 0.5) / 0.5];
    return `rgb(${a.map((x, i) => Math.round(x + (b[i] - x) * k)).join(",")})`;
  }
  function drawMatrix() {
    const d = mx.data, n = d.talents.length, canvas = $("#mxCanvas");
    const wrap = canvas.parentElement.clientWidth || 700;
    mx.cell = Math.max(3, Math.min(9, Math.floor(wrap / n)));
    const size = mx.cell * n, dpr = window.devicePixelRatio || 1;
    canvas.width = size * dpr; canvas.height = size * dpr;
    canvas.style.width = size + "px"; canvas.style.height = size + "px";
    const g = canvas.getContext("2d");
    g.setTransform(dpr, 0, 0, dpr, 0, 0);
    const c = { bad: cssColor("--bad"), good: cssColor("--good"), mid: cssColor("--soft"), line: cssColor("--line"), ink: cssColor("--ink") };
    for (let r = 0; r < n; r++) for (let k = 0; k < n; k++) { g.fillStyle = heat(d.cells[r][k], c); g.fillRect(k * mx.cell, r * mx.cell, mx.cell, mx.cell); }
    const a = mx.idx.get(($("#mxA").value || "").toLowerCase()), b = mx.idx.get(($("#mxB").value || "").toLowerCase());
    g.strokeStyle = `rgb(${c.ink.join(",")})`; g.lineWidth = 1;
    if (a != null) g.strokeRect(0.5, a * mx.cell + 0.5, size - 1, mx.cell - 1);
    if (b != null) g.strokeRect(b * mx.cell + 0.5, 0.5, mx.cell - 1, size - 1);
  }
  function cellAt(e) {
    const rect = $("#mxCanvas").getBoundingClientRect();
    const k = Math.floor((e.clientX - rect.left) / mx.cell), r = Math.floor((e.clientY - rect.top) / mx.cell), n = mx.data?.talents.length || 0;
    return r >= 0 && k >= 0 && r < n && k < n ? [r, k] : null;
  }
  $("#mxCanvas").addEventListener("mousemove", e => {
    const at = mx.data && cellAt(e);
    if (!at) { tip.hidden = true; return; }
    const [r, k] = at, d = mx.data, v = d.cells[r][k], back = d.cells[k][r];
    showTip(e, r === k ? d.talents[r] : `${d.talents[r]} vs ${d.talents[k]}\n${d.talents[r]} wins ${r1(v)}%` + (back != null ? `\n${d.talents[k]} wins ${r1(back)}% the other way round` : ""));
  });
  $("#mxCanvas").addEventListener("mouseleave", () => { tip.hidden = true; });
  $("#mxCanvas").addEventListener("click", e => { const at = cellAt(e); if (at) { matrixPick(mx.data.talents[at[0]], at[0] === at[1] ? "" : mx.data.talents[at[1]]); $("#mxPair").scrollIntoView({ behavior: "smooth", block: "nearest" }); } });
  document.addEventListener("click", e => { const m = e.target.closest("[data-mx]"); if (m) { e.preventDefault(); showTab("matrix"); matrixPick(m.dataset.mx, ""); } });
  ["#mxA", "#mxB"].forEach(id => $(id).addEventListener("change", () => renderPair()));
  let pairKey = "";
  window.addEventListener("resize", () => { if (mx.data?.found && $("#tab-matrix").classList.contains("on")) drawMatrix(); });

  async function matrixPick(a, b) {
    $("#mxA").value = a; $("#mxB").value = b;
    if (!mx.data) { if (!started.has("matrix")) { started.add("matrix"); await initMatrix(); } return; }
    renderPair();
  }
  function renderPair() {
    const d = mx.data;
    if (!d?.found) return;
    const ai = mx.idx.get($("#mxA").value.trim().toLowerCase()), bi = mx.idx.get($("#mxB").value.trim().toLowerCase());
    const key = `${ai}|${bi}|${$("#mxA").value}`;
    if (key === pairKey && $("#mxPair").innerHTML) return; // unchanged (a "change" also fires when the box loses focus)
    pairKey = key;
    drawMatrix();
    if (ai == null) { $("#mxPair").innerHTML = $("#mxA").value ? `<div class="card muted">“${esc($("#mxA").value)}” isn't in the matrix.</div>` : ""; return; }
    const A = d.talents[ai];
    if ($("#tab-matrix").classList.contains("on")) setHash(`matrix/${enc(A)}${bi != null ? "/" + enc(d.talents[bi]) : ""}`);
    if (bi != null && bi !== ai) {
      const B = d.talents[bi], v = d.cells[ai][bi], w = d.cells[bi][ai];
      $("#mxPair").innerHTML = `<div class="card"><h2>${tlink(A)} vs ${tlink(B)}</h2>
        <div class="mx-duel"><div><b class="${v >= 50 ? "goodc" : "badc"}">${r1(v)}%</b><span>${esc(A)} wins</span></div><div><b class="${w >= 50 ? "goodc" : "badc"}">${r1(w)}%</b><span>${esc(B)} wins (the other way round)</span></div></div>
        <div class="muted small">Each alone on equal cards, ${d.battlesPerPair ?? "a few"} battles per pair. Averages: ${esc(A)} ${r1(d.averages[ai])}% (#${ai + 1}), ${esc(B)} ${r1(d.averages[bi])}% (#${bi + 1}).
        <a href="#" data-mx="${esc(A)}">All of ${esc(A)}'s matchups</a></div></div>`;
      return;
    }
    const row = d.talents.map((t, k) => ({ t, v: d.cells[ai][k] })).filter(x => x.t !== A && x.v != null).sort((x, y) => y.v - x.v);
    const line = x => `<li>${tlink(x.t)}<span class="rk-bar"><i style="width:${Math.round(x.v)}%"></i></span><b class="${x.v >= 50 ? "goodc" : "badc"}">${r1(x.v)}%</b></li>`;
    $("#mxPair").innerHTML = `<div class="card"><h2>${tlink(A)}: ${r1(d.averages[ai])}% average, #${ai + 1} of ${d.talents.length}</h2>
      <div class="grid2 mx-lists"><div><h3>Beats (${row.filter(x => x.v >= 50).length})</h3><ul class="mx-row">${row.filter(x => x.v >= 50).map(line).join("") || "<li class='muted'>No one</li>"}</ul></div>
      <div><h3>Loses to (${row.filter(x => x.v < 50).length})</h3><ul class="mx-row">${row.filter(x => x.v < 50).reverse().map(line).join("") || "<li class='muted'>No one</li>"}</ul></div></div>
      <div class="muted small">Pick a second talent above (or click a square) to see one pair. <a href="#wiki/${enc(A)}" data-wiki="${esc(A)}">${esc(A)}'s wiki page</a></div></div>`;
  }
})();
