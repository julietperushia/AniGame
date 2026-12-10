# Technical architecture

**Source of truth:** `Assets/Scripts/**`, `Assets/Editor/**`

## Overview

- **Unity 6000.2.15f1**, URP 17.2 (2D renderer, Pixel Perfect Camera in town), uGUI, **new Input System only**
  (the legacy `Input.GetKey` throws: use `Keyboard.current` / `PromptKeys`).
- **No assembly definitions, no namespaces.** Game code compiles into `Assembly-CSharp`, editor tools into
  `Assembly-CSharp-Editor`.
- **Static services, no dependency injection.** `PlayerProfile` (a partial class over several files), `GameSession`,
  `GameRules`, `Packs`, `Buffs` and `ElementSystem` are static. `CardDatabase`, `UITheme`, `GameBalance` and
  `SoundBank` are ScriptableObjects loaded from `Resources/`. Boss, minigame, farm and tutorial settings are JSON
  configs (`Assets/Resources/Config/*.json`, `Data/JsonConfig.cs`).
- **Data first:** balance numbers live in `Scripts/Rules/`, `GameBalance.asset` and the JSON configs, never in UI code.

```mermaid
flowchart TB
    subgraph Editor["Editor tools (Assets/Editor)"]
        SETUP[AniGameSetup<br/>Build Everything]
        CG[CampaignGenerator]
        HG[HiddenLocationGenerator]
        TSB[TownSceneBuilder]
        REL[ReleaseBuilder]
        BR[AniGameDevBridge]
    end
    subgraph Data["Assets"]
        CSV[(campaign.csv,<br/>hidden_locations.csv)]
        DB[(Resources/CardDatabase)]
        CFG[(Resources/Config/*.json)]
        GB[(Resources/GameBalance)]
        TAL[Scriptable Objects/Talent/*]
        PIX[(Resources/Pixel)]
    end
    subgraph Runtime["Runtime (Assets/Scripts)"]
        RULES[Rules: GameRules, Packs, Buffs]
        PP[PlayerProfile<br/>save + economy + modes]
        ENG[BattleEngine<br/>1v1 + 3v3, pure C#]
        UI[UI: *Screen, UIFactory, Fx]
        TOWN[Town: TownScreen, WorldGen,<br/>WorldStreamer, NPCs]
    end
    CSV --> CG & HG --> DB
    TAL --> DB
    DB --> PP & ENG & UI
    CFG & GB --> PP & ENG
    RULES --> PP & ENG
    PIX --> TOWN
    PP --> UI & TOWN
    ENG -->|BattleEvents| UI
    PP <--> SAVE[(anigame_save.json)]
    REL --> EXE[Builds/Windows + Setup.exe]
```

## Folder responsibilities

| Folder | Responsibility |
|---|---|
| `Scripts/Rules/` | `GameRules` (every core number), `Packs`, `Buffs`, `GameBalance` (Inspector-tuned battle numbers), `GameSettings` (graphics) |
| `Scripts/Card/` | `Card` asset, `CardRarity` / `CardElement` enums, `CardRuntime` (a fighter, or a 3v3 team via `ForTeam`), `TeamMember`, `CardStats`, `Talent` base classes, `TalentCatalog` (categories) |
| `Scripts/Talents/` | 74 talent classes (`Active/`, `Passive/`) |
| `Scripts/Battle/` | `BattleEngine`, `DamageCalculator`, `ElementSystem`, `StatusEffects`, `BattleLog` / `BattleEvent` / `BattleRandom`; simulators: `TalentMatrix`, `TeamSimulator`, `HiddenSimulator`, `FloorSim`; legacy `BattleSystem` |
| `Scripts/Data/` | `PlayerProfile` (+ `.Hidden`, `.Boss`, `.Farm`, `.Minigames`, `.Tutorials`, `.World`, `.DevTests`), `SaveData` / `CardInstance` / `BuildData` / `BuildSlot`, `CardDatabase`, `GameSession`, configs (`BossConfig`, `MinigameConfig`, `FarmConfig`, `TutorialConfig`), `Prize`, `NpcInfo`, `TutorialContent`, `SaveTransfer`, `PictureStore`, `CharacterPortrait`, `GameInstance` (single-instance mutex) |
| `Scripts/Town/` | `TownScreen` (hub scene), `TownPlayer`, `TownGrid` (walk grid + A*), `WorldGen` (seeded chunks, landmarks), `WorldStreamer`, `WorldNpc`, `WorldAnimal`, `NpcDialog`, `TowerScreen` (the Spire), `PixelArt`, `TownSpriteAnim` |
| `Scripts/UI/` | One `*Screen` per scene, widgets (`CardView`, `CardTile`, `CurrencyBar`, `StatBar`, `BattlePauseMenu`…), `UIFactory`, `UITheme`, panels (Test Mode, editors, simulators), tutorials (`TutorialRunner`, `TutorialMenu`), `EscapeRouter`, `Fx/`, `Minigames/` |
| `Scripts/Audio/` | `MusicPlayer` (auto-created, cross-fades per scene), `SoundBank` (recorded clips), `SfxSynth` (bank first, synth fallback) |
| `Editor/` | Setup pipeline, generators (campaign, Hidden Location, UI art, sound bank, town scenes), importers, Release Builder, Talent Balancer, simulator windows, icon setup, Dev Bridge |

## Battle engine

From `Scripts/Battle/BattleEngine.cs`. Rules: [combat.md](../design/combat.md), [3v3](../design/hidden-location-and-boss.md).

- `BattleEngine` is a **pure C# class**: `Begin()` runs the battle-start talents, each `Step()` runs one card's turn
  and appends `BattleEvent`s, `RunToEnd()` finishes instantly (simulators, balancer, tests).
- Each `BattleEvent` stores a **snapshot of both sides' HP, shield and mana**. `BattleScreen` / `TeamBattleScreen`
  replay the events with animations, waiting with `PausableWait` (stops while a tour or the PAUSE menu is open).
- **3v3** uses the same engine: each side is a `CardRuntime` built by `ForTeam` with `members`; members act on their
  own SPD, bosses can act several times a round.
- `BattleLog` is attached while a step runs; talents call `BattleLog.Info/Status/Passive` and HP changes report
  themselves. Randomness goes through `BattleRandom`, seeded from the constructor, so simulations repeat.
- Talent hooks run inside `RunTalent` / `Guarded`, which catch exceptions and apply the stat rules (Purify,
  Gigantify, Chaotic, Blackhole, Doppelganger).
- `Begin(runPlayerStart, runEnemyStart)` supports relay battles; nothing uses it
  ([known issues](../project/roadmap.md#known-issues)).

## Cards: data and runtime

| Type | What | Lifetime |
|---|---|---|
| `Card` (ScriptableObject) | A campaign or Hidden Location character: name, art, sheet stats, talent(s), LOC / floor, anime, image URL | Asset |
| `CardInstance` + `BuildData` | An owned copy of your character: rarity, rolls, element, talents, own name / picture, God bonus, lock, `clone` | Save file |
| `BuildSlot` | Slot unlock state and card uid (`build` is re-linked to the card's build on load) | Save file |
| `TeamMember` | One card of a 3v3 team (from a slot, an enemy card or a boss gate) | One battle |
| `CardRuntime` | A fighter (or team) during one battle: current stats, mana, statuses, talent state | One battle |

- `CardRuntime(Card)` builds an enemy from sheet stats (×1.1 from LOC 80); `ForBuild(instance, build)` builds the
  player from `CardStats` / `GameRules`; `ForTeam` adds members up.
- The player's art and name come from `PlayerProfile.CharacterCard` (or the card's own picture via `PlayerProfile.Art`).

## Talents

- Talents are **ScriptableObjects shared by every card**. Never keep per-battle state in fields: use
  `CardRuntime.GetTalentState/SetTalentState`.
- Every number is a public field on the asset and goes through `Scaled()` (rarity scaling). `DefaultDescription`
  builds the text from those fields; with `autoDescription` the asset's text follows the numbers
  (**Tools › AniGame › Sync Talent Descriptions**, bridge `talentsync`).
- Hooks: `OnBattleStart`, `OnTurnStart`, `OnBeforeAttack`, `OnAfterAttack`, `OnTakeDamage`, `OnHitTaken`,
  `OnAnyAttack`, `OnEnemySkill`, `OnEvade`, `OnAttackMissed`, `OnLearnedInBattle`; actives: `Activate`, `CanActivate`.
- Cards store talents **by name**; `CardDatabase.FindTalent` matches display name, asset name or class name loosely.

## Player profile and saving

`PlayerProfile` holds the save (`SaveData`) and is the **only code that changes it**. Actions return `null` on success
or an error sentence for the UI, then call `Save()` (signs the file and raises `Changed`). `Validate()` repairs and
migrates on load (for example the one-time unique-cards migration). Format: [save-format.md](save-format.md).

## Town

- `TownScreen` builds the town from `Resources/Pixel/town_layout.json` and sprites in `Resources/Pixel` (32 px per
  unit, point filter, `PixelArt.Snap`, sort order by y), with a URP Pixel Perfect Camera (640 × 360 reference).
- `WorldStreamer` loads 16 × 16 chunks around the hero (Tilemap ground + sprites) from `WorldGen.Generate(seed, cx, cy)`;
  `TownGrid` keeps a walk grid per chunk and finds paths (A*, 8-way, string pulling).
- Buildings are *spots* with a door and an action; using one calls `GameSession.LoadScene` (and the tours use
  `TutorialRunner.WorldRect / WorldFocus` to frame buildings).

## UI

- Scenes are **built by code** (`AniGameSetup.BuildScenes` / `BuildScene`, `UIFactory`); rebuilding overwrites manual
  edits, so change the builder. Newer screens build their UI at runtime in `Start`.
- Scene changes go through `GameSession.LoadScene` (history for BACK, `ScreenFader`). Data between scenes (pending
  battle, NPC, boss gate, teleport target) lives in `GameSession`.
- `MusicPlayer`, `ScreenFader`, `EscapeRouter` create themselves via `[RuntimeInitializeOnLoadMethod]`.
- Text uses legacy `UnityEngine.UI.Text`, so icons must be sprites, not emoji.

## Rules the code must keep

| Rule | Why |
|---|---|
| Balance numbers live in `Scripts/Rules/`, `GameBalance.asset` or the JSON configs | One place to tune; the Library and tutorials read them live |
| Enums (`CardElement`, `CardRarity`, `OrbType`, `PrizeType`, `ItemKind`…) are append-only | Saved as integers |
| Buff ids are never renamed | Saved as strings |
| No per-battle state in talent fields | Talents are shared assets |
| Every HP change goes through `TakeDamage` / `TakeTrueDamage` / `Heal` | Battle log, shields, UI |
| Only `PlayerProfile` changes `SaveData`, then calls `Save()` | Integrity hash, UI refresh |
| Change the scene builder, not generated scenes | Rebuilds overwrite scenes |
| Never change `ReleaseBuilder.AppGuid` or the company name after a public release | Updates and save paths depend on them |

## Testing

There is **no automated test suite** (the Test Framework package is installed, no tests). Checks in use:

- Simulators: **Simulate Balance**, 1v1 talent matrix, 3v3 simulator, Hidden Location sim, floor sim, boss sim,
  Talent Balancer ([editor-tools.md](editor-tools.md)).
- Bridge `uniquetest`: 28 checks of the unique-cards save model, migration, Clone Orb and stat rolls on a fake save
  (`PlayerProfile.DevTests.cs`; `Save()` writes nothing during it).
- Bridge `talenttest:A|B|Rarity|n`: headless battles between talents, with the first battle's log.
- The engine is pure C# and seedable: the best place to start real tests ([roadmap](../project/roadmap.md)).
