# Permanent buffs

**Source of truth:** `Assets/Scripts/Rules/Buffs.cs` (user list, 15 Nov 2026). Effects are applied in
`PlayerProfile.cs` and `BattleEngine.cs`.

**27 buffs** in 5 groups. Each is **bought once and kept forever**, on the **Buffs** screen (the Wizard's Hut in
town). Prices are mixed: economy and stamina buffs cost gold, fusion, collection and combat buffs cost diamonds, and
farm buffs cost gold and fragments. A "+X%" chance adds percentage points.

## Fusion & RNG (diamonds)

| Buff | Price | Effect |
|---|---|---|
| Fusion Protection | 300 diamonds | A failed fusion loses 1 fodder card instead of 2 |
| Fusion Blessing | 800 diamonds | 3% chance a successful fusion jumps one extra rarity (never into Mythic or God) |
| Fusion Fortune | 300 diamonds | +3% fusion success rate |
| Lucky Fusion | 100 diamonds | After a fusion: 5% + 5% per Fusion Orb used chance to get 1 orb back |

## Cards & Collection (diamonds)

| Buff | Price | Effect |
|---|---|---|
| Hunter's Instinct | 300 diamonds | +10% chance to get a card from a defeated enemy |
| Rare Encounter | 300 diamonds | 3% chance a card you get is one rarity higher (only below Ultra Rare, so it tops out at Ultra Rare) |
| Treasure Hunter | 100 diamonds | 5% chance per win of rare loot: Fusion / Element / Talent Orb or 10 diamonds |
| Berserker | 50 diamonds | −10% build slot unlock cost |

## Economy & Resources (gold)

| Buff | Price | Effect |
|---|---|---|
| Gold Cashback | 40,000 | 15% of the gold you spend comes back |
| Golden Touch | 15,000 | +10% gold earned |
| Merchant's Favor | 5,000 | −5% in the orb shop |
| Efficient Upgrader | 15,000 | −10% gold on card rerolls |
| Salvage Expert | 5,000 | Unlocks dismantling: a card is worth half its rarity's stat reroll cost |

## Combat & Exploration (combat buffs: diamonds; stamina buffs: gold)

| Buff | Price | Effect |
|---|---|---|
| The Flash | 300 diamonds | +2% evasion |
| Head Hunter | 300 diamonds | +2% crit chance |
| Strongest Hero | 100 diamonds | 1% chance the enemy loses 50% HP when the battle starts |
| Second Wind | 100 diamonds | 1% chance to revive with 1 HP instead of dying (once per battle) |
| Stamina Master | 40,000 | Doubles stamina regen: 4 every 5 minutes instead of 2 |
| Elixir | 15,000 | +2 stamina after any win |
| Potion of Stamina | 15,000 | +50 max stamina, 150 → 200 (also adds 50 stamina right away) |
| Returning Heroes | 5,000 | +1 stamina when you are defeated |
| **New Generation** | **3,000 diamonds** | **Unlocks the God rarity: Mythic cards can be fused into God** |

## Farm (gold + fragments)

Shown under the economy buffs on the Buffs screen. Applied in `PlayerProfile.Farm.cs` (`FarmRates`,
`FarmStorageHours`, `FarmSpeed`, `CollectFarm`, `FarmUpgradeCost`); the farm screen lists the ones you own.

| Buff | Price | Effect |
|---|---|---|
| Farmer | 15,000 + 1,500 fragments | The farm makes 15% more fragments |
| Lazy | 10,000 + 1,000 fragments | +10% storage capacity |
| Hardwork | 25,000 + 3,000 fragments | Farm time runs 10% faster (production and the storage filling) |
| Reserve | 20,000 + 2,500 fragments | On collect, 15% of the collected farm time goes back into the storage (collect 4h: 4h of loot, 36 min stay) |
| Bargain | 15,000 + 2,000 fragments | −20% fragments per farm upgrade |

## Totals

| Currency | Buffs | Total cost |
|---|---|---|
| Gold | 9 (+5 farm) | 155,000 gold (+85,000 gold and 10,000 fragments for the farm buffs) |
| Diamonds | 13 | 6,050 diamonds |

## Design notes

- **New Generation** is the late-game gate. It costs almost as many diamonds as all 12 other diamond buffs combined
  (3,050), and without it God cards can't be made at all.
- Buff ids (`fusion_protection`, `new_generation`, …) are stored in save files. **Never rename an id**
  (`Buffs.cs:24`). Change the display name instead.
- Combat buffs only apply to the player (`PlayerProfile.ApplyCombatBuffs`).

## Adding a buff

See [data-pipeline.md](../tech/data-pipeline.md#add-a-permanent-buff).
