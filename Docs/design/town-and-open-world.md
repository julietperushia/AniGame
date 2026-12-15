# Town and open world

**Source of truth:** `Assets/Scripts/Town/` (`TownScreen`, `TownPlayer`, `TownGrid`, `WorldGen`, `WorldStreamer`,
`WorldNpc`, `NpcDialog`, `TowerScreen`), `Assets/Scripts/Data/NpcInfo.cs`, `Assets/Scripts/Data/PlayerProfile.World.cs`,
`Assets/Resources/Pixel/town_layout.json`

The game opens in a walkable **pixel-art town** (scene `Town`, first in the build settings). Every module of the game
is a building you walk into. Around the town lies an **endless open world** made from a seed, with travellers to duel
and two landmarks: the Old Mine (bosses) and the Hidden Portal (Hidden Location).

## Controls

| Action | Keys / mouse |
|---|---|
| Walk | WASD or arrow keys (Shift = run: 6.6 instead of 4.2 tiles per second) |
| Walk to a spot | Click the ground (A* path around obstacles) |
| Use a building / talk | Walk up to it and press **E**, Space or Enter, or click it (the hero walks there first) |
| Button screen | **MENU** (top left) or **Escape**: every building as a button that opens its screen right away; the hero stays where they stood, however far from town (only **PLAY** teleports to the Tower) |
| Minimap | Top left, with your tile coordinates; mine and portal markers stay pinned to its edge |

The hero's position is saved (`SaveData.hasTownPos / townX / townY`), so the game reopens where you left.

## The town

40 × 30 tiles of 32 px (`town_layout.json`). Buildings and what they open:

| Building | Opens |
|---|---|
| **The Spire** (clock tower) | The Spire screen: the 100 campaign LOCs as the floors of one tower ([campaign](campaign.md)) |
| **Card Chest** (by your house) | Collection |
| **Your House** | The button screen (the old main menu): every module, SETTINGS, RESET SAVE, QUIT |
| **Storage** | Settings: volume, graphics, EXPORT / IMPORT SAVE |
| **Adventurers' Guild** | Character (name and picture) |
| **Merchant** | Orb shop |
| **Fortune Teller's Tent** | Gacha |
| **Wizard's Hut** | Permanent buffs |
| **Library** | The in-game guide |
| **Farm** | Resource farm ([farm.md](farm.md)) |
| **Toy Maker's** | Minigames ([minigames.md](minigames.md)) |
| **School** | Tutorials (guided tours and the tutorial book) |

Buildings show badges: the next LOC on the Spire, the farm's fill (or FULL!), minigames READY, unlock progress for
the mine and the portal, NEW tours on the school.

## The open world

| Rule | Value |
|---|---|
| Seed | `SaveData.worldSeed`, made on the first town visit; the whole map comes from it (kept in exports) |
| Chunks | 16 × 16 tiles, built as you walk (nearest first), unloaded more than 3 chunks away |
| Biomes | Forest, Pines, Rocky, Meadow (from noise): trees, rocks, bushes, grass, stumps |
| Roads | The town's exit roads continue into the world with a slight wiggle |
| Life | 35% of chunks have a campfire; 0–3 animals per chunk (deer, fox, boar, bear, wolf, bunny, birds…) |

### Landmarks

| Landmark | Where | Opens |
|---|---|---|
| **The Old Mine** | About 4.5 chunks (~72 tiles) east of town, by the east road | Boss gates ([hidden-location-and-boss.md](hidden-location-and-boss.md#boss)) |
| **Hidden Portal** | About 4.5 chunks north of town, beside the north road | Hidden Location ([hidden-location-and-boss.md](hidden-location-and-boss.md#hidden-location)) |

Both are always there; the screens behind them stay locked until their unlock rule is met.

## Travellers (NPCs)

Every chunk outside the town area has one traveller, plus a 40% chance of a second. Everything about a traveller
(name, epithet, title, story, look, power, cards) comes from the world seed, so the same traveller is always in the
same place.

| Rule | Value |
|---|---|
| Power | `1 + max(0, distance in chunks − 1.2) × 4.2 ± 3`, clamped to 1–100: the LOC their card comes from |
| Title | Wanderer (≤10), Duelist (≤25), Veteran (≤45), Champion (≤65), Master (≤85), Legend |
| 1v1 traveller | A campaign floor card of LOC = power (random floor) |
| 3v3 traveller | From 3 chunks out, 28% are teams: a Hidden Location floor matching their power. You need the Hidden Location rule (3 cards of Mythic or higher, all 3 build slots filled) |
| Fight | **Free** (no stamina), retry as often as you like, no campaign progress |
| After you win | The traveller is gone for good (`SaveData.npcDefeated`, ids `"chunkX,chunkY,index"`) and pays once |

The dialog shows the story, the traveller's card(s) with their power colour against your LOC, the reward, CHANGE
SLOT, and FIGHT (1v1 → Battle scene, 3v3 → TeamBattle scene).

### Traveller rewards

From `PlayerProfile.World.cs` (tune the constants there). They pay about what a replay pays.

| Reward | 1v1 | 3v3 |
|---|---|---|
| Gold | Campaign floor gold (`20 × LOC + 5 × floor`), Golden Touch applies | Hidden Location replay gold (25%) |
| Diamonds | 1 per 25 LOC, rounded up (1–4) | 1 + Hidden LOC ÷ 4 (1–6) |
| Fusion Orb | 1 | 1 |
| Element / Talent Orb | 10% each | 10% each |
| Card (your hero at the strongest enemy card's rarity) | The floor drop chance (+ Hunter's Instinct) | 5% |
| God Orb | 10% if their best card is God (God cards never drop) | same |

## The Spire

`TowerScreen` (scene `Tower`): a tall tower in the sky with one floor per LOC (LOC 1 at the bottom, a ledge every
10th), the hero standing on your current LOC. Click a floor to open it on the location map, or press GO TO LOC n.
The location map's BACK returns to the Spire.

## Art

The town uses third-party pixel-art packs (credits in [art-and-audio-guide.md](../art/art-and-audio-guide.md#third-party-art-in-the-town-credits));
`town_layout.json` and the walk grid are made by the cloud art scripts and imported with
**Tools › AniGame › Reimport Pixel Art**. The Town and Tower scenes are built by `TownSceneBuilder`
(**Tools › AniGame › Steps › Build Town Scenes**).
