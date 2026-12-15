# Roadmap and status

Status as of **2026-12-10** (working tree). Update this file when a feature changes state.

## Feature status

| Area | Feature | Status | Notes |
|---|---|---|---|
| Core | Character creation and editing (+ own name / picture per card) | ✅ Done | |
| Core | 1v1 battle engine + animated playback | ✅ Done | Seedable; x1 / x1.5; PAUSE with log, RETRY, EXIT |
| Core | 120 talents, 9 elements, status effects | ✅ Done | Descriptions generated from the numbers |
| Core | Campaign: 100 LOCs, 2,358 floors, the Spire | ✅ Done | LOC 80+ enemies +10% |
| Upgrades | Fusion, auto merge, card materials / exchange | ✅ Done | |
| Upgrades | Rerolls with preview, KEEP; one card = one build | ✅ Done | Dec 2026 |
| Upgrades | Clone Orb (frozen copies, sell for half) | ✅ Done | Dec 2026; old extra slots became free clones |
| Upgrades | God Orb, dismantling, locking, 3 build slots | ✅ Done | Only the active slot fights in 1v1 |
| Economy | Gacha (6 packs), orb shop (4 orbs), 27 buffs, stamina | ✅ Done | |
| Town | Pixel-art town, every module a building, button screen | ✅ Done | Third-party packs (credits needed) |
| World | Endless seeded world, travellers (1v1 / 3v3), Old Mine, Hidden Portal | ✅ Done | |
| End game | Hidden Location 3v3 (20 × 3) | ✅ Done | LOC 17–20 near walls even for max teams |
| End game | 20 boss gates | ✅ Done | Difficulty spikes from talents ([open questions](#open-design-questions)) |
| Side modes | Farm, 6 minigames (random draw), 16 tutorials | ✅ Done | |
| Meta | In-game Library (live rules), Test Mode (editor / dev builds only) | ✅ Done | |
| Meta | Signed saves, backups, `.anisave` export / import, saves kept across updates | ✅ Done | |
| Tools | Simulators, Talent Balancer, Dev Bridge | ✅ Done | Balancer result not applied |
| Audio | 5 music tracks, recorded + synthesised SFX | ✅ Done | Prompt.fm credit required |
| Art | Game icon (pixel-art Spire) | ✅ Done | Dec 2026 |
| Art | UI art, frames, card art | 🟡 Mixed | Procedural placeholders unless `Assets/Art/UserArt` has a file |
| Release | Release Builder, Setup.exe updates | 🟡 Ready | 1.0.0 built; Inno Setup found (`D:\App\Inno Setup 6`), no Setup.exe made yet; company name still `DefaultCompany` |
| Quality | Automated tests | 🔴 Missing | Test Framework installed, no tests (bridge `uniquetest` is a start) |

## Suggested next steps

In priority order. Suggestions, not commitments.

1. **Before the first public release:** set Player Settings › Company Name (part of the save path, can't change after),
   make a new build and the first `Setup.exe` (Inno Setup is installed), and settle the content / IP questions
   ([GDD §11](../GDD.md#11-content-and-ip-notes)).
2. **Re-balance after the December stat rolls:** rerun the Talent Balancer (the 9 Dec result predates the new rolls),
   the floor sim for LOC 60–100 and the boss sim; smooth the boss ladder.
3. **Edit-mode tests** for `GameRules`, `ElementSystem`, `DamageCalculator`, seeded `BattleEngine` fights and the save
   migrations (start from `PlayerProfile.DevTests.cs`).
4. **Decide on relay battles** for the 1v1 campaign: wire the 3 slots into `BattleScreen`, or remove the comment.
5. **Balance-table generator**: a menu item that writes the tables in `Docs/design/` from code so they can't go stale.
6. **Cleanup** ([below](#cleanup)).

## Known issues

| # | Issue | Where | Severity |
|---|---|---|---|
| 1 | The battle screen's header says team cards fight as a relay, but only the active slot fights in 1v1 | `UI/BattleScreen.cs:10` | Low (misleading comment, or a missing feature) |
| 2 | `Packages/manifest.json` needs a local package at `D:/exe/Antigravity-IDE-main/...` | `Packages/manifest.json` | Medium: the project won't open cleanly on another machine |
| 3 | `SampleScene` is still in the build settings but nothing uses it | `ProjectSettings/EditorBuildSettings.asset` | Low |
| 4 | ~~Only 37 of the 74 talents appear on campaign enemies~~ Done 11 Dec: talents come from a name hash over the pool; LOC 41–100 have all 88 | `Editor/CampaignGenerator.cs` | Done |
| 5 | The save integrity key is a constant in source: it only deters casual editing | `Data/PlayerProfile.cs` | Low for single-player |
| 6 | Company name is still `DefaultCompany` (part of the save path) | Player Settings | High before a public release |
| 7 | The Visual Scripting package logs "couldn't find visual scripting package" errors on domain reload | Package | Noise only |
| 8 | Collection: a God card's talent box is small for long descriptions (Mimic) | `UI/CollectionScreen.cs` | Low |
| 9 | Some roulette prize labels ("200 Gold", "500 Gold") don't match their prizes (card packs) | `Config/minigames.json` | Low (config) |

Fixed since the 24 Nov docs: campaign sheet edits no longer reset saves; talent texts show "base (Max God)" values
and card views show the card's own numbers.

## Open design questions

| Question | Context |
|---|---|
| Audience, platforms, monetisation? | GDD §9–10 are TBD |
| Is the late campaign winnable as intended? | A perfect God card (power 1,008) matches the enemy stat totals up to about LOC 82 ([campaign.md](../design/campaign.md#difficulty-curve)); past that, element and talents decide |
| Boss ladder | Max God teams win 93% at gate 1 down to 0–14% from gate 15 (9 Dec sim, before the new rolls); single talents cause spikes |
| Is the diamond grind intended? | Gold packs, 3v3 first clears, travellers, farm and minigames now give diamonds ([economy](../design/economy-and-stamina.md#diamond-income)) |
| Relay battles with the 3 slots in 1v1? | Known issue 1 |
| Should "both fighters fall" count as a win, and a timeout as a loss? | Current behaviour |
| Replace the anime characters, portraits and name before any public release? | GDD §11 |
| Is the original design doc ("Thiet ke Game The Bai - He thong 1 The Nang Cap") available for `Docs/reference/`? | Referenced by `GameRules.cs` section numbers |

## Cleanup

Candidates. Confirm before deleting anything.

| Item | Why it can go |
|---|---|
| `_Backup_before_*` folders (4, outside `Assets`) | Snapshots from before git history; now ignored and untracked |
| Legacy pipeline: `Assets/Data/cards.csv`, `Assets/Cards/`, `Assets/CardData_Example.csv`, `CardImporter` | Replaced by `campaign.csv` + `CampaignGenerator` (deleting `Assets/Cards` is waiting for approval) |
| `SampleScene` | Unused (known issue 3) |
| `BattleSystem` + `BattleSystemTest` | Legacy wrapper; screens and simulators use `BattleEngine` directly |
| `anigame-simulation/` | Empty nested git repo (now git-ignored) |
