# Economy and stamina

**Source of truth:** `Assets/Scripts/Rules/GameRules.cs`, `Assets/Scripts/Data/PlayerProfile.cs`,
`Assets/Scripts/Rules/Packs.cs`, `Assets/Scripts/Rules/Buffs.cs`

## Currencies

| Currency | Start | Comes from | Spent on |
|---|---|---|---|
| **Gold** | 3,000 | Every floor win, gold pack items, diamond pack items, dismantling, Gold Cashback | Gold packs, orb shop, stat rerolls, element/talent rerolls without an orb, gold buffs |
| **Diamonds** | 0 | Gold packs (doc 7.1), Treasure Hunter, Hidden Location first clears, travellers, the farm, minigame and tutorial prizes | Diamond packs, diamond buffs, build slots 2–3 |
| **Fusion Orb** | 2 | 5% chance per win, packs, shop (1,000 gold), travellers (1 each), the farm, Treasure Hunter, Lucky Fusion refunds, prizes | Fusion |
| **Element Orb** | 0 | Packs, shop (3,500 gold), travellers (10%), the farm, Treasure Hunter | Element reroll |
| **Talent Orb** | 0 | Packs, shop (1,000 gold), travellers (10%), the farm, Treasure Hunter, prizes | Talent reroll |
| **Clone Orb** | 0 | Shop (50,000 gold) | Copy a card into a frozen clone (sells for 25,000) |
| **Fragments** | 0 | The farm, every floor win (2 + 0.1 × LOC) | Farm upgrades, farm buffs |
| **God Orb** | 0 | 10% per win against a God enemy, diamond pack bonus, boss gates, God travellers, the minigame roulette | God Orb on a God card. **Never sold** |
| **Stamina** | 150 | Regeneration and refunds ([below](#stamina)) | 5 per fight (campaign, Hidden Location, bosses) |

```mermaid
flowchart LR
    F[Floor wins] -->|gold| G((Gold))
    F -->|5%| FO[Fusion Orb]
    F -->|card drop| C[Cards]
    G --> GP[Gold packs]
    GP -->|diamonds| D((Diamonds))
    GP --> C
    G --> SH[Orb shop]
    G --> RR[Stat rerolls]
    G --> GB[Gold buffs]
    D --> DP[Diamond packs]
    D --> DB[Diamond buffs]
    D --> SL[Build slots]
    DP --> C
    DP -->|bonus| GO[God Orb]
    C --> FU[Fusion]
    FO --> FU
```

## Battle rewards

From `PlayerProfile.ApplyVictory` (`PlayerProfile.cs:1119`). Every win pays out, not just the first clear of a
floor.

| Reward | Amount / chance | Notes |
|---|---|---|
| Gold | **20 × LOC + 5 × floor** | ×1.1 with Golden Touch. LOC 1 floor 1 = 25; LOC 50 floor 10 = 1,050; LOC 100 floor 36 = 2,180 |
| Card | By enemy rarity: 12% (Common) … 1% (Legendary, Mythic), God never | +10 points with Hunter's Instinct. The card is **your character** at the enemy's rarity, with the **enemy's talent and element** and random rolls |
| Fusion Orb | 5% | |
| Fragments | 2 + 0.1 × LOC, rounded | Farm currency ([farm.md](farm.md)) |
| Treasure (buff) | 5% with Treasure Hunter | 40% Fusion Orb, 25% Element Orb, 15% Talent Orb, 20% 10 diamonds |
| God Orb | 10% | God-rarity enemies only |
| Stamina | +2 on a first clear | +2 more with Elixir on any win. Clearing a location's last floor refills stamina to max |

**Rare Encounter** (buff): 3% chance any card you get, from a drop or a pack, comes one rarity higher. It only
upgrades cards below Ultra Rare, so the best result is Ultra Rare.

On defeat (including TIME UP) you get nothing, except +1 stamina with Returning Heroes.

## Orb shop

From `GameRules.cs:61-63`. Bought with gold, in any quantity.

| Orb | Price | With Merchant's Favor (−5%) |
|---|---|---|
| Fusion Orb | 1,000 | 950 |
| Element Orb | 3,500 | 3,325 |
| Talent Orb | 1,000 | 950 |
| Clone Orb | 50,000 | 47,500 |
| God Orb | not sold | — |

A clone sells back for **25,000** gold (half a Clone Orb, no discount or Golden Touch).

## Gold modifiers

| Buff | Effect | Code |
|---|---|---|
| Golden Touch | +10% on all gold **earned** (wins, pack gold, dismantling) | `PlayerProfile.EarnGold` |
| Gold Cashback | 15% of all gold **spent** comes back immediately | `PlayerProfile.SpendGold` |
| Merchant's Favor | −5% on the orb shop | `PlayerProfile.OrbShopPrice` |
| Efficient Upgrader | −10% on stat rerolls, and on gold-paid element/talent rerolls | `PlayerProfile.StatRerollPrice` |

## Other income

| Source | Pays | Spec |
|---|---|---|
| Hidden Location (3v3) | First clear: 1,500 × LOC + 500 × floor gold and 20 × LOC + 10 × floor diamonds (13,800 diamonds for all 60 floors); replays 25% gold | [hidden-location-and-boss.md](hidden-location-and-boss.md#rewards) |
| Boss gates | God Orbs, God materials, 5,000–52,500 gold per first clear; replays 25% | [hidden-location-and-boss.md](hidden-location-and-boss.md#boss) |
| Travellers | Once each: floor gold (1v1) or Hidden replay gold (3v3), 1–6 diamonds, 1 Fusion Orb, orb and card chances | [town-and-open-world.md](town-and-open-world.md#traveller-rewards) |
| Farm | Fragments, gold, materials, orbs, diamonds per hour | [farm.md](farm.md) |
| Minigames | One game per 5 minutes: card packs, gold, diamonds, stamina, orbs, a God Orb | [minigames.md](minigames.md) |
| Tutorials | One-time reward per tour (gold, orbs, a pack, diamonds) | [screens-and-flow.md](../ux/screens-and-flow.md#tutorials) |

## Diamond income

Gold packs are the steady diamond source (with Treasure Hunter); the [other income](#other-income) adds first
clears in the Hidden Location, travellers, the farm and prizes. Expected diamonds per pack = 4 rolled slots × chance
× amount (`PackDefinition.ExpectedDiamonds`):

| Gold pack | Price | Expected diamonds | Diamonds per 1,000 gold |
|---|---|---|---|
| Common | 1,000 | 0.8 | 0.8 |
| Rare | 3,000 | 4.8 | 1.6 |
| Super Rare | 10,000 | 24 | 2.4 |

So the cheapest diamond pack (100 diamonds) costs about **42,000 gold** of Super Rare packs, or 125,000 gold of
Common packs, before counting the other items in them. Full odds: [gacha-packs.md](gacha-packs.md).

## Stamina

From `GameRules.cs:70-75` (user rules, 15 Nov 2026) and `PlayerProfile.cs:1013-1068`.

| Rule | Value | Buff |
|---|---|---|
| Max stamina | 150 | **Potion of Stamina**: 200 (+50) |
| Cost per fight | 5 | — |
| Regeneration | +2 every 5 minutes | **Stamina Master**: doubles it, +4 every 5 minutes |
| First clear of a floor | +2 | — |
| Any win | — | **Elixir**: +2 |
| Defeat | — | **Returning Heroes**: +1 |
| Clearing a location (unlocks the next) | Refill to max | — |

- Stamina is spent when you press FIGHT on the map, or RETRY on the battle screen.
- A full bar is 30 fights (40 with Potion of Stamina). Refilling 150 from empty takes **6 h 15 min** (3 h 8 min with Stamina Master).
- Regeneration is calculated from a saved timestamp, so it continues while the game is closed. It stops at
  max, and gains can't push stamina above max.
