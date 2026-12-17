# AniGame Battle Log Analyzer

A small web app that reads a battle log saved by AniGame and explains **why you won or lost**. It also shows
**what changed in the game data since that battle**, such as talents that were nerfed, buffed or renamed.

## Online (for everyone)

- **Web page:** https://anigame-battle-log-analyzer.onrender.com/ (drop a log on the page, or try a sample)
- **Swagger:** https://anigame-battle-log-analyzer.onrender.com/swagger (every endpoint, with "Try it out")

It runs on Render's free plan, so it **sleeps after 15 minutes without visitors**: the first visit after that shows a
loading page for about a minute. The online copy uses the talent numbers from the last push to `main` on GitHub.
Each visitor can run 30 analyses a minute. Logs are analyzed in memory and never stored.

## On your PC

- **UI:** http://localhost:5080/
- **Swagger:** http://localhost:5080/swagger

On your PC it reads the AniGame Unity project directly (talent assets, `GameBalance.asset`, the game version), so
the comparison is always against the numbers in the project right now, unsaved-to-GitHub edits included.

## Run it

1. Install the **.NET 8 SDK** (or newer) from https://dotnet.microsoft.com/download.
2. Double-click **`run.bat`**, or open a terminal here and run `dotnet run`.
   The first start downloads the Swagger package from NuGet.
3. Open http://localhost:5080/ (`run.bat` opens it for you).

The tool lives in `AniGame/Tools/BattleLogAnalyzer`, outside `Assets`, so Unity ignores it. It finds the project at
`../..`. If you move it, set `AniGame:ProjectPath` in `appsettings.json` to the AniGame folder.

## Getting a battle log

On the battle result screen, press **SAVE BATTLE LOG**:

- 1v1: campaign and traveller battles.
- 3v3: hidden locations, boss gates and traveller battles.

The game saves a `.txt` file in the folder you pick, or by default in its `persistentDataPath/BattleLogs` folder.

Each file has two parts:

1. The **readable log**: a header with both sides, then every line of the battle.
2. A **DATA block** in JSON, between `=== ANIGAME BATTLE DATA v1 ... ===` and `=== END OF BATTLE DATA ===`. It holds:
   - the rules;
   - both sides' cards and their start and end stats;
   - every talent with its series, group, power, description and **every number on its asset at the time of the battle**;
   - every event, with HP, shield, mana, moon, Balance and Notes snapshots.

Logs saved before 17 Dec 2026 have no DATA block. They still work, read from the text only, but talent numbers can't
be compared and some figures are estimates.

Dev bridge: `battlelog:A,B|C,D[|Rarity[|seed[|name]]]` (1v1) or `battlelog:3v3|act/pas x6[|seed[|name]]` writes
a log to `Logs/AniGameBridge/BattleLogs/` without playing.

`wwwroot/samples/` has four made-up logs, also linked on the page ("No log yet? Try a sample"):

- a 1v1 defeat;
- the same log without its DATA block;
- a 1v1 victory;
- a 3v3 boss fight.

Their talent numbers were edited on purpose (Pawn `damageCut` 0.5, Blaze `burnPercent` 0.06, the old name "Thief"),
so the "Changed since this battle" part has something to show.

## Put it online (Render, free): step by step

The repo already has everything Render needs: `render.yaml` and `.dockerignore` at the repo root, and this folder's
`Dockerfile`. The Docker image holds only this tool and the talent data it reads, nothing else from the game.

1. **Push to GitHub.** Commit and push to `main` of `julietperushia/AniGame`: this folder (`Tools/BattleLogAnalyzer/`),
   `render.yaml`, `.dockerignore`, and the game changes that write the logs. For example:
   `git add Tools/BattleLogAnalyzer render.yaml .dockerignore Assets Docs` then `git commit -m "Battle Log Analyzer online"`
   then `git push`. Open Unity once before committing, so it creates `Assets/Scripts/Battle/BattleLogFile.cs.meta`.
   (The online build doesn't compile the game, so this only matters for the Unity project itself.)
2. **Sign in to Render.** Open https://dashboard.render.com and sign up or sign in with **GitHub**.
3. **New Blueprint.** Click **New** (top right), then **Blueprint**.
4. **Connect the repo.** If Render asks, connect GitHub and allow it to see the **AniGame** repository (for a private
   repo choose "Only select repositories" and pick AniGame). Then click **Connect** next to `julietperushia/AniGame`.
5. **Fill in the form.** Blueprint name: anything, for example `AniGame analyzer`. Branch: `main`. Leave
   **Blueprint Path** empty (`render.yaml` is at the root).
6. **Deploy.** Render lists one web service, `anigame-battle-log-analyzer` (Docker, Free, Singapore). Click
   **Deploy Blueprint**. The first build takes about 5 to 10 minutes; the log ends with the service being live.
7. **Check the address.** Open the service: its address is at the top of the page. If it isn't
   `https://anigame-battle-log-analyzer.onrender.com` (another account already had that name), replace the links in
   this README and in the repo's main `README.md` with the address Render gave you.

After that, every push that changes the analyzer or the talent data (`Assets/Scriptable Objects/Talent`,
`Assets/Scripts/Talents`, `TalentCatalog.cs`, `GameBalance.asset`, `ProjectSettings.asset`) redeploys it by itself.
Other Unity commits don't (build filter in `render.yaml`).

**Free plan limits (Render's docs, Dec 2026):** the service sleeps after 15 idle minutes and takes about a minute to
wake; 750 free hours a month per workspace, which covers one service all month; the filesystem is wiped on every restart
(this tool stores nothing, so that is fine).

**Try the container on your PC (optional, needs Docker Desktop):** from the AniGame repo root run
`docker build -f Tools/BattleLogAnalyzer/Dockerfile -t battle-log-analyzer .` then
`docker run -p 10000:10000 battle-log-analyzer`, and open http://localhost:10000/.

## What the analysis shows

| Part | How it's worked out |
|---|---|
| **Verdict** | Result, rounds, the top two factors that helped the winner, and the HP left. |
| **Why you won / lost** | Weighted factors, each marked as helping you or the enemy: the damage race, element advantage, ATK / DEF / HP / SPD gaps, crits, dodges and misses, healing, turns lost to Stun / Freeze / Sleep, damage types (Burn, skill, true...) and the talents behind them, self damage, weather, enrage and the round limit, and the busiest talents. |
| **Sides** | Each card or team with its stats, members and talents (series, how often each worked, and a CHANGED / RENAMED / REMOVED flag). |
| **HP race** | HP % of both sides at the end of every round, with the turning point (when the winner took the lead for good) and the biggest swing. |
| **Battle numbers** | Damage dealt and taken, damage per round, healing, self damage, attacks, crits, dodges, turns lost, average element, biggest hit, skills cast. |
| **Damage sources** | Damage by kind for both sides. Burn, Poison, Bleed and Reflect count for the side that caused them; weather counts as field damage. |
| **Suggestions** | A better element from the element chart, counter talents (only talents that still exist, with their current description) and stat gaps. |
| **Changed since this battle** | Every talent number in the log compared with the asset now, matched by class so renamed talents are found too. Rules are compared with `GameBalance.asset`. |

Buff or nerf is a **guess from the number's name**. A higher number is a buff, except names with cost, penalty,
self damage, cooldown, delay, "after turns", regen cut or damage cut, where higher is a nerf. Names with miss,
threshold, max, min or scale are marked "?".

## API (also in Swagger)

| Method | Path | What it does |
|---|---|---|
| POST | `/api/analyze` | Upload a log file (multipart, field `file`) and get the analysis. |
| POST | `/api/analyze/text` | `{ "text": "<whole log>" }`, the same analysis from pasted text. |
| POST | `/api/compare` | Two logs (`older`, `newer`): which talent numbers and rules changed between them. |
| GET | `/api/status` | Is the project found, game version, talent count. |
| GET | `/api/talents?search=&series=&active=` | Every talent now, with all its numbers. |
| GET | `/api/talents/{name}` | One talent by name or class. Old names work too (Thief, Sleep, Dexterity Drive, Soul Link). |
| GET | `/api/series` | Each series and its talents. |
| GET | `/api/rules` | `GameBalance.asset` now. |
| GET | `/api/elements?attacker=` | The element chart (multipliers). |
| GET | `/healthz` | "ok" (Render's health check; not in Swagger). |

## Code

- `Services/LogParser.cs` reads the DATA block, or the text lines in older logs.
- `Services/BattleAnalyzer.cs` holds the analysis, reasons, suggestions, data changes and comparison.
- `Services/GameDataService.cs` reads the Unity project (talent assets, script GUIDs, series, groups, GameBalance) and re-reads it when files change.
- `Services/ElementChart.cs` is the game's element chart.
- `wwwroot/` is the UI (plain HTML, CSS and JS; no internet needed) and the sample logs.
- `Dockerfile` (build from the repo root), `../../render.yaml` and `../../.dockerignore` put it online. `Program.cs`
  reads the `PORT` the host gives, trusts the host's proxy headers, allows any origin (CORS) and rate-limits analyses.
- The game side is `Assets/Scripts/Battle/BattleLogFile.cs`, which writes the file.
