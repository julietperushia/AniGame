# Editor tools

**Source of truth:** `Assets/Editor/*.cs` (`AniGameSetup`, `CampaignGenerator`, `HiddenLocationGenerator`,
`TownSceneBuilder`, `PixelArtImporter`, `SoundBankBuilder`, `AnimeArtGenerator*`, `ReleaseBuilder`, `GameIconSetup`,
`TalentBalancer*`, `TalentMatrixWindow`, `TeamSimulatorWindow`, `FloorCheck`, `TalentEditor`, `CardImporter`,
`DebugTalents`, `AniGameDevBridge`), `Assets/Scripts/UI/TestModePanel.cs`

## Tools › AniGame menu

| Menu item | What it does |
|---|---|
| **Build Everything** | Steps 1–5 below plus project settings (Run In Background, product name). Safe to run again. Report: `Logs/AniGame_Report.txt` |
| Steps › 1. Repair Talent Assets | Creates an asset for every `Talent` class that has none, fills empty names and descriptions |
| Steps › 2. Update Cards From Legacy CSV | Legacy: `Assets/Data/cards.csv` → `Assets/Cards/` |
| Steps › 3. Build Card Database | Rebuilds `Assets/Resources/CardDatabase.asset` |
| Steps › 4. Generate UI Art | Fills `UITheme.asset` from `Assets/Art/UserArt/`, generating placeholders for anything missing |
| Steps › 5. Build Scenes | Builds the generated scenes with `UIFactory` and writes the build settings. **Overwrites manual scene edits** |
| Steps › Build Town Scenes | Builds the Town and Tower scenes (also done automatically when they are missing) and keeps Town first in the build |
| Steps › Build Sound Bank | `Assets/Art/SoundSFX` → `Resources/SoundBank.asset` (music and SFX by file-name rules) |
| Campaign › Generate From Sheet / Without Downloading Images / Validate Sheet Only | `campaign.csv` → floor cards, portraits, database ([data-pipeline.md](data-pipeline.md#campaign-sheet)) |
| Hidden Location › Generate / Fetch characters again (AniList) | Builds the 20 × 3 Hidden Location from `hidden_locations.csv` (fetches from AniList the first time) |
| Reimport Pixel Art | Import settings for `Resources/Pixel` (32 PPU, point filter, pivots) |
| Sync Talent Descriptions | Regenerates every auto description from the talent numbers |
| **1v1 Talent Matrix** | Every talent against every other on identical cards (ranking, matchups) |
| **3v3 Simulator** | Headless 3v3 battles with chosen or random cards |
| **Talent Balancer** | Brings talents toward 50% in 1v1 and 3v3 by changing their numbers ([below](#talent-balancer)) |
| **Release Builder** | Builds the Windows game and its Setup.exe ([below](#release-builder-setupexe-updates)) |
| Apply Game Icon | Sets the Spire icon (`Assets/Art/Icon`) as Default Icon and every Windows size |
| **Simulate Balance** | Seeded balance report ([below](#simulators)) |
| Open Main Menu Scene | Opens `Assets/Scenes/MainMenu.unity` |
| Save Data › Delete Save / Show Save File / Export / Import… / Refill Stamina + 10,000 Gold (cheat) | Save tools ([save-format.md](save-format.md)) |

Other menus: **Tools › Card Importer** (legacy CSV importer) and **Tools › Debug Talents** (prints every talent
asset's names). Talent assets have a custom Inspector (`TalentEditor`: description status, sync).

## Test Mode (in game)

The button screen's **TEST MODE** button exists only in the editor and development builds
([screens](../ux/screens-and-flow.md#test-mode)): open every LOC, resources, a God card, all buffs, HP multiplier
override, 3v3 test switch, simulators, and the editors for bosses, minigame prizes, tutorial rewards and the farm.

## Release Builder (Setup.exe updates)

**Tools › AniGame › Release Builder** (`Editor/ReleaseBuilder.cs`; bridge `release[:patch|minor|major|same][|nosetup]`,
`makesetup[:version]`).

- **BUILD PATCH / MINOR / MAJOR / REBUILD** raise the version (Player Settings › Version, `1.0.0` → `1.0.1` / `1.1.0`
  / `2.0.0`), build the Windows x64 game into `Builds/Windows/<version>/` (normal, non-development build: no Test
  Mode; Force Single Instance on) and write `Releases/installer/AniGame_<version>.iss`. With **Inno Setup 6**
  installed (free, jrsoftware.org) it compiles `Releases/AniGame_Setup_<version>.exe`; otherwise press **MAKE SETUP**
  after installing it.
- **Finding Inno Setup** (`ReleaseBuilder.FindIscc`, bridge `findiscc`): the ISCC.exe field (a file or its folder),
  the Program Files folders, Inno Setup's install location in the Windows registry (any drive or folder), PATH, and
  `X:\Inno Setup 6`, `X:\App\…`, `X:\Apps\…`, `X:\Programs\…`, `X:\Tools\…` on every fixed drive. A path found
  automatically is remembered in the field (this PC: `D:\App\Inno Setup 6\ISCC.exe`).
- **How players update:** they run the newest Setup.exe. The fixed `AppId` (`ReleaseBuilder.AppGuid`, **never change
  it**) finds the installed game and installs over it (`%LOCALAPPDATA%\Programs\AniGame`, no admin rights). A running
  game (mutex `GameInstance.MutexName`) is asked to close; the old `AniGame_Data` folder is removed first; installing
  an older version over a newer one warns. Start menu entry, optional desktop icon, uninstaller. The installer uses
  `Assets/Art/Icon/AniGame.ico`.
- **Saves survive updates**: they live in `%USERPROFILE%\AppData\LocalLow\<company>\AniGame` and old saves are kept
  and updated ([save-format.md](save-format.md#versioning-and-resets)). **Set the Company Name before the first public
  release and never change it after**: it is part of the save path (it is still `DefaultCompany`).
- `Builds/` and `Releases/` are git-ignored. A build takes ~2 min and ~340 MB (1.0.0).

## Talent Balancer

**Tools › AniGame › Talent Balancer** (`Editor/TalentBalancer.cs`, window `TalentBalancerWindow.cs`; bridge `balance`).

- **Measuring.** 1v1: every talent against every other, both cards the same rarity (Common … God, one battle per
  rarity per pass, sides swapped), Roll 0, Neutral. 3v3: the talent on the first card of a team (random rarity; a God
  card gets a random partner talent), 5 random other cards, sides swapped. **Fixed seeds** (common random numbers).
- **Tuning.** A talent outside the band (default 45–55% in both modes) has each non-zero int / float field (not the
  mana cost) probed +30%; the number whose straight-line model brings both modes closest to the band is searched step
  by step; the best real point is kept. Talents left at a limit, stuck, or pulled apart get another number next pass.
- **Limits.** x0.4 to x2.5 of the original; whole numbers ≥ 1; chances within 0–100%. Locked talents only measured.
- **Safety.** Changes live in memory while it runs; STOP, a recompile or Play mode restores everything. Assets change
  only with **APPLY TICKED** (Undo, descriptions follow); **REVERT** restores numbers not edited since.
- **Output.** `Logs/TalentBalancer/balance_result.csv`, `last_result.json`. Presets QUICK (~8 min), NORMAL
  (~15–25 min), THOROUGH. About 1,400 battles a second.
- The last NORMAL run (9 Dec) was **not applied**, and the stat rolls changed since (10 Dec): run it again before
  applying anything.

## Simulators

| Tool | Where | What |
|---|---|---|
| Simulate Balance | Tools menu, bridge `simulate` | Seed 42: card power by rarity, player builds vs campaign cards |
| 1v1 talent matrix | Tools window, Test Mode, bridge `talentmatrix[:battles][\|Rarity]` | Every talent vs every talent; CSVs in `Logs/AniGameBridge/TalentMatrix`. The bridge also copies `talent_matrix.csv` (+ a meta JSON) into `Tools/BattleLogAnalyzer/data` for the online analyzer: commit it |
| 3v3 simulator | Tools window, Test Mode, bridge `teamsim` | Headless 3v3 batches |
| Hidden Location sim | Test Mode, bridge `hiddensim[:battlesPerFloor]` | Every Hidden floor vs teams of 3 max-stat God cards |
| Floor sim | bridge `floorsim[:battles][\|from-to][\|max][\|best]` | Every talent alone vs every campaign floor of a LOC range; `max` = a max-roll God card with every God Orb, `best` = on each floor the card takes the element that counters that enemy best (`FloorSim.BestElement`). Summary lists each talent's climb (every floor ≥ 50%) and climb with retries (until a floor never won); CSVs in `Logs/AniGameBridge/FloorSim` (each run overwrites them: copy a run you want to keep). A run from LOC 1 is also copied to `Tools/BattleLogAnalyzer/data/floor_sim_*` for the analyzer's floor helper, wiki and ranking: commit it (refresh with `floorsim:6\|1-100`) |
| Floor check | bridge `floorcheck[:Talents]` | Your slot cards vs every campaign floor (casts, stuck turns) |
| Boss sim | bridge `bosssim[:battles]` | Every boss gate vs your build slots and vs max God teams |

There are no automated tests: these are the regression checks ([architecture.md](architecture.md#testing)).

## Battle Log Analyzer

`Tools/BattleLogAnalyzer` (outside `Assets`, so Unity ignores it) is a small ASP.NET Core 8 web app: double-click
`run.bat` (needs the .NET 8 SDK or newer), then open http://localhost:5080/ (UI) or http://localhost:5080/swagger (API).
Upload a log saved with SAVE BATTLE LOG (1v1 and 3v3 result screens) to see why the battle was won or lost, and
which talent numbers / rules changed since (it reads the talent assets, script GUIDs, series, `TalentCatalog` and
`GameBalance.asset` of this project live). Its endpoints are listed on its Swagger page (`/swagger`).
Its counter suggestions come from `Services/CounterBook.cs`: when a talent's effect changes, update its lines there
(`/api/status` lists any counter name that is no longer a talent).

Since 17 Dec 2026 (log format v2) every battle event records the talent that made it (`BattleEvent.source`, set in
`BattleEngine.Guarded`; Burn / Poison / Bleed / Regeneration ticks remember the talent that applied them through
`CardRuntime.*Source` and `BattleLog.From`; weather hits, Burst Barrier's blast, Shatter Shield's heal and Hypnotize's
self-hit are tagged the same way), and every talent lists its `[LowerIsBetter]` / `[TradeOff]` fields, so the
analyzer shows exact damage / healing per talent and tells buffs from nerfs. None of this shows in the game. The result
screens' **ANALYZE IN BROWSER** button (`UI/BattleAnalyzerLink.cs`) posts the log to the analyzer's `/api/inbox` (kept 1
hour in memory) and opens the browser on it; if the analyzer can't be reached it saves the file instead. Checks:
`Tools/BattleLogAnalyzer.Tests` (run by GitHub Actions; Render deploys only when they pass).

Tabs (21 Dec 2026): Analyze, Compare, History, **Floor helper** (`/api/floors/{loc}/{floor}`: every talent clears the
floor = any card; 80%+ = any talent, strong stats; otherwise the talents that clear it, counters first), **Talent wiki**
(`/api/wiki/{talent}`), **Ranking** (`/api/ranking`: 1v1 and 3v3 tier lists by win chance, S 80%+ / A 60-80% / B 40-60% /
C 20-40% / D under 20%; 1v1 from the talent matrix, 3v3 from the Talent Balancer) and **1v1 Matrix** (`/api/matrix/table`,
a grid of every talent against every talent) and **Simulator** (25 Dec 2026, `/api/simulate`: re-runs a saved battle many
times with the game's own battle engine, built from `Assets/Scripts` by `Tools/BattleSim`; today's numbers, the log's
numbers or both; log format v3 saves the start talents, buffs and boss actions it needs). Data: `Tools/BattleLogAnalyzer/data`, refreshed by the bridge
`talentmatrix` / `floorsim` (from LOC 1), the 1v1 Talent Matrix window's export and a finished Talent Balancer run. The same server is the login broker for the game's CLOUD SAVE (`/auth`, Google / Discord; setup
in [save-format.md](save-format.md#cloud-save)).

**Online:** https://anigame-battle-log-analyzer.onrender.com/ (Swagger: `/swagger`), Render's free plan, deployed
from `render.yaml` + `.dockerignore` at the repo root and `Tools/BattleLogAnalyzer/Dockerfile`. The image holds only the
tool and the talent data (`Assets/Scriptable Objects/Talent`, `Assets/Scripts/Talents`, `TalentCatalog.cs`,
`GameBalance.asset`, `ProjectSettings.asset`) plus the battle code the simulator compiles (`Tools/BattleSim`,
`Assets/Scripts/Card`, `Battle`, `Rules`, `Data/CardDatabase.cs`, `Data/CardInstance.cs`); a push to `main` that changes
any of them redeploys it.

## Dev Bridge

`Assets/Editor/AniGameDevBridge.cs` is an editor-only helper (never in a build). It lets an outside tool or AI
assistant drive the open editor through files:

- It writes compile results and editor errors to `Logs/AniGameBridge/bridge_log.txt` (status in `compile_status.txt`).
- Every 2 seconds it reads `Logs/AniGameBridge/command.txt` and runs its lines (`wait:seconds` pauses; a recompile or
  entering Play drops the rest of the queue). Unity processes commands in edit mode or when focused.

| Command | Effect |
|---|---|
| `refresh`, `status` | Asset refresh / recompile; editor status (scene, play mode, focus) |
| `build`, `scenes`, `settings`, `database`, `art` | Build Everything / one setup step |
| `buildscene:Name` | Rebuild one generated scene (`<Name>Screen.BuildLayout`) |
| `campaign[:nodownload]`, `validate` | Generate / validate the campaign |
| `hiddengen[:refetch]`, `hiddentest[:on\|off]` | Build the Hidden Location / the 3v3 test switch |
| `simulate`, `talentmatrix`, `matrixtry:Talent.field=value;...`, `teamsim`, `hiddensim`, `floorsim`, `floorcheck`, `bosssim` | Simulators (above); `matrixtry` changes talent numbers in memory only |
| `talenttest:A,B\|C\|Rarity\|n` | n headless battles between talent sets, with the first battle's log |
| `battlelog:A,B\|C,D[\|Rarity[\|seed[\|name]]]`, `battlelog:3v3\|act/pas,…×6[\|seed[\|name]]` | One headless battle saved as a full battle log (with the DATA block) in `Logs/AniGameBridge/BattleLogs/<name>.txt`, for the Battle Log Analyzer |
| `balance…`, `balancestatus`, `balancestop`, `balanceapply`, `balancerevert` | Talent Balancer |
| `talentsync`, `talentdesc[:Name]` | Sync / print talent descriptions (`talentsync` also saves unsaved Inspector edits, and reports a talent series whose `[SeriesShared]` numbers disagree) |
| `release…`, `makesetup[:version]`, `findiscc`, `seticon`, `articon` | Release build / Setup.exe / where Inno Setup was found / apply the game icon / regenerate the Clone Orb icon |
| `configreload`, `configsave[:reset]` | Re-read the JSON configs after editing them by hand / write them (or the defaults) |
| `terms`, `termsreset` | Open TERMS & INFO (play mode) / make this PC agree to the Terms again |
| `talenticons` | Generates icons only for talents that have none (new talents); other art untouched |
| `skillscale[:x]` | Simulator override of `GameBalance.teamSkillScale` (empty = the asset's value); not saved |
| `legacyscope[:on\|off]` | Simulator switch: the 3v3 talent scope from before 13 Dec 2026 (every talent team-wide), to compare (`CardRuntime.LegacyScope`); not saved |
| `endlesstest[:battles]` | The first endless Boss gates and Hidden floors, and how random max God teams do against them |
| `campaigntalents[:apply]` | Re-assigns the talents of campaign LOC 41–100 from the full pool so every talent appears (LOC 1–40 untouched; LOC Talent Randomizer results are kept); without `apply` only reports |
| `loctalents:FROM-TO[\|seed=N][\|apply][\|reset][\|noall]` | LOC Talent Randomizer: random talents for the campaign enemies of LOC FROM to TO (both included) from every enemy talent; `reset` = back to the by-name talents; `noall` = don't force every talent in; preview unless `apply`. Saved in `Assets/Data/loc_talent_overrides.json`. Window: *Tools > AniGame > LOC Talent Randomizer* |
| `uniquetest`, `savetest` | Unique cards + clones + rolls checks on a fake save / export-import round trip |
| `open:Scene`, `play`, `stop`, `tick:on\|off` | Scenes and Play mode (`tick` keeps frames advancing in the background) |
| `shot:name`, `render:name[@WxH]`, `worldshot:name` | Screenshot (works unfocused) / render the UI canvases / camera + canvases → `Logs/AniGameBridge/<name>.png` |
| `ui:Type.Method[:arg]`, `click:Button`, `rect:Name`, `menu:Path`, `quality[:i]` | UI testing helpers |
| `townwarp:x,y`, `npctalk` | Play mode: reload the town at a tile / open the nearest traveller's dialog |
| `testbattle:A\|B`, `statuspreview[:off]` | Play: fight the next floor with given talents / show a test card with many statuses |
| `seriespreview[:name]` | Edit mode: draws two battle cards with the Solar System orbit badge and the Four Symbols / Attacking Shield chips in a preview scene → `Logs/AniGameBridge/<name>.png` (the open scene and the save aren't touched) |
| `fxpreview[:a\|b\|c[\|time]]` | Edit mode: draws battle cards with the on-card buff / debuff effects at a given time (pages a, b; c = worst cases: everything at once, dead card, sideways Attacking Shield) → `Logs/AniGameBridge/fx_<page>.png`, and lists the effects shown per card |
| `rerollpreview` | Edit mode: the Collection's reroll window for a God card (Venus + Overload ATK) with the TALENT REROLL dropdown → `Logs/AniGameBridge/reroll_preview.png`; the options are listed in the log (nothing saved) |
| `traypreview[:1v1\|3v3]` | Edit mode: the battle layout with Alchemy's pouch and Poker Hand's cards (sample contents and banners) next to the cards and mock HUD boxes → `Logs/AniGameBridge/tray_<mode>.png` |
| `selftest[:quick]` | Edit mode: the release self-test (data, descriptions, every talent's battles checked turn by turn, on-card effects, defense mode, save text). Headless, nothing saved → `Logs/AniGameBridge/selftest.txt`. Also Tools › AniGame › Run Self-Test |
| `cheat`, `newgame`, `buff:all\|none\|id`, `character:Name\|gallery:KEY` | Change the real save (testing) |

Commands that open the Battle scene, open packs or start minigames change the **real save**. `Logs/` is ignored by git.
