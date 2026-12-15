# Campaign

**Source of truth:** `Assets/Data/campaign.csv`, `Assets/Editor/CampaignGenerator.cs`,
`Assets/Scripts/Data/CardDatabase.cs`, `Assets/Scripts/Data/PlayerProfile.cs` (campaign progress)

## Structure

| | |
|---|---|
| Locations (LOC) | **100**, each themed on one anime (82 different anime in total) |
| Floors | **2,358** in total, 12–36 per location (average 23.6) |
| Enemy per floor | One anime character, as a `Card` asset in `Assets/Campaign/LOC n/Floor k.asset` |
| Where | **The Spire** in town: one tower floor per LOC; a floor opens the location map ([town](town-and-open-world.md#the-spire)) |

### Floor codes

The sheet's `FLOOR` column is **letter + tier**: `A1, B1, C1 … A2, B2 … A3 …`. The letter is the character and
the number is its tier. Floors are ordered by **tier first, then letter**, so a location has you fight each
character at tier 1, then all of them again at tier 2, then at tier 3. A higher tier means a higher rarity.
LOC 1, for example:

| Floors 1–6 | Floors 7–12 | Floors 13–18 |
|---|---|---|
| A1–F1: Common | A2–F2: Uncommon | A3–F3: Rare |

A character keeps the same talent at every tier.

## Unlock rules

From `PlayerProfile.cs:1071-1114`:

- LOC 1 is open from the start. **LOC n+1 unlocks when every floor of LOC n is cleared.**
- Inside a location, floors unlock one at a time: you can fight any cleared floor or the next uncleared one.
- Clearing a location for the first time **refills stamina to max**.
- Cleared floors can be fought again for gold and drops. This is how you farm.

## Difficulty curve

### Enemy rarity by location band

Counted from `campaign.csv`:

| LOC | Rarities (tier 1 / 2 / 3) |
|---|---|
| 1–10 | Common / Uncommon / Rare |
| 11–20 | Uncommon / Rare / Super Rare |
| 21–30 | Rare / Super Rare / Ultra Rare |
| 31–40 | Super Rare / Ultra Rare / Epic |
| 41–50 | Ultra Rare / Epic / Legendary |
| 51–60 | Epic / Legendary / Mythic |
| 61–70 | Legendary / Mythic / God |
| 71–80 | Mythic / God / God |
| 81–100 | God / God / God |

An enemy's rarity sets its **talent power** (+0% … +20%), its **card drop chance**, and whether it can drop a
God Orb (God enemies only). It does **not** set its stats.

### Enemy power

The sheet's `POWER` column (HP + ATK + DEF + SPD) is **90 + 10 × LOC**: 100 at LOC 1, 590 at LOC 50, 1,090 at
LOC 100. Each tier inside a location adds about +1 to +3 per stat. Enemy stats are used unchanged up to LOC 79
(`GameRules.EnemyStatScale = 1`, user decision); from **LOC 80** they get **+10%** HP, ATK, DEF and SPD
(`GameRules.LateLocBuff`, December 2026, because the new stat rolls made player cards much stronger). With it,
LOC 80 is 979 and LOC 100 is 1,199. The POWER shown on the map includes the buff.

### Player power against enemy power

Comparing stat totals only ([cards-and-rarity.md](cards-and-rarity.md#rarity-table)):

| Player card | Power | Matches enemy power at |
|---|---|---|
| Common, roll 0 | 400 | LOC 31 |
| Ultra Rare, roll 0 | 480 | LOC 39 |
| Legendary, roll 0 | 520 | LOC 43 |
| God, roll 0 | 560 | LOC 47 |
| God, perfect rolls (+50 on all four) | 840 | LOC 75 |
| God, perfect rolls, +20% God Orbs | 1,008 | LOC 82 (after the LOC 80 buff) |

Perfect rolls are rare: rolls follow a bell curve, and at God only about 0.4% of stat rolls are +40 or better
([cards-and-rarity.md](cards-and-rarity.md#stat-formula-gamerulescs28)).

**Balance observation:** a fresh Common card has four times LOC 1's enemy power, so the opening is very easy. Past
about **LOC 82** (LOC 75 without God Orbs), every enemy has a higher stat total than the best possible player card. Winning there depends on element advantage, talents, and the damage formula's flat term. This
needs a check with **Simulate Balance**, or a late-LOC simulation pass. It is listed in the
[roadmap](../project/roadmap.md#open-design-questions).

## The sheet

Columns, generator behaviour and validation: [tech/data-pipeline.md](../tech/data-pipeline.md#campaign-sheet).

- The sheet has **no ELEMENT column**, so enemy elements come from a hash of the character's name
  ([elements.md](elements.md#campaign-enemies)).
- **Talents don't come from the sheet** (its TALENT column is ignored): every enemy's talent is picked from a hash
  of the character's name, God enemies get an active + a passive (`CampaignGenerator.AssignTalents`). LOC 1–40 use
  the 74 older talents; **LOC 41–100 use every enemy talent** and the generator makes sure every talent appears there
  (`EnsureEveryTalent`, Dec 2026; bridge `campaigntalents[:apply]` re-assigns only LOC 41–100). Talents added on
  13 Dec appear there after the next regeneration or a LOC Talent Randomizer run. Aura Farming is reroll-only and
  never on an enemy.
- **LOC Talent Randomizer** (13 Dec 2026, *Tools > AniGame > LOC Talent Randomizer*, bridge `loctalents`): two LOC
  numbers, e.g. 80 and 100, give every campaign enemy of LOC 80 to 100 (both included, nothing else) new random
  talents from every enemy talent, new ones included (God: an active + a passive; optionally every talent at least
  once in the range; seed 0 = a new result every time). PREVIEW only reports. The result is saved in
  `Assets/Data/loc_talent_overrides.json`, which the campaign generator and `campaigntalents` apply after their own
  assignment, so a rebuild keeps it; RESET TO DEFAULT puts a range back to the by-name talents.
- Changing the sheet changes the database's data version; saves are **kept and updated** (with a backup), and
  cleared floors carry over by LOC and floor number ([save-format.md](../tech/save-format.md#versioning-and-resets)).
