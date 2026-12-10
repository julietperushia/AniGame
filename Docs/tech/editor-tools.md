# Editor tools

**Source of truth:** `Assets/Editor/AniGameSetup.cs`, `Assets/Editor/CampaignGenerator.cs`,
`Assets/Editor/CardImporter.cs`, `Assets/Editor/AnimeArtGenerator*.cs`, `Assets/Editor/AniGameDevBridge.cs`,
`Assets/Editor/DebugTalents.cs`

## Tools › AniGame menu

| Menu item | What it does |
|---|---|
| **Build Everything** | Runs steps 1–5 below plus project settings. Safe to run again. Report goes to `Logs/AniGame_Report.txt` |
| Steps › 1. Repair Talent Assets | Creates a talent asset for every non-abstract `Talent` class that is missing one, and fills empty names and descriptions |
| Steps › 2. Update Cards From Legacy CSV | Legacy: `Assets/Data/cards.csv` → `Assets/Cards/` |
| Steps › 3. Build Card Database | Rebuilds `Assets/Resources/CardDatabase.asset` |
| Steps › 4. Generate UI Art | Fills `UITheme.asset` from `Assets/Art/UserArt/`, generating placeholders for anything missing |
| Steps › 5. Build Scenes | Builds all 9 scenes with `UIFactory` and writes the build settings. **Overwrites manual scene edits** |
| Campaign › Generate From Sheet | `campaign.csv` → floor cards, portraits and database ([data-pipeline.md](data-pipeline.md#generating)) |
| Campaign › Generate Without Downloading Images | Same, but doesn't download images |
| Campaign › Validate Sheet Only | Reports errors and warnings without changing anything |
| **Simulate Balance** | Seeded balance report ([below](#simulate-balance)) |
| Open Main Menu Scene | Opens `Assets/Scenes/MainMenu.unity` |
| Save Data › Delete Save | Deletes `anigame_save.json` (asks first) |
| Save Data › Refill Stamina + 10,000 Gold (cheat) | For testing |
| Save Data › Show Save File | Shows the save in Explorer |
| Save Data › Export / Import Save File… | `.anisave` transfer ([save-format.md](save-format.md#export-and-import-anisave)) |

Build Everything also enables **Run In Background** (so auto-battles keep running when the window loses focus)
and sets the product name to `AniGame` if it is still the default.

Other menus: **Tools › Card Importer** (the legacy CSV importer window) and **Tools › Debug Talents** (prints
every talent asset's name and its normalised name to the Console).

## Release Builder (Setup.exe updates)

**Tools › AniGame › Release Builder** (`Assets/Editor/ReleaseBuilder.cs`; bridge `release[:patch|minor|major|same][|nosetup]`,
`makesetup[:version]`).

- **BUILD PATCH / MINOR / MAJOR / REBUILD** raise the version (Player Settings › Version, `1.0.0` -> `1.0.1` / `1.1.0`
  / `2.0.0`), build the Windows x64 game into `Builds/Windows/<version>/` (scenes from the build settings, Force
  Single Instance on), and write `Releases/installer/AniGame_<version>.iss`. With **Inno Setup 6** installed (free,
  jrsoftware.org) it compiles `Releases/AniGame_Setup_<version>.exe`; otherwise press **MAKE SETUP** after installing it.
- **How players update:** they run the newest Setup.exe. The fixed `AppId` (`ReleaseBuilder.AppGuid`, **never change
  it**) makes it find the installed game and install over it in the same folder (`%LOCALAPPDATA%\Programs\AniGame`,
  no admin rights). If the game is running (it holds the mutex `GameInstance.MutexName`) the setup asks to close it.
  The old `AniGame_Data` folder is removed first, so deleted content doesn't linger. Installing an older version over
  a newer one shows a warning. Start menu entry, optional desktop icon, uninstaller.
- **Saves survive updates:** they live in `%USERPROFILE%\AppData\LocalLow\<company>\AniGame`, outside the game folder,
  and a save from an older version or campaign sheet is now kept and updated (with a backup) instead of being
  replaced by a new game ([save-format.md](save-format.md#versioning-and-resets)). **Don't change the Company Name
  after the first release**: it is part of the save path.
- `Builds/` and `Releases/` are git-ignored. A build takes ~2 min and ~340 MB (1.0.0).

## Talent Balancer

**Tools › AniGame › Talent Balancer** (`Assets/Editor/TalentBalancer.cs`, window `TalentBalancerWindow.cs`; bridge
`balance`). Brings every talent toward a 50% win rate in **1v1 and 3v3** by changing the talent's own numbers.

- **Measuring.** 1v1: every talent against every other, both cards the same rarity (Common ... God, one battle per
  rarity per pass, sides swapped), Roll 0, Neutral. 3v3: the talent on the first card of a team (random rarity; a
  God card gets a random partner talent), the other 5 cards random, against a random team, sides swapped. Battles
  have **fixed seeds** (common random numbers), so a change is measured on exactly the same battles.
- **Tuning.** A talent outside the band (default 45-55% in both modes) is probed: each of its non-zero int / float
  fields (not the mana cost: above 100 a 1v1 card can never cast) is moved +30% and both win rates re-measured.
  The number whose straight-line model can bring both modes closest to the band is searched step by step (the
  model is re-fitted after every real measurement); the best real point is kept. A talent left at a limit, stuck,
  or with 1v1 and 3v3 pulling apart gets **another of its numbers** in the next pass.
- **Limits.** x0.4 to x2.5 of the original value; whole numbers stay >= 1; chances stay within 0-100% (fractions
  of chances, reductions, thresholds within 0-1). Locked talents are measured but never changed.
- **Safety.** While it runs, the changed numbers live in memory only; STOP, a recompile or entering Play mode puts
  every number back (what was found is kept as an unfinished result). The assets change only with **APPLY TICKED**
  (descriptions follow, Undo works); **REVERT** puts the old numbers back if they weren't edited since.
- **Output.** `Logs/TalentBalancer/balance_result.csv` (talent, changes, numbers tried, 1v1 / 3v3 before and after,
  status, sensitivities) and `last_result.json` (read by the window and by APPLY).
- Presets: QUICK (9 per opponent, 150 3v3, 2 passes, ~8 min), NORMAL (18 / 240 / 3 passes, ~15-25 min),
  THOROUGH (27 / 400 / 4 passes). About 1,400 battles a second.
- Statuses: `ok` (already in the band), `balanced`, `improved` (closer, still outside), `limit` (a number reached
  its limit), `opposite` (1v1 and 3v3 need opposite changes), `stuck` (no tried value was better), `no knob` (no
  number moves it), `locked`.

## Simulate Balance

`AniGameSetup.SimulateBalance` (`AniGameSetup.cs:481`) uses fixed seed 42, so its results are repeatable. It
reports:

1. Player card power by rarity: worst roll, roll 0, best roll, and talent bonus.
2. Simulated battles between player builds and campaign cards (see the method for the full list of scenarios).

Use it after any change to `GameRules`, talents, elements or the damage formula. There are no automated tests,
so this is the main regression check ([architecture.md](architecture.md#testing)).

## Dev Bridge

`Assets/Editor/AniGameDevBridge.cs` is an editor-only helper. It is safe to delete and is never included in a
build. It lets an **outside tool or AI assistant** drive the open editor through files:

- It writes compile results and editor errors to `Logs/AniGameBridge/bridge_log.txt` (status in
  `compile_status.txt`).
- Every 2 seconds it checks `Logs/AniGameBridge/command.txt` and runs **one** command from a fixed list.

| Command | Effect |
|---|---|
| `refresh` | Asset refresh / recompile |
| `build` | Build Everything |
| `campaign` / `campaign:nodownload` | Generate the campaign (with or without image downloads) |
| `validate` | Validate the sheet |
| `scenes`, `settings`, `database` | Run the matching setup step |
| `simulate` | Simulate Balance |
| `release[:patch\|minor\|major\|same][\|nosetup]` / `makesetup[:version]` | Build the Windows game (+ Setup.exe) / compile the Setup.exe of a build |
| `configreload` | Re-read the config JSONs (bosses, minigames, farm) after editing them by hand |
| `balance[:quick\|thorough][\|rounds=N][\|pair=N][\|team=N][\|tol=0.05][\|lock=A,B]` | Start the Talent Balancer in the background |
| `balancestatus` / `balancestop` | Progress (or the last result's summary) / stop and restore every number |
| `balanceapply` / `balancerevert` | Write the last result's ticked changes into the talent assets / put the old numbers back |
| `status` | Write status to the log |
| `tick:on` / `tick:off` | Keep Play mode advancing frames while Unity is in the background |
| `open:SceneName` | Open a scene |
| `play` / `stop` | Enter or leave Play mode |
| `shot:name`, `render:name` | Save a Game view screenshot / render the UI canvas to `Logs/AniGameBridge/<name>.png` |
| `ui:Type.Method[:arg]` | Call a UI method (testing) |
| `cheat`, `newgame` | Give resources / start a new save |
| `buff:all`, `buff:none`, `buff:<id>` | Set owned buffs |
| `character:Name`, `character:gallery:KEY` | Set the player's character |
| `talentmatrix[:battles][\|Rarity]` | 1v1 talent matrix, CSVs in `Logs/AniGameBridge/TalentMatrix` |
| `matrixtry:Talent.field=value;...` | The matrix with talent numbers changed in memory only |
| `floorcheck[:Talents]` | Your slot cards vs every campaign floor (casts, stuck turns) |
| `floorsim[:battles][\|from-to][\|max]` | Every talent alone vs every campaign floor of a LOC range (default 6 battles, LOC 60-100, the 1v1 matrix card; `max` = max God card). Runs in the background; CSVs in `Logs/AniGameBridge/FloorSim` |
| `bosssim[:battles]` | Every boss gate vs your build slots and vs max God teams |

To use it: open the project in Unity, write a command into `Logs/AniGameBridge/command.txt`, then read
`bridge_log.txt`. `Logs/` is ignored by git.
