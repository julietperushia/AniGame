# AniGame documentation

Updated on **2026-12-10** against the working tree (town and open world, 3v3 modes, farm, minigames, tutorials,
unique cards and Clone Orbs, the December stat rolls, the Release Builder).

## The one rule: the code is the source of truth

Every number in these docs comes from the code or a config file, and each doc names its source. If a doc and the code
disagree, **the code wins**: fix the doc, or file the difference in [project/roadmap.md](project/roadmap.md#known-issues).
The in-game **Library** and the tutorials build their pages from the same rules at runtime, so they are always
current; these docs are a snapshot.

Balance lives in three places: `Assets/Scripts/Rules/` (code constants), `Assets/Resources/GameBalance.asset`
(battle numbers tuned in the Inspector) and `Assets/Resources/Config/*.json` (bosses, minigames, farm, tutorials,
edited in Test Mode). Talent numbers are fields on the talent assets.

The original design document, *"Thiet ke Game The Bai - He thong 1 The Nang Cap"* ("Card Game Design: the Single
Upgradable Card System"), is referenced by section number in `GameRules.cs` but is **not in the repo**.

## Reading order

| # | Document | Read it for |
|---|---|---|
| 1 | [GDD.md](GDD.md) | What the game is, the core loop, progression, every system in brief |
| 2 | [design/cards-and-rarity.md](design/cards-and-rarity.md) | Stats, rolls, the 9 rarities, build slots, clones |
| 3 | [design/combat.md](design/combat.md) | Turn order, mana, the damage formula, status effects, pause |
| 4 | [design/elements.md](design/elements.md) | The 9×9 element chart |
| 5 | [design/talents.md](design/talents.md) | All 125 talents (+ [talents.csv](talents.csv) with every number) |
| 6 | [design/fusion-and-rerolls.md](design/fusion-and-rerolls.md) | Fusion, materials, rerolls, KEEP, clones, God Orbs, dismantling |
| 7 | [design/economy-and-stamina.md](design/economy-and-stamina.md) | Currencies, income, shop, stamina |
| 8 | [design/gacha-packs.md](design/gacha-packs.md) | The 6 packs and their odds |
| 9 | [design/buffs.md](design/buffs.md) | The 27 permanent buffs |
| 10 | [design/campaign.md](design/campaign.md) | Locations, floors, the Spire, difficulty curve |
| 11 | [design/town-and-open-world.md](design/town-and-open-world.md) | The town, its buildings, the open world, travellers |
| 12 | [design/hidden-location-and-boss.md](design/hidden-location-and-boss.md) | 3v3 rules, the Hidden Location, the 20 boss gates |
| 13 | [design/farm.md](design/farm.md) | The resource farm and fragments |
| 14 | [design/minigames.md](design/minigames.md) | The 6 minigames and their prizes |
| 15 | [ux/screens-and-flow.md](ux/screens-and-flow.md) | The 16 scenes, navigation, tutorials, Test Mode |
| 16 | [art/art-and-audio-guide.md](art/art-and-audio-guide.md) | Visual direction, pixel art, icon, replaceable art, sound, credits |
| 17 | [tech/architecture.md](tech/architecture.md) | How the code is organised and the rules it must keep |
| 18 | [tech/data-pipeline.md](tech/data-pipeline.md) | Sheets and configs → assets; how to add cards, talents, packs, buffs |
| 19 | [tech/save-format.md](tech/save-format.md) | What is saved, where, how it is protected and migrated |
| 20 | [tech/editor-tools.md](tech/editor-tools.md) | Tools menu, Release Builder, simulators, Talent Balancer, Dev Bridge |
| 21 | [project/roadmap.md](project/roadmap.md) | Feature status, known issues, open questions |
| 22 | [project/changelog.md](project/changelog.md) | History |
| 23 | [legal/README.md](legal/README.md) | Terms of Service, Rules, Privacy, Credits: where they live and how to change them |

## Conventions

- File names are lowercase kebab-case.
- HP is shown on the battle scale: HP stat × the HP multiplier (10 by default, `GameBalance.asset`).
- "+3%" on a chance means **percentage points** (12% → 15%), not a relative increase, unless a doc says otherwise.
- Code references use repo-relative paths: `Assets/Scripts/Rules/GameRules.cs`.
- Talent numbers are written "5% (Max 6%)": the Common value, then the God value.
- Sections that need a decision nobody has made yet are marked **TBD**.
