# AniGame

A single-player anime card battler made in Unity, set in a walkable pixel-art town. You create your own character,
then climb **the Spire**: 100 locations full of anime characters. You don't build a deck: you upgrade **one card**.
Fuse copies of your character to raise its rarity from Common to God, reroll its stats, element and talent, clone the
builds you like, and buy permanent buffs. Later your three best cards fight as a team in the Hidden Location and
against 20 bosses, and travellers in the endless world around the town offer free duels.

> Full design documentation lives in [`Docs/`](Docs/README.md). Start with the [Game Design Document](Docs/GDD.md).

## Battle Log Analyzer (online)

Lost a battle and don't know why? Save the log in game with **SAVE BATTLE LOG** on the battle result screen, then
upload it here to see the deciding factors, the HP race, counter suggestions, and which talents were nerfed or buffed
since that battle:

- **Open the analyzer:** https://anigame-battle-log-analyzer.onrender.com/ (no log yet? try one of the samples)
- **Swagger API:** https://anigame-battle-log-analyzer.onrender.com/swagger

It runs on a free server that sleeps when nobody uses it, so the first visit can take about a minute to load.
Details, the API list and how to run it yourself: [`Tools/BattleLogAnalyzer/README.md`](Tools/BattleLogAnalyzer/README.md).

## Requirements

| What | Version |
|---|---|
| Unity | **6000.2.15f1** (Unity 6.2) |
| Render pipeline | URP 17.2 (2D renderer) |
| UI | uGUI (`com.unity.ugui` 2.0) built from code by `UIFactory` |
| Input | Input System 1.16 (new Input System only) |
| Platform | Windows x64 |
| Installer (optional) | Inno Setup 6, to make `Setup.exe` with the Release Builder |

**Local package warning:** `Packages/manifest.json` references `com.antigravity.ide` at a local path
(`file:D:/exe/Antigravity-IDE-main/...`). On any other machine, remove that line or point it at your own copy, or Unity
will fail to resolve packages.

## Getting started

1. Open the project folder in Unity Hub with 6000.2.15f1.
2. Run **Tools › AniGame › Build Everything** (safe to run again): it repairs the talent assets, generates the campaign
   from `Assets/Data/campaign.csv`, builds `Resources/CardDatabase.asset`, generates the UI art and `UITheme.asset`,
   and builds the scenes and build settings. The Town and Tower scenes are built automatically when missing
   (**Tools › AniGame › Steps › Build Town Scenes**).
3. Open `Assets/Scenes/Town.unity` and press **Play**. On first launch the game asks for your character's name and
   picture.

## Folder map

| Path | Contents |
|---|---|
| `Assets/Scripts/Rules/` | Core balance numbers (`GameRules`, `Packs`, `Buffs`, `GameBalance`) |
| `Assets/Scripts/Battle/` | Pure C# battle engine (1v1 and 3v3), damage, elements, status effects, simulators |
| `Assets/Scripts/Card/` | Card asset, rarity / element enums, runtime fighter and team, talent base classes |
| `Assets/Scripts/Talents/` | 40 active and 34 passive talents (one ScriptableObject class each) |
| `Assets/Scripts/Data/` | Save data and `PlayerProfile` (economy and every mode), card database, configs, game session |
| `Assets/Scripts/Town/` | The pixel-art town, the open world (chunks, travellers), the Spire |
| `Assets/Scripts/UI/` | One screen script per scene, widgets, panels, tutorials, `Fx/`, `Minigames/` |
| `Assets/Scripts/Audio/` | Music player, sound bank, synthesised fallback effects |
| `Assets/Editor/` | Setup pipeline, generators, Release Builder, Talent Balancer, simulators, Dev Bridge |
| `Assets/Data/` | `campaign.csv`, `hidden_locations.csv` (and the legacy `cards.csv`) |
| `Assets/Campaign/` | Generated floor cards (`LOC n/Floor k.asset`) and downloaded portraits |
| `Assets/Resources/` | `CardDatabase`, `UITheme`, `GameBalance`, `SoundBank`, `Config/*.json` (bosses, minigames, farm, tutorials), `Pixel/` (town art) |
| `Assets/Art/` | `UserArt/` (drop-in replacement art), `Assests/` (third-party pixel-art packs, boss pictures), `SoundSFX/`, `Icon/` (game icon) |
| `Assets/Scenes/` | 16 game scenes (+ the unused `SampleScene`) |
| `Docs/` | Design and technical documentation |
| `Tools/BattleLogAnalyzer/` | Battle Log Analyzer web app (ASP.NET Core + Swagger; runs online on Render via `render.yaml` / `.dockerignore` at the root) |

## Everyday tasks

| Task | How |
|---|---|
| Change a balance number | `Assets/Scripts/Rules/` (or `GameBalance.asset`, or Test Mode for bosses / minigames / farm / tutorials). See [balance docs](Docs/design/) |
| Change a talent's numbers | Edit the talent asset in `Assets/Scriptable Objects/Talent/`; the description follows |
| Change the campaign | Edit `Assets/Data/campaign.csv`, then **Tools › AniGame › Campaign › Generate From Sheet** ([data pipeline](Docs/tech/data-pipeline.md)) |
| Check balance | **Simulate Balance**, the talent matrix / 3v3 / floor / boss simulators, the **Talent Balancer** ([editor tools](Docs/tech/editor-tools.md)) |
| Test in game | Button screen › **TEST MODE** (editor and development builds only) |
| Make a release | **Tools › AniGame › Release Builder** → `Builds/Windows/<version>` and `Releases/AniGame_Setup_<version>.exe` |
| Find / reset the save | **Tools › AniGame › Save Data › Show Save File / Delete Save** |

Saves are kept across game updates and campaign sheet changes (with a backup) ([save format](Docs/tech/save-format.md)).
Files for AI assistants (`CLAUDE.md`, `Claude outputs/`) stay local and are git-ignored.
