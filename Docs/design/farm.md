# Resource farm

**Source of truth:** `Assets/Scripts/Data/FarmConfig.cs`, `Assets/Resources/Config/farm.json`,
`Assets/Scripts/Data/PlayerProfile.Farm.cs`, `Assets/Scripts/UI/FarmScreen.cs`, `Assets/Scripts/Rules/Buffs.cs` (farm buffs)

The **Farm** building in town (scene `Farm`) produces resources over time, even while the game is closed. You
collect them by hand, and spend **fragments** to level the farm up.

## Production

Per hour at farm level L (L − 1 = levels above 1), from the current `farm.json`:

| Item | Per hour | At level 1 | At level 10 |
|---|---|---|---|
| Fragments | 10 + 10 × (L − 1) | 10 | 100 |
| Gold | 100 + 150 × (L − 1) | 100 | 1,450 |
| Card materials | 1 + (L − 1) ÷ 2 | 1 | 5 |
| Orbs | 1 + (L − 1) ÷ 3 | 1 | 4 |
| Diamonds | 1 + (L − 1) ÷ 2 | 1 | 5 |

- **Orbs** are Fusion, Element or Talent; the cheaper an orb is in the shop, the more often it comes
  (weight = 1 ÷ price: Fusion 43.75%, Element 12.5%, Talent 43.75%).
- **Card materials** count as fusion fodder ([fusion-and-rerolls.md](fusion-and-rerolls.md#card-materials)). Their
  rarity is rolled: Uncommon starts at level 3, then one more rarity every 2 levels up to Legendary (level 13), each
  ramping up over 3 levels to its max chance (Uncommon 10%, Rare 8%, Super Rare 5%, Ultra Rare 3%, Epic 1.5%,
  Legendary 0.5%); the rest are Common.
- Fractions are carried over between collects (`SaveData.farmCarry`), so nothing is lost to rounding.

## Storage and collecting

- The farm stores **4 h + 1 h per level above 1** of production (`storageHoursBase`, `storageHoursPerLevel`).
  When it is full it stops; the town badge shows the fill and FULL!.
- COLLECT pays everything stored and restarts the clock (`SaveData.farmLastCollect`).
- **Upgrade** costs fragments: `10 × 2^(L − 1)` (level 1 → 2: 10, 5 → 6: 160, 10 → 11: 5,120), up to level **50**.
  Upgrading collects first.

## Fragments

Fragments come from the farm itself and from **every floor win**: `2 + 0.1 × LOC`, rounded (`fragmentsPerWinBase`,
`fragmentsPerWinPerLoc`). They are spent on farm upgrades and on the farm buffs.

## Farm buffs

Bought at the Wizard's Hut with gold **and** fragments ([buffs.md](buffs.md#farm-gold--fragments)):

| Buff | Effect |
|---|---|
| Farmer | +15% fragments from the farm |
| Lazy | +10% storage |
| Hardwork | Farm time runs 10% faster (production and the storage filling) |
| Reserve | On collect, 15% of the collected time stays in the storage |
| Bargain | −20% fragments per upgrade |

## Tuning

Every number above is in `farm.json`; Test Mode › **FARM SETTINGS** (`UI/FarmConfigPanel.cs`) edits it with a
preview table (and has +1,000 fragments / +4 h / level 1 buttons for testing). The code defaults in `FarmConfig.cs`
differ (storage +0.5 h per level, a rarity every 4 levels over 4 levels, max level 30); the JSON wins.
