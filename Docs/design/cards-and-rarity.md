# Cards and rarity

**Source of truth:** `Assets/Scripts/Rules/GameRules.cs`, `Assets/Scripts/Card/CardStats.cs`,
`Assets/Scripts/Data/CardInstance.cs`, `Assets/Scripts/Data/PlayerProfile.cs`

## What a card is

Every card you own is **your character** (see [GDD §3](../GDD.md#3-player-character)). An owned card
(`CardInstance`) has:

| Field | Meaning |
|---|---|
| `rarity` | Common … God (tier 0–8) |
| `build.hp / atk / def / spd` | The **roll** on each stat: a small plus or minus around the base |
| `build.element` | One of the 9 [elements](elements.md) |
| `build.talent` / `talent2` | One of the 74 [talents](talents.md), stored by name; God cards have two (an active and a passive) |
| `build.name` / `picture` | The card's own name and picture (empty = your character's) |
| `godBonus` | Successful God Orbs used on it (0–20, God cards only) |
| `locked` | The player locked it, so it can't be used as fodder, dismantled or sold |
| `clone` | A frozen copy made with a Clone Orb: battles and sells only ([fusion-and-rerolls.md](fusion-and-rerolls.md#unique-cards-and-clones-dec-2026)) |

Campaign enemies are separate `Card` assets with fixed stats taken from the campaign sheet
([campaign.md](campaign.md)).

## Stats

| Stat | Player default | Notes |
|---|---|---|
| HP | from the formula, × HP multiplier | ×10 by default (`GameBalance.asset`; Test Mode can override it on one PC) |
| ATK, DEF, SPD | from the formula | SPD decides who acts first ([combat](combat.md#turn-order)) |
| Crit rate | 5% | |
| Crit damage | 135% | |
| Evasion | rating 5 (4.8%) | A rating with diminishing returns: chance = 75% × (1 − e^(−rating / 75)); 20 → 17.6%, 100 → 55%, never above 75% |
| Mana | 0 / 100 | Active talents fire when the bar is full |

Player defaults are set in `Assets/Scripts/Card/CardRuntime.cs` (`ForBuild`). Enemies use the sheet's crit and
evasion values, falling back to the same defaults.

### Stat formula (`GameRules.cs:28`)

```
stat = round( (100 + roll) × (1 + 0.05 × tier) × (1 + 0.01 × godBonus) )
HP   = stat(hp roll) × 10
Power = HP/10 + ATK + DEF + SPD
```

- Base stat: **100** for every card (user decision, `GameRules.cs:13`).
- Rarity multiplier: **+5% per tier**, additive, capped at +40% for God (`GameRules.cs:18`).
- Roll range: **±(10 + 5 × tier)** per stat: Common ±10, Uncommon ±15 … God ±50 (`GameRules.MaxDeviation`, Dec 2026;
  was ±(5 + 2 × tier)). New cards roll each stat on a **bell curve** inside that range: the average of three uniform
  rolls (`GameRules.BellRoll`, used by `PlayerProfile.RandomRoll` and the simulators). Most rolls land near 0; at God
  about 7.7% of rolls are +25 or better and only 0.4% are +40 or better (bridge `uniquetest` measures it).

## Rarity table

All values are derived from the formulas above. "Stat range" is one stat from the worst roll to the best,
before God Orbs. "Power" is the sum of all four stats.

| Tier | Rarity | Short | Multiplier | Roll | Stat range | Power at roll 0 | Power range | Talent power | Floor drop chance |
|---|---|---|---|---|---|---|---|---|---|
| 0 | Common | C | ×1.00 | ±10 | 90–110 | 400 | 360–440 | +0% | 12% |
| 1 | Uncommon | UC | ×1.05 | ±15 | 89–121 | 420 | 356–484 | +2.5% | 10% |
| 2 | Rare | R | ×1.10 | ±20 | 88–132 | 440 | 352–528 | +5% | 8% |
| 3 | Super Rare | SR | ×1.15 | ±25 | 86–144 | 460 | 344–576 | +7.5% | 6% |
| 4 | Ultra Rare | UR | ×1.20 | ±30 | 84–156 | 480 | 336–624 | +10% | 4% |
| 5 | Epic | EP | ×1.25 | ±35 | 81–169 | 500 | 324–676 | +12.5% | 2% |
| 6 | Legendary | LG | ×1.30 | ±40 | 78–182 | 520 | 312–728 | +15% | 1% |
| 7 | Mythic | MY | ×1.35 | ±45 | 74–196 | 540 | 296–784 | +17.5% | 1% |
| 8 | God | GOD | ×1.40 | ±50 | 70–210 | 560 | 280–840 | +20% | never |

- **Talent power** is `1 + 0.20 × tier / 8` (`GameRules.cs:33`). Every number a talent uses is multiplied by it
  ([talents.md](talents.md#rarity-scaling)).
- **Floor drop chance** is the chance to win a card from a floor enemy of that rarity: 12% − 2% per tier, at
  least 1%, and never for God (`GameRules.cs:51`). See [economy](economy-and-stamina.md#battle-rewards).
- With 20 God Orbs, a perfect God card reaches 252 per stat (was 203), for a power of **1008**. Bosses and the
  Hidden Location scale with this `MaxStat`, so they grew about 24% with it; campaign floors from LOC 80 get +10%.
- A Mythic card can be fused into God only after you buy the **New Generation** buff ([buffs.md](buffs.md)).

### Rarity colours (UI)

From `CardStats.RarityColor`: Common grey, Uncommon green, Rare blue, Super Rare purple, Ultra Rare orange,
Epic pink-red, Legendary gold, Mythic cyan, God pale gold with an animated rainbow frame.

## Build slots

From doc section 10 and `GameRules.cs:66-68`.

| Slot | Unlock cost |
|---|---|
| 1 | Free |
| 2 | 300 diamonds |
| 3 | 600 diamonds |

- **One card = one build, in one slot at most** (December 2026). A slot holds a card; its build *is* the card's
  build (`BuildSlot.build` is re-linked to `card.build` on load). **PUT IN S#** moves the card there (if it was
  the MAIN card, MAIN moves with it).
- Rerolls create a preview that becomes the card's build only when you **KEEP** it (or **KEEP > S#**, which also
  puts the card in that slot). To keep a build and still try others, **CLONE** the card first
  ([fusion-and-rerolls.md](fusion-and-rerolls.md#unique-cards-and-clones-dec-2026)).
- You choose the slot on the Location Map before each fight; in 1v1 only that slot's card fights
  ([known issue](../project/roadmap.md#known-issues)). In 3v3 (Hidden Location, bosses, team travellers) all 3 slots
  are the team, so every slot must be unlocked and filled.
- A card in a slot (and every clone) is **protected**: never fodder, never exchanged, never auto-merged away
  (`PlayerProfile.IsProtected`).
- The **Berserker** buff makes slots 10% cheaper.

## Starting state

From `GameRules.cs:89-90` and `PlayerProfile.NewGame`:

- 3,000 gold, 2 Fusion Orbs, 150 stamina, 0 diamonds.
- One Common card with a random build, in slot 1.
