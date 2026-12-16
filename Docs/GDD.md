# AniGame: Game Design Document

| | |
|---|---|
| **Genre** | Single-player card battler / auto-battler with gacha-style progression, wrapped in a pixel-art town |
| **Engine** | Unity 6000.2.15f1, URP 2D, uGUI, Input System |
| **Platform** | Windows x64 (Release Builder + Setup.exe updates). Other platforms: **TBD** |
| **Players** | 1, offline |
| **Status** | Feature-complete prototype: town + open world, campaign, 3v3 modes, side modes, release pipeline (version 1.0.0 built) |
| **Last verified** | 2026-12-10 against the working tree |

---

## 1. Pitch

**You are the card.** Make a character (your own name, your own picture), walk out of your pixel-art town and climb
the **Spire**: 100 anime-themed locations, one character from a different anime on each floor. You never collect
other characters. You collect *copies of yourself* at different rarities, and fuse them to raise your card from
**Common** to **God**.

Every win pays gold. Gold buys packs, orbs and rerolls; each reroll is a gamble on your card's stats, element or
talent. Permanent buffs tilt the odds toward you. Later, your three best cards fight together as a team in the
Hidden Location and against 20 bosses, and travellers in the endless world around the town offer free duels.

## 2. Design pillars

1. **One card, many decisions.** Depth comes from upgrading your character: rarity, four stat rolls, element,
   talent (two on God cards). Three build slots; to keep a build while you keep rolling, clone it.
2. **Readable auto-battles.** Fights resolve on their own and play back with anime-style effects, damage numbers
   and a full battle log you can pause and scroll, so you can see *why* you won or lost.
3. **Gambling without real money.** Fusion, rerolls, packs and stat rolls are random, but every currency is earned
   in play. Buffs soften bad luck; there is no pity counter.
4. **A long climb in a cosy world.** 100 locations (~2,350 floors), 9 rarities, then 3v3 end-game modes, all reached
   by walking around a town that keeps growing into an endless map.

## 3. Player character

- Created on first launch (`UI/CharacterScreen.cs`, the Adventurers' Guild in town): a name (1–20 characters) and a
  picture, imported from the PC (a file, path or URL) or picked from the built-in anime portraits.
- **The character is the only one you collect** (user rule, 15 Nov 2026). Every card you own shows your character's
  name and art; cards differ only in rarity and build. A single card can be given its own name and picture
  (click its name in the Collection).
- In town the player is a pixel-art knight.

## 4. Core loop

```mermaid
flowchart LR
    T[Town] -->|The Spire| A[Pick a floor]
    A -->|5 stamina| B[Auto-battle]
    B -->|win| C[Gold, fragments, orbs,<br/>chance of a card]
    B -->|lose| H[Hints: element,<br/>reroll, fuse]
    C --> D{Spend}
    D --> E[Gacha packs<br/>gold → diamonds]
    D --> F[Collection:<br/>fuse, reroll, keep, clone]
    D --> G[Shop orbs /<br/>permanent buffs]
    E --> F
    F --> A
    G --> A
    H --> F
    T --> W[Open world:<br/>free traveller duels]
    T --> S[Farm, minigames,<br/>tutorials]
    F -->|3 Mythic+ / 1 God| X[Hidden Location /<br/>Boss gates 3v3]
```

**Moment to moment:** walk to a building, choose a floor and a build slot, press FIGHT, watch the battle at x1 or
x1.5 (PAUSE any time), collect the rewards, then retry or move to the next floor.

**Session:** stamina caps a session at about 30 fights (150 stamina ÷ 5), plus stamina earned back from first clears,
buffs and LOC clears. It regenerates 2 points every 5 minutes. Between fights the player upgrades cards, opens
packs, collects the farm, plays a minigame (5-minute cooldown) or explores for travellers (free fights).

**Long term:** clear locations in order (each one unlocks the next and refills stamina), raise your card's rarity,
buy permanent buffs. New Generation unlocks God. Three Mythic+ cards open the Hidden Location; one God card opens
the bosses.

## 5. Progression

| Axis | Range | Driven by | Details |
|---|---|---|---|
| Card rarity | Common → God (9 tiers) | Fusion: main card + 2 same-rarity copies (or materials) + Fusion Orbs | [fusion-and-rerolls.md](design/fusion-and-rerolls.md) |
| Card build | 4 stat rolls (±10 … ±50, bell curve), element, talent | Gold rerolls, Element / Talent Orbs; Clone Orbs to keep builds | [cards-and-rarity.md](design/cards-and-rarity.md) |
| God power | +0% → +20% all stats | God Orbs (50% success each) | [fusion-and-rerolls.md](design/fusion-and-rerolls.md#god-orb) |
| Campaign | LOC 1 → 100 | Clearing every floor of a location | [campaign.md](design/campaign.md) |
| End game | Hidden Location 20 × 3 floors, 20 boss gates | Your 3 build slots as a team | [hidden-location-and-boss.md](design/hidden-location-and-boss.md) |
| Account | 27 permanent buffs | Gold, diamonds, fragments | [buffs.md](design/buffs.md) |
| Farm | Level 1 → 50 | Fragments | [farm.md](design/farm.md) |
| Build slots | 1 → 3 | Diamonds (0 / 300 / 600) | [cards-and-rarity.md](design/cards-and-rarity.md#build-slots) |

Rarity raises every stat by 5% per tier (God = +40%), widens the stat roll range, and makes talents up to 20%
stronger. Enemy power rises from 100 at LOC 1 to 1,090 at LOC 100 (+10% from LOC 80). See the
[difficulty curve](design/campaign.md#difficulty-curve).

## 6. Systems summary

| System | In one paragraph | Spec |
|---|---|---|
| **Combat** | 1v1, turn-based, automatic. The faster card acts first each round. Each turn: status effects → turn-start talents → active talent (if mana is full) → normal attack → mana gain. Enrage from round 20 (+10% ATK per round), healing fatigue after round 10, draw at round 50 (at the default HP ×10). | [combat.md](design/combat.md) |
| **3v3** | The 3 build slots become one team (added HP / ATK / DEF, shared mana and statuses); each card acts on its own SPD. Used by the Hidden Location, bosses and team travellers. | [hidden-location-and-boss.md](design/hidden-location-and-boss.md) |
| **Elements** | 9 elements: a five-element cycle, Dark ⇄ Light, Neutral and Non-Neutral. Advantage ±25%, same element −12.5%. | [elements.md](design/elements.md) |
| **Talents** | 125 talents (57 active, 68 passive); every card has one, God cards two. Numbers scale with rarity. | [talents.md](design/talents.md) |
| **Fusion** | Main card + 2 fodder of the same rarity (cards or materials) + Fusion Orbs → +1 rarity. 100% (Common) down to 15% (Mythic → God). | [fusion-and-rerolls.md](design/fusion-and-rerolls.md) |
| **Rerolls & clones** | Gold rerolls all 4 stats; Element / Talent Orbs (or gold) reroll element or talent. A reroll is a preview until you KEEP it. One card = one build; a Clone Orb copies a card into a frozen clone. | [fusion-and-rerolls.md](design/fusion-and-rerolls.md#rerolls) |
| **Economy** | Gold (fights), diamonds (gold packs, first clears in 3v3, travellers, farm…), fragments (wins, farm), five orb types. | [economy-and-stamina.md](design/economy-and-stamina.md) |
| **Gacha** | 3 gold packs and 3 diamond packs, 5 items each; slot 1 is always a card of the pack's rarity. No pity. | [gacha-packs.md](design/gacha-packs.md) |
| **Buffs** | 27 permanent upgrades in 5 groups (Fusion, Collection, Economy, Combat, Farm), bought once. | [buffs.md](design/buffs.md) |
| **Stamina** | Max 150, each fight costs 5, +2 every 5 minutes. Refunds for first clears, LOC clears and buffs. | [economy-and-stamina.md](design/economy-and-stamina.md#stamina) |
| **Campaign** | 100 locations on the Spire, each themed on one anime, 12–36 floors each. | [campaign.md](design/campaign.md) |
| **Town & world** | Walkable pixel-art town; every module is a building; endless seeded world with travellers, the Old Mine and the Hidden Portal. | [town-and-open-world.md](design/town-and-open-world.md) |
| **Side modes** | Resource farm (production over time, fragments); 6 minigames drawn at random with prizes; 16 guided tours with one-time rewards. | [farm.md](design/farm.md), [minigames.md](design/minigames.md), [screens](ux/screens-and-flow.md#tutorials) |

## 7. Screens

Town · The Spire · Button screen (main menu) · Character · Location Map · Collection · Gacha · Shop · Buffs ·
Library · Battle · Hidden Location · Team Battle · Boss · Minigames · Farm. Flow and purpose:
[ux/screens-and-flow.md](ux/screens-and-flow.md).

## 8. Content in the current build

| Content | Count | Source |
|---|---|---|
| Campaign locations / floors | 100 / 2,358 (82 anime) | `Assets/Data/campaign.csv` |
| Hidden Location | 20 LOCs × 3 floors × 3 characters (20 anime) | `Assets/Data/hidden_locations.csv` |
| Boss gates | 20 | `Assets/Resources/Config/bosses.json` |
| Talents | 88 (46 active, 42 passive) | `Assets/Scriptable Objects/Talent/` |
| Permanent buffs | 27 | `Assets/Scripts/Rules/Buffs.cs` |
| Gacha packs | 6 | `Assets/Scripts/Rules/Packs.cs` |
| Minigames | 6 | `Assets/Scripts/UI/Minigames/` |
| Guided tours | 16 | `Assets/Scripts/Data/TutorialContent.cs` |
| Rarities / elements | 9 / 9 | `CardRarity.cs`, `CardElement.cs` |
| Scenes | 16 (+ the unused `SampleScene`) | `ProjectSettings/EditorBuildSettings.asset` |
| Music | 5 tracks (menu, town, calm, night, battle) | `Assets/Art/SoundSFX` → `Resources/SoundBank.asset` |
| Sound effects | Recorded clips for clicks, packs, sword hits…; everything else synthesised (`SfxSynth`) | `Assets/Art/SoundSFX`, `Audio/SfxSynth.cs` |

## 9. Monetisation

**None.** Every currency is earned through play, and nothing is sold for real money. Whether that stays true is
**TBD**.

## 10. Audience, platform and release

- Windows x64 builds and installers are made with **Tools › AniGame › Release Builder**; a newer `Setup.exe`
  updates an installed game in place and saves survive updates ([editor-tools.md](tech/editor-tools.md#release-builder-setupexe-updates)).
- Test Mode only exists in the editor and in development builds; release builds don't have it.
- Audience, other platforms and whether a public release is planned: **TBD**. Section 11 matters before any public
  release.

## 11. Content and IP notes

Write these down honestly, so nobody mistakes them for original content later:

- **Characters and art.** Every campaign enemy, Hidden Location character and boss is a real anime character.
  Portraits come from MyAnimeList / AniList URLs (downloaded into `Assets/Campaign/Images/`, `RemoteImageCache` at
  runtime) and from pictures the user added (`Assets/Art/Assests/Boss`).
- **Mechanics.** The rules are modelled on the community game *Anigame* (a Discord card bot); code comments say so,
  and the damage formula comes from a community Anigame calculator. Even the name "AniGame" is close.
- **Town art and audio** are third-party packs with their own licences and credit requirements (some forbid NFT /
  AI use) ([art-and-audio-guide.md](art/art-and-audio-guide.md#third-party-art-in-the-town-credits)).
- Before any public release: replace or license the characters and portraits, choose a distinct name, check every
  pack licence, and set the Player Settings company name (it is part of the save path and can't change later).

## 12. Decision log

From dated or attributed code comments and the user's requests. Decisions from the original design doc are the
defaults everywhere else.

| Date | Decision | Where |
|---|---|---|
| — | One card type: every stat has a base of 100 | `Rules/GameRules.cs` |
| — | Every talent can appear at every rarity; talent strength grows up to +20% at God | `Rules/GameRules.cs` |
| — | Extra Fusion Orbs don't raise the fusion success rate | `Rules/GameRules.cs` |
| — | Floor enemies use the sheet's stats (the POWER column already scales them) | `Rules/GameRules.cs` |
| 15 Nov 2026 | Your own character is the only character you can collect; 22 permanent buffs | `Data/PlayerProfile.cs`, `Rules/Buffs.cs` |
| 26 Nov 2026 | HP multiplier and healing fatigue in `GameBalance.asset`; Silence becomes a passive | `Rules/GameBalance.cs` |
| 27 Nov 2026 | Talent Orb 7,000 → 1,000 gold; max stamina 150, +2 per 5 minutes; resource farm (makes card materials) | `Rules/GameRules.cs`, `Data/FarmConfig.cs` |
| 28–29 Nov 2026 | The game lives in a pixel-art town; endless seeded world with travellers; mine and portal moved out of town | `Scripts/Town/` |
| 29 Nov 2026 | Travellers pay about a replay; 5 farm buffs (gold + fragments) | `Data/PlayerProfile.World.cs`, `Rules/Buffs.cs` |
| 9 Dec 2026 | 20 boss gates ("gentle ladder"); saves survive updates; Release Builder + Setup.exe | `bosses.json`, `Editor/ReleaseBuilder.cs` |
| 10 Dec 2026 | Stat rolls ±(10 + 5 × tier) on a bell curve; one card = one build, Clone Orb (50,000, sells 25,000); old extra slots became free clones | `Rules/GameRules.cs`, `Data/PlayerProfile.cs` |
| 10 Dec 2026 | Minigames drawn at random; no SKIP, max speed x1.5, PAUSE menu; campaign LOC 80+ enemies +10% (bosses and Hidden Location not buffed: they already scale with the max stat) | `UI/MinigamesScreen.cs`, `UI/BattlePauseMenu.cs`, `Rules/GameRules.cs` |
| 10 Dec 2026 | Mimic pays Nothingness on every copy; Hex swap is permanent; Silence −25% damage taken; Dominance +12% DEF when behind; Momentum heals 20% at max stacks | `Scripts/Talents/` |

## 13. Open design questions

See [project/roadmap.md](project/roadmap.md#open-design-questions).
