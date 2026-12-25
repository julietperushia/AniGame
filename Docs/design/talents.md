# Talents

**Source of truth:** the talent ScriptableObjects in `Assets/Scriptable Objects/Talent/Active|Passive/` (every
number is a field there) and their classes in `Assets/Scripts/Talents/Active|Passive/*.cs` (base class
`Assets/Scripts/Card/Talent.cs`). A spreadsheet of the same list, with every field value, is in
[`Docs/talents.csv`](../talents.csv).

There are **150 talents: 66 active and 84 passive** (the assets on 2026-12-25).
Jackpot, Damaged Shield and Sword & Shield were added on 13 Dec; Aura Farming, Final Countdown, Backfire and Mecha Suit
later the same day; on 15 Dec the seven weathers, Elemental Fury, Ironclad, Tax Collector, Investment, Echo of Pain,
Time Dilation, Mother of Nature and Thief, and Prism Shift became permanent (it also converts both teams in 3v3).
Later on 15 Dec came the **talent series** (below): Elemental Reaction; Werewolf, Moon Priestess and Moonblade (Lunar
Phase); Pawn, Rook, Bishop and King (Chess Piece); Requiem and Perfect Rhythm (Song & Chorus). Four talents were
renamed and joined a series: **Thief → Knight**, **Sleep → Lullaby**, **Dexterity Drive → Song of Swiftness**,
**Soul Link → Death's Elegy** (old names in saves and configs still load: `CardDatabase.FindTalent`).
On 16 Dec came the **Yin & Yang** series (Sun's Grace, Shadow's Grip, Equilibrium, Taiji) and **Combo** (an active with a
hidden passive, explained by its underlined keyword).
Every talent can appear at every rarity. A card has one talent; **God** cards have two (an active and a passive).
Gamble and Mimic can add more during a battle.

## How talents work

| Kind | Fires when | Hooks |
|---|---|---|
| **Active** | At the start of the card's turn, when it has enough Mana: in 1v1 the cost is `max(manaCost, max Mana)`, a full bar (Celestial Blessing only needs its own cost). The card still makes its normal attack afterwards. Silenced cards (Restricted Instinct) can't cast. A card with several actives takes turns between them and skips one that can't be cast any more (Soul Swap after its use). In 3v3 the team pays exactly `manaCost` from its shared pool (`TeamCost`). Jackpot fires at its own cost (50) in 1v1; Damaged Shield costs 1 per barrier point while the barrier is under 100 | `Activate`, `CanActivate` |
| **Passive** | Automatically on its hook | `OnBattleStart`, `OnTurnStart`, `OnBeforeAttack`, `OnAfterAttack`, `OnTakeDamage`, `OnHitTaken`, `OnAnyAttack`, `OnEnemySkill`, `OnEvade`, `OnAttackMissed`, `OnLearnedInBattle`, `OnOwnSkill` (after your own cast: Spell Echo, Mana Conduit), `OnEnemyWhiff` (enemy skipped / missed / was evaded: Opportunist) |

- **Descriptions are generated from the numbers** (`DefaultDescription`, `autoDescription` on the asset). Change a
  number in the Inspector and the text follows; *Tools > AniGame > Sync Talent Descriptions* refreshes all of them.
  No talent has custom text (Chaotic's was switched back to automatic on 11 Dec).
- **Scope words (13 Dec 2026):** descriptions are short and say in capitals who a talent affects: **THIS CARD /
  YOU / YOUR** = only the talent's own card, **ALLIES / YOUR TEAM** = the whole team, **TEAMMATES** = the other two
  cards (1v1: all of them are the card itself). Actives affect their own card; passives the whole team, with a few
  exceptions. The full 3v3 rules: [hidden-location-and-boss.md](hidden-location-and-boss.md#how-a-3v3-battle-works).
- **Reroll-only (13 Dec 2026):** Aura Farming (`Talent.RerollOnly`) only comes from a Talent reroll
  (`CardDatabase.RandomTalent(forReroll: true)`): never from packs, the first card, card drops, enemies, Gamble or the
  simulators' random cards (`Talent.InRandomPools`, `TeamSimulator.RandomPool`, `CampaignGenerator.TalentPool`).
  Its reward bonus is applied by `PlayerProfile.AuraRewards` (gold, diamonds, fragments, orbs; Boss gates through the
  reward multiplier) and its 1% instant win only in campaign LOC battles (`BattleEngine.CampaignFloor`).
- **Mana cost** is only written where it isn't the usual full bar: Soul Swap (225), Jackpot (50) and Damaged Shield
  (`ActiveTalent.ShowManaCost` / `ManaCostText`).
- **Stat rules** run after every talent call (`BattleEngine.Guarded`): Purify immunity and Gigantify resist block
  stat drops from the enemy, Chaotic reverses every change, Blackhole swallows the enemy's gains (30% of them go
  to the Blackhole card) and halves its owner's, Doppelganger copies 30% of the enemy's gains.
- **Per-battle state never lives in talent fields** (the assets are shared): use `CardRuntime.Get/SetTalentState`.

### Rarity scaling

Talent power is `1 + 0.20 × tier / 8`: **×1.00 at Common up to ×1.20 at God**. Numbers that scale are written
"5% (Max 6%)": the first value is the Common value, Max is the God value. Numbers without a Max are fixed.
The Library shows this "(Max …)" text; a card in the Collection or in battle shows its own value for its rarity.

## Talent series (15 Dec 2026)

A series is a group of talents that share one battle mechanic. Every talent of a series starts its description with
the series line, "THIS CARD is in **LUNAR PHASE** series.", where the series name is **bold, in the series' colour and
hoverable**: resting the pointer on it (Library, Collection, battle talent sheets, talent tooltips) opens a second
tooltip with the series' full rules and its talents (`Talent.SeriesTag`, `SeriesInfo.Detail`, `UI/SeriesLinkHover.cs`;
a talent tooltip that names a series stays open while the pointer moves into it). The Library has a **SERIES** page:
each series with its full rules and every talent in it (`LibraryScreen`). Numbers marked
`[SeriesShared]` are the same on every talent of the series: **edit one in the Inspector and the others follow**
(`TalentSeriesSync.Push` in `Editor/TalentEditor.cs`; the Inspector lists the series and its shared numbers, and
`talentsync` reports a series whose shared numbers disagree). Today only the weathers have shared numbers
(`damage1v1`, `damagePerCard3v3`, `perStack`). The rules live in `Assets/Scripts/Talents/Series/TalentSeriesRules.cs`.

| Series | Talents | Shared mechanic |
|---|---|---|
| **Weather Forecast** | Weatherstorm, Sandstorm, Heatwave, Tsunami, Deforestation, Solar Eclipse, Lunar Eclipse | 1 Weather Forecast stack per weather card in the battle; every weather hits both sides each round |
| **Lunar Phase** | Werewolf (A), Blood Pact (A), Moon Priestess, Moonblade | One moon per battle: NEW MOON → CRESCENT → FULL MOON → CRESCENT → NEW MOON, starting at NEW MOON. It moves one step every time a Lunar Phase card, a Dark card or a Light card attacks (normal attacks, Haste, counters; not skill hits). Every talent of both sides hears the change (`Talent.OnMoonPhase`), even on another card's turn. A Lunar Phase talent makes its card **Dark** for good (a weather card keeps its weather's element) and element disadvantage can't hurt it, weather included (`LunarCycle.MakeDark`) |
| **Chess Piece** | Pawn, Knight, Rook (A), Bishop (A), King (A) | If YOUR TEAM has a King and a Queen (a Pawn promotes at the start of its 7th own turn), YOUR King gains the 3 Chess Piece talents permanently (Castling). The King's pieces use the Rook, Bishop and Knight talents' numbers; in 1v1 it also has a 10% (Max 12%) chance to castle on each cast |
| **Yin & Yang** | Sun's Grace, Shadow's Grip, Equilibrium, Taiji (A) | One Balance meter for the whole battle, from **YIN** −5 to **YANG** +5 (0 at the start). Every landed normal attack of a Light card pushes it 1 toward YANG, of a Dark card 1 toward YIN (`BattleEngine.Balance`, `YinYang`). A Yin & Yang talent's card always counts as its talent's element (Sun's Grace LIGHT, Shadow's Grip DARK, Equilibrium and Taiji NEUTRAL) and element disadvantage can't hurt it, weather included (`SeriesElement.Lock`; a card already fixed by a weather or another series keeps its element). The battle shows the meter (black YIN left, white YANG right, value above); the words YIN and YANG are highlighted everywhere (`Talent.YinWord / YangWord`) |
| **Song & Chorus** | Song of Swiftness (A), Lullaby (A), Harmony, Requiem (A), Death's Elegy (A), Perfect Rhythm | Each side has a **Song**: a bar of Notes with no limit. The talents add Notes on their events and consume them to grow their effect (`Song.Gain / Consume / Pay`) |
| **Four Symbols** | Azure Dragon, White Tiger, Vermilion Bird, Black Tortoise | Each guardian awakens once, when its condition is met, and keeps its buff for the rest of the battle (`FourSymbols`). Its card always counts as the guardian's element (Azure Dragon TREE, White Tiger LIGHTNING, Vermilion Bird FIRE, Black Tortoise WATER) and element disadvantage can't hurt it (`SeriesElement.Lock`; a card already fixed by a weather or another series keeps its element). Battle chips show how close each guardian is to awakening |
| **Solar System** | Sun Core, Mercury, Venus (A), Earth (A), Mars (A), Jupiter (A), Saturn (A), Comet (A) | Every planet orbits at its own speed (`SolarSystem.TickRound` at each round start; round 1 is the first). On an orbit an active planet is cast for free, no Mana (`BattleEngine.OrbitFire`); a passive one fires (`IOrbitTalent.OnOrbit`). 2+ planets of a side completing an orbit in the same round = **Planetary Alignment**: their effects that round are 50% stronger (power x1.5) and ALLIES get +5% ATK, DEF and SPD for that round (Sun Core: +8%). The Sun Core and the Comet have no orbit and never count. Every card with a planet shows an orbit badge at its bottom left (turns to align, or to its next orbit; hover: "N more turns to align" and every orbit) |
| **Alchemy** | Metalloids, Minerals, Pigments, Philosopher's Stone (A) | YOUR TEAM carries a pouch of up to 3 ingredients (`Alchemy`, `CardRuntime.pouch`). Metalloids come when ALLIES are hit by a skill (one per cast, `BattleEngine.CastId`) or a crit; Minerals 30% per normal attack taken; Pigments 30% per normal attack of ALLIES (x2 for the Pigments card's own). At 3 they brew at once, for free: 3 same = that potion at its 3-ingredient value; 2 + 1 = the main potion at its 2-ingredient value AND the odd one at its 1-ingredient value; 3 different = ELIXIR (heal 15% max HP, `[SeriesShared] elixirHeal`, + every debuff removed). Potions: Metalloids barrier 3/6/12%, Minerals next normal attack +10/20/40% and 0/1/2 Burn (Blaze's Burn numbers), Pigments 1/2/4 attacks at once at 30% damage (on-hit effects, only 15% Pigments chance; made right after the attack or skill that brewed, `Alchemy.RunPending`). Pigments attacks and Ricochet follow-ups don't use the Minerals / Poker boosts. HUD: 3 flask slots under the card (1v1) / team (3v3) with the potion's name on a brew (`UI/SeriesTray.cs`) |
| **Poker Hand** | Dealer (A), Joker, All In (A), Card Shark | YOUR TEAM holds a hand (`PokerHand`, `CardRuntime.pokerHand`; 52-card deck, no card twice in a hand). Every normal attack of ALLIES that lands deals a card; at 5 the hand is played: HIGH CARD 1.5, ONE PAIR 2, TWO PAIR 3, THREE 4, STRAIGHT 5, FLUSH 6, FULL HOUSE 7, FOUR 8, STRAIGHT FLUSH 9, ROYAL FLUSH 10, FIVE OF A KIND 15 (Joker only). The next normal attack of a Poker Hand card that lands deals x(1 + 50% x Score) (`[SeriesShared] bonusPerScore`; Four of a Kind: 1000 -> 5000). A new hand while a bonus waits keeps the bigger one. HUD: 5 mini cards, the waiting bonus and the hand's name when played |

**Keywords (16 Dec):** a word like **Combo Mark** is coloured and underlined in descriptions (`Talent.KeywordTag`);
hovering it shows the rule the description hides (`Talent.KeywordInfo`, `Combo.KeywordText`). Legacy UI Text has no
underline tag, so `SeriesLinkHover` draws thin lines under the keyword from the Text's own layout.

**Choices made on 15 Dec (shown in the series rules):** the moon starts at NEW MOON and moves on normal attacks, Haste
and counters (missed ones too), not on skill hits; a missed Werewolf attack keeps its Blood stack; Song of Swiftness
and Requiem add +1% of SPD / ATK per Note; Lullaby's damage cut is 5 points smaller per Note; Neutral and Non-Neutral
cards leave no element mark.

**1v1 / 3v3 text:** talents that work differently (Harmony, Perfect Rhythm, Bishop, King, Knight) write
"3v3: … 1v1: …" in the Library; in battle the card's tooltip shows only the part for that battle
(`Talent.ByMode`, `Talent.DescriptionFor(power, team)`).

Elemental Reaction (passive, no series): ALLIES' normal attacks leave an element mark on the enemy (the attacker's
element; Neutral and Non-Neutral cards leave none). A new mark that replaces a different one reacts: true damage of
4% (Max 4.8%) of the enemy's max HP, and ALLIES heal 50% of it. THIS CARD always leaves a random mark (Fire, Water,
Tree, Lightning, Rock, Light, Dark) different from the one there, so its hits react every time after the first.

## Rules that affect every battle

- **Healing fatigue:** after round 10, all healing received (heals, lifesteal, Regeneration…) drops by 5% more
  every round: −5% in round 11, −50% in round 20, no healing from round 30. Set in `GameBalance.asset`
  (`healingFatigueAfterRound`, `healingFatiguePerRound`).
- **Enrage:** from round 20 (× HP multiplier / 10) both fighters gain +10% of base ATK every round.
- **Barriers** (Burst Barrier, Guts, Mana Conduit) absorb damage first; whatever they can't hold goes straight on to
  the HP, then a broken Burst Barrier explodes. Shatter Shield's hits count double against barriers.
- **3v3 (Dec 2026):** in team-vs-team fights, skill / true damage from a team and its own actives' healing are
  ×0.40 (`teamSkillScale`); what an active gives that only matters while attacking (Precision's crit, Blood Pact's
  lifesteal, Charge Strike's charge, True Sight's crit bonus) stays on the card that cast it.
  See [hidden-location-and-boss.md](hidden-location-and-boss.md#how-a-3v3-battle-works).
- **Numbers the balancer never changes** carry `[BalancerFixed]` in the class (Flurry's 3 hits and 35% Mana per
  hit, the coins' d20 / jackpot / refund, Overcharge's 5-Mana step and 3 turns, Spell Echo's every 3rd cast,
  Hemorrhage's 4 stacks, Hypnotize's 1 stack per cast).

## Active talents (66)

| Talent | Category | Effect (base value, **Max** = God) | Mana |
|---|---|---|---|
| **All In** | Attack | THIS CARD is in POKER HAND series. Play YOUR TEAM's hand now, even with fewer than 5 cards. It counts as at least ONE PAIR. | 100 |
| **Assassinate** | Attack | THIS CARD strikes once for 81.88% (Max 98.26%) of a normal attack: always a critical hit, can't be evaded. Then it deals true damage equal to 8% of the enemy's missing HP (max 25% of YOUR TEAM's max HP). Replaces THIS CARD's normal attack. | 100 |
| **Balancing Strike** | Attack | Deal true damage equal to 15% (Max 18%) of YOUR TEAM's max HP if its HP% is lower than the enemy's, otherwise 5% (Max 6%). | 100 |
| **Berserk Strike** | Attack | Deal 10% (Max 12%) of YOUR ATK as elemental damage, +50% at half HP up to +100% near 0 HP. | 100 |
| **Charge Strike** | Attack | THIS CARD skips its attack to charge: its next normal attack deals 3x damage and can't be evaded, and ALLIES take 20% less damage until it lands. | 100 |
| **Combo** | Attack | Deal damage equal to 5% (Max 6%) of ATK, +3% for each Combo Mark the ENEMIES have, then remove them. | 100 |
| **Comet** | Attack | THIS CARD is in SOLAR SYSTEM series. No orbit. A shockwave knocks every planet of the ENEMIES back by 1 round, dealing damage equal to 8% (Max 9.6%) of ATK, +5% (Max 6%) for each planet it hits. | 100 |
| **Double Edged Strike** | Attack | Deal 20% (Max 24%) of YOUR ATK as elemental damage. ALLIES take 1/4 of it as recoil. | 100 |
| **Echo of Pain** | Attack | Deal true damage equal to 50% (Max 60%) of all the damage ALLIES took over the last 2 rounds. | 100 |
| **Elemental Strike** | Attack | Deal 16.5% (Max 19.8%) of YOUR ATK as elemental damage. | 100 |
| **Final Gambit** | Attack | Sacrifice 25% of ALLIES' current HP (never below 1 HP, ignores barriers), then deal true damage equal to 1.6x (Max 1.92x) the HP lost (2.4x (Max 2.88x) in 3v3 against a team). | 100 |
| **Flurry** | Attack | THIS CARD strikes 3 times for 35% (Max 42%) of a normal attack each. Every hit can crit or be evaded, and a hit that lands has 40% (Max 48%) chance to also do one at random: Break (the enemy loses 2% of its base DEF for good), Armor Rend (+0.5% of its max HP as true damage) or Healing Sprout (ALLIES heal 1% of max HP). Each hit gives ALLIES 35% of a normal turn's Mana. | 100 |
| **Mars** | Attack | THIS CARD is in SOLAR SYSTEM series. Orbit: 4 rounds. THIS CARD gains 39% (Max 47%) ATK and 26% (Max 31%) crit rate for 1 round. Every time THIS CARD lands a critical hit, Mars's orbit speeds up by 1 round. | 100 |
| **Overcharge** | Attack | Drain ALLIES' remaining Mana. Every 5 Mana spent (cost included) gives THIS CARD +1% ATK and SPD for 3 turns (max +45%), then deal 5% (Max 6%) of YOUR ATK +0.06% per extra Mana as skill damage. A Spell Echo copy is free and gives its share of the last bonus. | 100 |
| **Requiem** | Attack | THIS CARD is in SONG & CHORUS series. Mark the enemy with Requiem for 3 turns: whenever it takes damage, it takes extra elemental damage equal to 5% (Max 6%) of THIS CARD's ATK. Consumes all Notes: +1% of ATK for each. Whenever an ALLY takes damage, 50% chance to add 1 Note to the Song. | 100 |
| **Song of Swiftness** | Attack | THIS CARD is in SONG & CHORUS series. Raise THIS CARD's SPD by 8% (Max 10%) for the rest of the battle, then deal elemental damage equal to 8% (Max 9.6%) of its SPD, +1% of its SPD for each Note consumed. When any card slower than THIS CARD makes a normal attack, 30% chance to add 1 Note to the Song. | 100 |
| **Taiji** | Attack | THIS CARD is in YIN & YANG series. THIS CARD always counts as a NEUTRAL card. Flip the meter to the other side (YIN ↔ YANG), then deal damage equal to 10% (Max 12%) of ATK, +2% for each point converted (-3 to +3 = 6 points). | 100 |
| **Vengeance ATK** | Attack | Deal true damage equal to 15% (Max 18%) of the enemy's ATK. | 100 |
| **Vengeance DEF** | Attack | Deal true damage equal to 15% (Max 18%) of the enemy's DEF. | 100 |
| **Werewolf** | Attack | THIS CARD is in LUNAR PHASE series. Gain 1 Blood stack. When FULL MOON comes (even on another card's turn), every Blood stack turns into one empowered attack: THIS CARD's next attacks (one per stack) deal +60% (Max 72%) damage and heal ALLIES 60% of the damage dealt. A missed attack keeps its stack. | 100 |
| **Burst Barrier** | Defense | ALLIES raise a barrier of 6% (Max 7.2%) of max HP for 2 turns. If it breaks, it explodes for true damage equal to 10% (Max 12%) of YOUR ATK. While it is up, ALLIES' Mana Regeneration is cut by 90%. Recasting refreshes it and keeps the bigger barrier. | 100 |
| **Damaged Shield** | Defense | Without a barrier: sacrifice 25% of ALLIES' current HP and gain a barrier of 130% (Max 156%) of it. With a barrier: remove it, heal ALLIES 100% of it and deal 30% (Max 36%) of it to the enemy as true damage. | 100 |
| **Endurance** | Defense | For 3 turns, ALLIES take 40% less damage from normal attacks, and 35% (Max 42%) of the blocked damage is reflected as true damage. | 100 |
| **Evasion** | Defense | YOU gain +17 (Max 20) evasion rating. Stacks. Evade chance: rating 25 = 21.3%, 50 = 36.5%, 100 = 55.2% (max 75%). | 100 |
| **Mirror Coat** | Defense | For 3 turns, skill and true damage ALLIES take (not Burn, Poison or Bleed) is cut by 35% (Max 42%), and 65% (Max 78%) of the blocked damage is reflected as true damage. | 100 |
| **Rook** | Defense | THIS CARD is in CHESS PIECE series. Decrease THIS CARD's SPD by 12% of its current SPD, and give it 1 (Max 1.2) ATK and DEF for each SPD point lost. While THIS CARD is the slowest card in the battle, ALLIES take 8% (Max 9.6%) less damage. | 100 |
| **Saturn** | Defense | THIS CARD is in SOLAR SYSTEM series. Orbit: 6 rounds. ALLIES get 2 rings: each takes 28% (Max 33.6%) of one normal attack, then fades. Each fading ring has a 30% chance to speed Saturn's orbit up by 1 round. | 100 |
| **Venus** | Defense | THIS CARD is in SOLAR SYSTEM series. Orbit: 2 rounds. ALLIES get a Cloud barrier of 3% (Max 3.6%) of max HP. When the barrier breaks, 40% (Max 48%) chance that the ENEMIES get 1 Burn stack. Recasting refreshes it and keeps the bigger barrier. | 100 |
| **Blood Pact** | Healing | THIS CARD is in LUNAR PHASE series. Sacrifice 25% of ALLIES' current HP: THIS CARD gains +25% (Max 30%) ATK and +30% (Max 36%) Lifesteal for 3 turns. FULL MOON: no HP is sacrificed. CRESCENT MOON: the buff lasts 1 more turn. While the buff is on, ALLIES' Mana Regeneration is cut by 30% and Blood Pact can't be cast. | 100 |
| **Death's Elegy** | Healing | THIS CARD is in SONG & CHORUS series. Link ALLIES' Music with the enemy for 3 turns: 50% (Max 60%) of the healing ALLIES receive hits the enemy as true damage, and 30% of the damage ALLIES take from its attacks and skills is passed on to it. Each time the enemy heals, the link consumes 3 Notes, and breaks if there aren't enough. When the ENEMIES take damage from the Music, 50% chance to add 1 Note to the Song. | 100 |
| **Earth** | Healing | THIS CARD is in SOLAR SYSTEM series. Orbit: 3 rounds. Heal 5% (Max 6%) of max HP, and THIS CARD gains 2% (Max 2.4%) DEF for the rest of the battle. | 100 |
| **Jupiter** | Healing | THIS CARD is in SOLAR SYSTEM series. Orbit: 5 rounds. Heal 2% (Max 2.4%) of missing HP, and Jupiter's gravity cuts the ENEMIES' SPD by 5% (Max 6%) for the rest of the battle. | 100 |
| **Regeneration** | Healing | Heal ALLIES 5% (Max 6%) of max HP and give them a Regeneration stack: each of their turns heals 5% (Max 6%) of max HP per stack (max 3 stacks = 15% (Max 18%)). Each tick can fail (10%, +10% per extra stack, max 30%); a failed tick heals nothing and loses a stack. | 100 |
| **Amplifier ATK** | Stat Boost | Permanently raise THIS CARD's ATK by 20% (Max 24%), +5% for every other Amplifier (ATK or DEF) in YOUR TEAM. Stacks. | 100 |
| **Amplifier DEF** | Stat Boost | Permanently raise THIS CARD's DEF by 20% (Max 24%), +5% for every other Amplifier (ATK or DEF) in YOUR TEAM. Stacks. | 100 |
| **Investment** | Stat Boost | Invest 15% of ALLIES' current HP, ATK, DEF and SPD. After 3 turns ALLIES get it all back 2x (Max 2.4x) (the HP as +max HP and a heal). If YOUR TEAM falls first, the investment is lost. | 100 |
| **Lucky Coin** | Stat Boost | Roll a 20-sided dice: a random stat of THIS CARD (ATK, DEF, SPD or max HP) rises by the roll x 1.23% (Max 1.48%) of its base. 18+: two stats rise. 3 or less: ALLIES get +50 Mana. | 100 |
| **Precision** | Stat Boost | THIS CARD gains +20% (Max 24%) crit rate (max 100%) and +25% (Max 30%) crit damage. Stacks. Its critical hits can't be evaded. | 100 |
| **Trick Room ATK** | Stat Boost | If the enemy's ATK is higher than ALLIES', take 80% (Max 96%) of the difference: ALLIES gain that much ATK and the enemy loses it. | 100 |
| **Trick Room DEF** | Stat Boost | If the enemy's DEF is higher than ALLIES', take 80% (Max 96%) of the difference: ALLIES gain that much DEF and the enemy loses it. | 100 |
| **True Sight** | Stat Boost | The enemy card with the highest evasion loses 40% (Max 48%) of its evasion rating, and YOU gain 70% of it. All enemies are marked for 2 turns: THIS CARD's attacks and skills can't be evaded by them, and its normal attacks get +30% (Max 36%) crit rate against them. | 100 |
| **Bishop** | Debuff | THIS CARD is in CHESS PIECE series. 3v3: The ENEMIES' fastest card loses 8% (Max 9.6%) of its current ATK and DEF, and ALLIES' slowest card gains them. 1v1: The enemy loses 8% (Max 9.6%) of its current ATK and DEF, and THIS CARD gains them. | 100 |
| **Blaze** | Debuff | Inflict a Burn stack (max 5): each turn the enemy takes true damage equal to 3% (Max 3.6%) of its max HP per stack, and its healing is cut by 80%. Each tick can miss (12%, +7% per extra stack, max 40%); a miss removes every stack. | 100 |
| **Blind** | Debuff | Blind the enemy for 2 turns: its normal attacks have a 50% chance to miss and its skill hits a 25% chance to deal 50% less damage. Every miss or evade costs it 15 Mana, gives ALLIES 10 Mana and deals true damage equal to 4% of YOUR ATK. | 100 |
| **Breaker ATK** | Debuff | Lower the enemy's ATK by 18% (Max 22%) of its base ATK. Stacks. | 100 |
| **Breaker DEF** | Debuff | Lower the enemy's DEF by 14% (Max 17%) of its base DEF. Stacks. | 100 |
| **Frostbite** | Debuff | Lower the enemy's SPD by 15% (Max 18%) of its base SPD (stacks 3 times), then try to Freeze it: 30% (Max 36%) chance, rising as its SPD drops, up to 70% at 35% SPD. A frozen enemy skips its next turn and can't evade. | 100 |
| **Hemorrhage** | Debuff | Give the enemy 4 Bleed stacks (max 8). Each normal attack it makes opens one: true damage equal to 3.13% (Max 3.76%) of its max HP. | 100 |
| **Hex** | Debuff | Swap the enemy's ATK and DEF for good (only another Hex swaps them back). THIS CARD then gains the difference for good: as ATK if the enemy's ATK is higher, otherwise as DEF. | 100 |
| **Hypnotize** | Debuff | Drain 15 Mana from the enemy and add a Hypnotize stack: each stack gives it a 25% (Max 30%) chance to hit itself for 65% of its normal damage instead, losing one stack. | 100 |
| **Lullaby** | Debuff | THIS CARD is in SONG & CHORUS series. Put the enemy to sleep for 2 turns: it skips its turns and can't evade (attacks don't wake it). Meanwhile ALLIES' normal attacks on it deal 60% less damage and ALLIES' Mana Regeneration is cut to 80%. Consumes up to 12 Notes: each makes that damage cut 5% less. When any card skips its turn (Stun, Freeze, Sleep) or evades, add 2 Notes to the Song. | 100 |
| **Paralysis** | Debuff | 33% (Max 40%) chance to Stun the enemy: it skips its next turn and loses 10% of its base DEF for good. On a fail it still loses 5% and THIS CARD's next cast has a 73% stun chance. | 100 |
| **Poison** | Debuff | Inflict a Poison stack: each turn the enemy takes 5 + 4% (Max 4.8%) of its max HP as true damage per stack. Each tick can miss (15%, +7% per extra stack); a miss removes every stack. | 100 |
| **Unlucky Coin** | Debuff | Roll a 20-sided dice: a random enemy stat (ATK, DEF, SPD or max HP) drops by the roll x 1.67% (Max 2%) of its base. 18+: two stats drop. 3 or less: ALLIES get +50 Mana. | 100 |
| **Celestial Blessing** | Control | Raise ALLIES' max Mana by 50 (up to 300, not while silenced) and Mana Regeneration by 15% (Max 18%), then heal ALLIES 0.8x (Max 0.96x) their max Mana as HP. Fires every time ALLIES have 100 Mana. | 100 |
| **Dispel** | Control | Strip every buff from the enemy (raised stats, timed buffs, crit above 5% / 135%, evasion above 5, Regeneration, Endurance, barriers, lifesteal, immunity, Momentum), then deal true damage equal to 12% (Max 14.4%) of YOUR ATK per buff removed. | 100 |
| **Mana Reaver** | Control | Steal 20% (Max 24%) of the enemy's current Mana for ALLIES and deal true damage equal to 10x the Mana stolen. | 100 |
| **Purify** | Control | Remove every debuff from ALLIES (Burn, Poison, Bleed, mark, Stun, Freeze, Sleep, Blind, Hypnotize, Silence, Mana stop, stat drops) and heal ALLIES 7.41% (Max 8.89%) of max HP +4% (Max 4.8%) per debuff removed. For 2 turns ALLIES can't get debuffs: each one blocked gives THIS CARD +5% of its base ATK for good, ALLIES +15 Mana and a heal of 3% of max HP. | 100 |
| **Restricted Instinct** | Control | Silence the enemy for 2 turns: it can't use its active talent and its max Mana drops to 100. If it has no active talent, ALLIES heal 6% (Max 7.2%) of max HP per passive talent it has when the Silence ends. | 100 |
| **Dealer** | Special | THIS CARD is in POKER HAND series. Draw 2 cards into YOUR TEAM's hand. With more than 5 cards, the 5 that make the best hand stay and the others are thrown away. | 100 |
| **Jackpot** | Special | Draw a card: Heart heals ALLIES 5% (Max 6%) of max HP; Diamond deals true damage equal to 5% (Max 6%) of the enemy's max HP; Spade casts a random active talent; Club gives the enemy a random debuff; Joker does all four. Each Joker halves the Joker chance. 3 Jokers win the battle (a boss takes 30% of its max HP instead). | 50 |
| **King** | Special | THIS CARD is in CHESS PIECE series. THIS CARD becomes a random piece until its next cast (each 1/3): ROOK (casts Rook at once and keeps Rook's guard), BISHOP (casts Bishop at once) or KNIGHT (gains Knight). 3v3: No random Castling. 1v1: 1% (Max 1.2%) chance to castle on each cast. If YOUR TEAM has a King and a Queen (a promoted Pawn), YOUR King castles: it gains the 3 Chess Piece talents permanently (Knight always on, and every cast casts Rook and Bishop together). | 100 |
| **Mimic** | Special | Copy one talent per cast: Nothingness first if either side has it, otherwise the active talent of a random enemy card (cast at once), otherwise a passive talent of the strongest enemy card, kept for the battle. Once Mimic has learned a passive, every cast heals ALLIES 10% (Max 12%) of max HP instead. | 100 |
| **Philosopher's Stone** | Special | THIS CARD is in ALCHEMY series. Acts on YOUR TEAM's ingredients: with 1 or none, add 2 of the same random ingredient; with 2 of the same, add a third one of it; with 2 different ones, add the missing kind (an Elixir). | 100 |
| **Prism Shift** | Special | For good, one card per cast: THIS CARD takes the element that counters the enemy cards best; once it has it, the next cast gives it to an ALLY, and once every ALLY has it, an enemy card turns into the element it beats (one per cast). Then THIS CARD strikes for 8% (Max 9.6%) of YOUR ATK as elemental damage. Against only Light and Dark cards it takes a weather's element, or a random one. Weather cards keep their element. | 100 |
| **Soul Swap** | Special | If YOUR TEAM's HP% is lower than the enemy's, swap HP% with it. Once per battle. ALLIES' Mana bar grows to 225 so THIS CARD can pay for it. | 225 |

## Passive talents (84)

| Talent | Category | Effect (base value, **Max** = God) |
|---|---|---|
| **Charge Attack** | Attack | While YOUR TEAM's HP is above 30%, ALLIES' normal attacks are stored instead of hitting (up to 4). At 4 stored, or at 30% HP or lower, the next attack releases them: +130% of all stored damage. |
| **Elemental Fury** | Attack | THIS CARD's hits with element advantage add an effect of its element. Fire: Burn of 2% (Max 2.4%) max HP. Water: the enemy's healing -80% for 2 turns. Tree: ALLIES heal 2% (Max 2.4%) of max HP. Lightning: 20% (Max 24%) chance to stun. Rock: the enemy loses 3% (Max 3.6%) of its base DEF for good. Light / Dark: Blind for 1 turn. Neutral / Non-Neutral: a random stat of THIS CARD +2% (Max 2.4%). In 3v3, ALLIES' hits with element advantage add the effect of their own element at 50% strength; when the same effect is already on, the stronger one counts (the weaker keeps working until a stronger one comes). |
| **Elemental Reaction** | Attack | ALLIES' normal attacks leave an element mark (the attacker's element; Neutral and Non-Neutral cards leave none) on the ENEMIES. When a new mark replaces a different one, it reacts: the ENEMIES take true damage equal to 3% (Max 3.6%) of their max HP and ALLIES heal 45% of the damage dealt. THIS CARD always leaves a random element mark, different from the one already there. |
| **Glass Cannon** | Attack | ALLIES start with -25% DEF and -10% max HP, but +45% (Max 54%) ATK and +20% (Max 24%) crit chance. |
| **Haste** | Attack | THIS CARD gains +15% (Max 18%) SPD. While it is faster than the enemy, each of its turns has a 20% (Max 24%) chance to attack again. |
| **Infernus** | Attack | 25% (Max 30%) of THIS CARD's normal attack damage is dealt as true damage, and ALLIES heal 75% of it. Its TEAMMATES' attacks get half of the true damage and no healing. |
| **Knight** | Attack | THIS CARD is in CHESS PIECE series. 3v3: TEAMMATES' normal attacks give the enemy a barrier of 10% of the damage dealt. THIS CARD's normal attacks ignore barriers and damage reduction, and steal the enemy's barrier for ALLIES. 1v1: THIS CARD's normal attacks ignore barriers and damage reduction, and steal the enemy's barrier. |
| **Lethal Clarity** | Attack | ALLIES gain +18% (Max 22%) crit rate and +12% (Max 14%) ATK. Every critical hit heals ALLIES 50% (Max 60%) of its damage. |
| **Minerals** | Attack | THIS CARD is in ALCHEMY series. Each time ALLIES are hit by a normal attack, YOUR TEAM has a 30% (Max 36%) chance to get 1 Minerals. Minerals Potion: the next normal attack of ALLIES that lands deals 10% (Max 12%) / 20% (Max 24%) / 40% (Max 48%) more damage and inflicts 0 / 1 / 2 Burn stacks like Blaze (brewed from 1 / 2 / 3 Minerals). |
| **Momentum** | Attack | Every normal attack that deals damage gives ALLIES a shared stack of +12% (Max 14.4%) attack damage (max 5 = +60% (Max 72%)). A miss or evade resets all stacks. At max stacks, normal attacks also heal ALLIES 20% (Max 24%) of their damage. |
| **Moonblade** | Attack | THIS CARD is in LUNAR PHASE series. During CRESCENT MOON, ENEMIES can't evade ALLIES' attacks and THIS CARD gains +15% (Max 18%) crit rate. |
| **Opportunist** | Attack | Whenever the enemy skips a turn, misses or is evaded, THIS CARD strikes at once for 60% (Max 72%) of a normal attack (can't crit or be countered) and ALLIES gain 10 Mana. |
| **Piercing Edge** | Attack | ALLIES' normal attacks ignore 20% of the enemy's DEF, and the enemy's damage reduction loses 50% of its effect against them. |
| **Pigments** | Attack | THIS CARD is in ALCHEMY series. Each normal attack of ALLIES has a 30% (Max 36%) chance to give YOUR TEAM 1 Pigments (2x the chance for THIS CARD's own attacks). Pigments Potion: ALLIES attack 1 / 2 / 4 times at once (brewed from 1 / 2 / 3 Pigments), each a normal attack for 30% (Max 36%) of its damage with every on-hit effect; these attacks give Pigments only 15% (Max 18%) of the time. |
| **Ricochet** | Attack | Whenever ANY attack misses (ALLIES' or the ENEMIES'), THIS CARD makes a follow-up attack for 30% (Max 36%) of its damage. The follow-up can't ricochet again. |
| **Shatter Shield** | Attack | THIS CARD's normal attacks and skills deal +100% (Max 120%) damage to barriers (halved for its TEAMMATES), and the enemy's Endurance reflect and Thorns can't hurt ALLIES. ALLIES heal 100% of every damage that gets blocked. |
| **Slayer** | Attack | ALLIES' normal attacks deal extra damage equal to 5% (Max 6%) of the enemy's current HP. |
| **Vanguard** | Attack | For every 5 SPD the enemy has above THIS CARD, ALLIES deal +1.5% (Max 1.8%) damage and take 1% less (max +45% / -30%). |
| **White Tiger** | Attack | THIS CARD is in FOUR SYMBOLS series. THIS CARD always counts as a LIGHTNING card, and element weaknesses can't hurt it. Awakens after ALLIES land 1 critical hit: ALLIES gain 15% (Max 18%) crit rate and 20% (Max 24%) crit damage, and 4% (Max 4.8%) ATK for good every time they land a critical hit after that. |
| **Adaptation** | Defense | Each hit on ALLIES gives a stack of the attacker's element (max 8 per element): ALLIES take 5% (Max 6%) less damage from that element per stack. Each normal attack of ALLIES has a 20% (Max 24%) chance to add a stack of a random element. |
| **Attacking Shield** | Defense | ALLIES' ATK is converted into DEF: ATK is always 0, and every ATK they gain becomes DEF. ALLIES' attacks and talents that scale with ATK use DEF instead, but deal 75% less damage. |
| **Black Tortoise** | Defense | THIS CARD is in FOUR SYMBOLS series. THIS CARD always counts as a WATER card, and element weaknesses can't hurt it. Awakens after YOU are hit by 3 normal attacks: ALLIES' DEF is 35% (Max 42%) higher for the rest of the battle (now and after every change), and the ENEMIES can't increase their DEF. |
| **Counter Stance** | Defense | ALLIES gain +12 (Max 14) evasion rating and can evade skill damage too. Every evade strikes back for 40% (Max 48%) of a normal attack (can't be countered, no Mana). |
| **Death's Dance** | Defense | 40% (Max 48%) of all damage ALLIES take is stored instead. If the stored damage reaches YOUR TEAM's current HP, it falls at once. Each evade clears 30% of it, each hit ALLIES land 10%, a critical hit another 15%. |
| **Equilibrium** | Defense | THIS CARD is in YIN & YANG series. THIS CARD always counts as a NEUTRAL card. While the meter is between -1 and +1, ALLIES take 15% (Max 18%) less damage and deal 10% (Max 12%) more damage. |
| **Final Countdown** | Defense | ALLIES take 5% (Max 6%) less damage. While it is in battle there is no enrage (no late-round ATK boost for anyone), and YOUR TEAM can only lose by being defeated: a draw counts as a win. |
| **Gigantify** | Defense | ALLIES gain +18% (Max 22%) max HP and a 60% (Max 72%) chance to shrug off each debuff. |
| **Guts** | Defense | Once per battle, ALLIES survive a knockout hit with 1 HP. Then their Burn and Poison are removed (with neither, they gain a barrier of 6% of max HP for 1 turn), and THIS CARD gains +40% (Max 48%) ATK and +39% Lifesteal for 3 turns. |
| **Ironclad** | Defense | ALLIES can't lose more than 15% of max HP to a single hit. |
| **Mecha Suit** | Defense | YOUR TEAM's HP is split into 3 parts. The first time a hit breaks into a lower part, the HP stops at the line and the rest of the damage is lost. Each line works once per battle. |
| **Metalloids** | Defense | THIS CARD is in ALCHEMY series. Each time ALLIES are hit by a skill or a critical hit, YOUR TEAM gets 1 Metalloids. Metalloids Potion: ALLIES get a barrier of 3% (Max 3.6%) / 10% (Max 12%) / 20% (Max 24%) of max HP (brewed from 1 / 2 / 3 Metalloids). |
| **Pawn** | Defense | THIS CARD is in CHESS PIECE series. THIS CARD deals 60% less damage, but gains a barrier equal to 50% (Max 60%) of the damage it deals. At the start of its 7th own turn it promotes to a QUEEN: +50% (Max 60%) ATK, DEF, SPD and max HP, and the damage cut and barrier end. |
| **Protector** | Defense | The first time YOUR TEAM's HP is below 30% at the start of a turn, ALLIES gain a barrier of 20% (Max 24%) of max HP (lasts until broken), +35% (Max 42%) of base DEF and take 5% (Max 6%) less damage for the rest of the battle. |
| **Reversion** | Defense | The first time YOUR TEAM's HP is below 20% at the start of a turn, both sides return to base stats and full base HP, then ALLIES gain +12% (Max 14%) DEF and SPD. Once per battle. |
| **Sword & Shield** | Defense | ALLIES fight in a random form that switches every time THIS CARD makes a normal attack. ATTACKING: damage ALLIES deal and take +50%; when hit, 20% (Max 24%) chance to switch to DEFENDING first. DEFENDING: damage ALLIES deal and take -50%; their attacks and skills have a 20% (Max 24%) chance to switch to ATTACKING first. |
| **Thorns** | Defense | 20% (Max 24%) of the normal attack damage ALLIES take is reflected as true damage (25% (Max 30%) from critical hits). |
| **Blood Surge** | Healing | The first time YOUR TEAM's HP is at or below 50% at the start of a turn, ALLIES gain +45% (Max 54%) Lifesteal for the rest of the battle. |
| **Bloodthirster** | Healing | On the first turn ALLIES gain 18% (Max 22%) Lifesteal and +23% (Max 27.6%) healing received (max +50%). Every turn after that, +3% (Max 4%) Lifesteal (max 75%). |
| **Cursed** | Healing | Every time the enemy casts an active talent, it takes true damage equal to 8% (Max 9.6%) of its max HP, and ALLIES heal 50% of it. |
| **Greedy** | Healing | 80% of every heal the enemy gets heals ALLIES instead. |
| **Leech** | Healing | After every normal attack (both sides): deal true damage equal to 1% (Max 1.2%) of the enemy's max HP, raise ALLIES' max HP by 1% (Max 1.2%) of base, and heal ALLIES the damage dealt. |
| **Life Sap** | Healing | At the start of each turn, deal 1% (Max 1.2%) of the enemy's max HP as damage and heal ALLIES 150% of it. |
| **Mana Conduit** | Healing | Every 20 Mana ALLIES gain heals them 1% (Max 1.2%) of max HP, and every active talent they cast gives a barrier of 4% of max HP for 1 turn. |
| **Moon Priestess** | Healing | THIS CARD is in LUNAR PHASE series. When NEW MOON comes (even on another card's turn), ALLIES heal 8% (Max 9.6%) of their max HP. During FULL MOON, ALLIES take 5% (Max 6%) less damage. |
| **Overflow** | Healing | Healing above ALLIES' max HP becomes a barrier: 80% (Max 96%) of the extra healing, up to a barrier of 20% (Max 24%) of max HP. ALLIES' lifesteal +10% (Max 12%). |
| **Sun's Grace** | Healing | THIS CARD is in YIN & YANG series. THIS CARD always counts as a LIGHT card. At the start of each round, ALLIES heal 1% (Max 1.2%) of their max HP, 5% (Max 6%) if YANG is +3 or more. |
| **Vermilion Bird** | Healing | THIS CARD is in FOUR SYMBOLS series. THIS CARD always counts as a FIRE card, and element weaknesses can't hurt it. Awakens the first time YOUR HP drops under 30%: YOU heal 13% (Max 15.6%) of max HP and gain 10% (Max 12%) ATK. After that, every attack YOU make while YOUR HP is under 30% gives YOU a barrier of 30% (Max 36%) of the damage dealt. |
| **Azure Dragon** | Stat Boost | THIS CARD is in FOUR SYMBOLS series. THIS CARD always counts as a TREE card, and element weaknesses can't hurt it. Awakens after ALLIES make 3 normal attacks: ALLIES gain 25% (Max 30%) SPD, and their first attack each round can't miss and cuts the ENEMIES' SPD by 4% (Max 4.8%) for good. |
| **Berserker** | Stat Boost | While YOUR TEAM's HP is below 40%, ALLIES' ATK is raised by 50% (Max 60%) of base ATK (checked each turn). |
| **Divine Blessing** | Stat Boost | ALLIES start blessed: +30% (Max 36%) ATK and +30% (Max 36%) DEF for 5 turns. |
| **Dominance** | Stat Boost | While YOUR TEAM's HP% is at least the enemy's, ALLIES' ATK is raised by 50% (Max 60%) of base ATK. While lower, their DEF is raised by 12% (Max 14%) instead. Checked each turn. |
| **Doppelganger** | Stat Boost | Whenever the enemy raises a stat or heals, ALLIES gain 110% of that amount too. |
| **Harmony** | Stat Boost | THIS CARD is in SONG & CHORUS series. 3v3: ALLIES gain +4% (Max 4.8%) ATK, DEF and SPD for each different element in YOUR TEAM. 1v1: THIS CARD's lowest base stat gains +25.8% (Max 30.96%), and its effective hits deal +15% more damage, +1% for each Note in the Song. When any card gains or loses a stat, add 1 Note to the Song (2 when ALLIES gain one). |
| **Mercury** | Stat Boost | THIS CARD is in SOLAR SYSTEM series. Orbit: 1 round. Each orbit, ALLIES gain 3% (Max 3.6%) SPD (max 15 stacks). At max stacks, ALLIES deal 5% (Max 6%) more damage. |
| **Overload ATK** | Stat Boost | ALLIES start with +80% (Max 96%) of base ATK. It drops by 8% of base ATK each turn and keeps falling below base. |
| **Overload DEF** | Stat Boost | ALLIES start with +80% (Max 96%) of base DEF. It drops by 8% of base DEF each turn and keeps falling below base. |
| **Underdog** | Stat Boost | If the ENEMIES have more ATK or more DEF than ALLIES, ALLIES gain 30% (Max 36%) of the bigger lead: a DEF lead gives ATK, an ATK lead gives DEF (only the bigger one counts). It follows the stats at the start of every round. |
| **Catalyst** | Debuff | After each of ALLIES' hits, each of these can happen: 50% (Max 60%) chance one of ALLIES' debuffs loses 1 turn and the enemy gets it; 50% (Max 60%) chance one enemy debuff lasts 1 more turn; 30% (Max 36%) chance one of ALLIES' buffs lasts 1 more turn; 30% (Max 36%) chance one enemy buff loses 1 turn and ALLIES get it. |
| **Grievous Limiter** | Debuff | At the start of the battle, lower the enemy's ATK by 72% (Max 86%) of its base ATK. It gets back 12% each turn until the debuff is gone. |
| **Rot** | Debuff | The enemy's healing and lifesteal are 75% (Max 90%) weaker. Every heal Rot cuts gives THIS CARD ATK equal to 15% (Max 18%) of the healing stopped, for good. |
| **Shadow's Grip** | Debuff | THIS CARD is in YIN & YANG series. THIS CARD always counts as a DARK card. At the start of each round, ENEMIES lose 2% (Max 2.4%) of their current DEF, 5% (Max 6%) if YIN is -3 or less. |
| **Card Shark** | Control | THIS CARD is in POKER HAND series. When ALLIES attack or are attacked, 30% (Max 36%) chance to draw 1 card. When YOUR TEAM plays THREE OF A KIND or better, the ENEMIES lose 30 (Max 36) Mana. |
| **Celestial Influence** | Control | ALLIES start with +40% (Max 48%) Mana Regeneration and the enemy's is cut by 40% (Max 48%). Whenever either side gains Mana, the enemy takes true damage equal to 100% of it. |
| **Silence** | Control | Whenever the enemy uses its active talent, it gets no Mana Regeneration for that turn and its next 2 turns. Meanwhile ALLIES take 22% (Max 26.4%) less damage (not true damage). |
| **Tax Collector** | Control | The enemy's active talents cost 30% (Max 36%) more Mana, and ALLIES gain the extra Mana it pays. |
| **Time Dilation** | Control | ALLIES' timed buffs last twice as long, and the enemy's last half as long (timed ATK / DEF, lifesteal, barriers, Endurance, immunity, Mirror Coat, Death's Elegy). |
| **Aura Farming** | Special | Does nothing in battle, but YOUR rewards after a win are +100% (+50% in 3v3). LOC battles: 1% chance to win at once. Only from Talent rerolls. |
| **Backfire** | Special | Every debuff the enemy gives ALLIES (stat drops too) lands on the enemy instead. |
| **Blackhole** | Special | The enemy can't raise its ATK, DEF, SPD or max HP; 30% of what it loses goes to ALLIES for good, and ALLIES keep 50% of their own stat gains. |
| **Chaotic** | Special | Stat changes are reversed for both sides: raises become drops and drops become raises. Every reversed change heals ALLIES the reversed amount. |
| **Deforestation** | Special | THIS CARD is in WEATHER FORECAST series. Every round both sides take true damage equal to 3% of max HP (3v3: 1% of each card's), +1% for each Weather Forecast stack. Tree cards are immune and Rock cards take 50% more. THIS CARD always counts as Tree, and element weaknesses can't hurt it. |
| **Gamble** | Special | At the start of the battle THIS CARD draws 1 random active and 1 random passive talents it doesn't have. They work at 60% strength. |
| **Heatwave** | Special | THIS CARD is in WEATHER FORECAST series. Every round both sides take true damage equal to 3% of max HP (3v3: 1% of each card's), +1% for each Weather Forecast stack. Fire cards are immune and Tree cards take 50% more. THIS CARD always counts as Fire, and element weaknesses can't hurt it. |
| **Joker** | Special | THIS CARD is in POKER HAND series. YOUR TEAM's hand always holds a Joker: a wild card that counts as any card, so only 4 cards are drawn and FIVE OF A KIND (Score 15) is possible. |
| **Lunar Eclipse** | Special | THIS CARD is in WEATHER FORECAST series. Every round both sides take true damage equal to 3% of max HP (3v3: 1% of each card's), +1% for each Weather Forecast stack. Dark cards are immune and Light cards take 50% more. THIS CARD always counts as Dark, and element weaknesses can't hurt it. |
| **Mother of Nature** | Special | THIS CARD starts with a tree. Its normal attack plants a seed instead, which grows into a tree in 2 turns (at once on a critical hit), up to 5. At the start of each of THIS CARD's turns every tree attacks the enemy for 15% (Max 18%) of a normal attack or gives ALLIES a barrier of 2% (Max 2.4%) of max HP. With 5 planted, the normal attack makes a barrier of 50% (Max 60%) of its damage instead. |
| **Nothingness** | Special | This talent does nothing, but if any card gets it from another talent, it instantly deals true damage equal to 30% of the enemy's max HP (halved if copied by YOUR TEAM). |
| **Perfect Rhythm** | Special | THIS CARD is in SONG & CHORUS series. Add 3 Notes to the Song for each Song & Chorus talent in the battle. 3v3: When 2 or more Notes are consumed at once, add 1 Note to the Song and ALLIES' next normal attack deals +5% (Max 6%) damage. 1v1: THIS CARD deals +5% damage for each Note in the Song. When any card makes a normal attack, 15% chance to add 1 Note to the Song. |
| **Sandstorm** | Special | THIS CARD is in WEATHER FORECAST series. Every round both sides take true damage equal to 3% of max HP (3v3: 1% of each card's), +1% for each Weather Forecast stack. Rock cards are immune and Lightning cards take 50% more. THIS CARD always counts as Rock, and element weaknesses can't hurt it. |
| **Solar Eclipse** | Special | THIS CARD is in WEATHER FORECAST series. Every round both sides take true damage equal to 3% of max HP (3v3: 1% of each card's), +1% for each Weather Forecast stack. Light cards are immune and Dark cards take 50% more. THIS CARD always counts as Light, and element weaknesses can't hurt it. |
| **Spell Echo** | Special | When ALLIES cast an active talent, 60% (Max 72%) chance to cast it again at once at 60% power for free; every 3rd cast always echoes. Once per turn. |
| **Sun Core** | Special | THIS CARD is in SOLAR SYSTEM series. All YOUR planets orbit 1 round faster (min 1), and Planetary Alignment gives ALLIES +8% (Max 9.6%) to all stats instead of +5%. The Sun has no orbit: it doesn't count toward an Alignment. |
| **Tsunami** | Special | THIS CARD is in WEATHER FORECAST series. Every round both sides take true damage equal to 3% of max HP (3v3: 1% of each card's), +1% for each Weather Forecast stack. Water cards are immune and Fire cards take 50% more. THIS CARD always counts as Water, and element weaknesses can't hurt it. |
| **Weatherstorm** | Special | THIS CARD is in WEATHER FORECAST series. Every round both sides take true damage equal to 3% of max HP (3v3: 1% of each card's), +1% for each Weather Forecast stack. Lightning cards are immune and Water cards take 50% more. THIS CARD always counts as Lightning, and element weaknesses can't hurt it. |

## Balance notes

### Prism Shift, Elemental Fury, Venus (user changes, 2026-12-25)

Prism Shift changes one card per cast (THIS CARD, then each ALLY, then each enemy card; the element is chosen on the first
cast and kept). Elemental Fury: in 3v3 ALLIES' advantage hits add their own element's effect at 50%; the stronger lasting
effect counts. Venus: the broken cloud burns only 40% of the time. Measured (all 150 locked; 1v1 matrix / Talent Balancer
1v1 / 3v3): Prism Shift 74.4 / 68.4 / 56.9 (was 88 / 64 in 3v3), Elemental Fury 16.2 / 20.5 / 48.8 (3v3 was 43), Venus
65.4 / 60.4 / 61.7 (was 78 / 76).

### Alchemy, Poker Hand and four single talents (2026-12-24)

Added as the user specified (numbers as given). Choices the user made when asked: Poker bonus = 50% x Score (as in the
examples, 1000 -> 5000 for Four of a Kind); a 2 + 1 brew makes BOTH potions (the main one at its 2-ingredient value,
the odd one at its 1-ingredient value); Ricochet fires on ANY miss, either side's, and its follow-up can't ricochet;
Poker cards and the Minerals boost count normal attacks only (skills don't). My choices: Metalloids from a skill = one
per cast (a 5-hit Flurry gives 1); Minerals' Burn is Blaze's Burn (its damage, max stacks, healing cut, miss chances);
Pigments Potion attacks are free strikes (can't be countered, no Opportunist) made right after the attack or skill
that brewed, and they and Ricochet follow-ups don't use up the Minerals / Poker boosts; a weaker hand keeps a bigger
waiting bonus; Card Shark's Mana is lost by the ENEMIES (not gained); Underdog compares the stats without any Underdog
bonus, at battle start and every round start, and Black Tortoise's DEF lock blocks its DEF; Adaptation's random stack
can be any of the 9 elements.

Measured with all 150 locked (1v1 matrix God, 50 battles per pair / 3v3 Talent Balancer 240 team battles per talent):

| Talent | 1v1 | 3v3 | Note |
|---|---|---|---|
| Adaptation | 74.3 | 68.3 | strong: one element (every matrix card is Neutral) stacks to -40% fast |
| All In | 70.4 | 47.5 | a free x2 (at least One Pair) on every cast in 1v1 |
| Pigments | 59.6 | 54.2 | |
| Joker | 52.9 | 51.9 | |
| Card Shark | 48.0 | 53.3 | |
| Dealer | 45.7 | 44.2 | |
| Philosopher's Stone | 43.2 | 50.2 | alone it brews only its own random ingredients |
| Overflow | 31.4 | 44.6 | needs healing to spill over |
| Minerals | 26.6 | 57.9 | alone: slow (30% when hit) |
| Ricochet | 20.2 | 38.5 | misses are rare (Evasion ~5%) |
| Underdog | 17.2 | 50.4 | equal cards in the matrix: no lead, nothing to gain; for stronger enemies (floors, bosses) |
| Metalloids | 16.1 | 47.5 | alone: only skill / crit hits fill the pouch |

Not tuned (the user decides). The floor test (`floorsim`) wasn't rerun, so the analyzer's Floor Helper doesn't know the 12
new talents yet.

### The 13 new talents tuned by the Talent Balancer (2026-12-22)

The user set Attacking Shield's `damageCut` to 80%, then had the Talent Balancer tune only the 13 new talents (the
other 125 locked; 3 passes, 18 1v1 battles per opponent, 240 3v3 battles per talent; applied). New 1v1 matrix (God,
50 per pair), the balancer's 3v3 after the change, and floors cleared alone (LOC 1-100):

| Talent | Changed by the balancer | 1v1 | 3v3 | Floors |
|---|---|---|---|---|
| Venus | cloudPercent 0.08 -> 0.032 | 80.4% | 75.4% | 66.9% |
| Earth | healPercent 0.06 -> 0.0514; defPercent 0.04 -> 0.016 | 60.8% | 40.4% | 60.3% |
| Saturn | absorb 0.6 -> 0.285 | 56.2% | 46.3% | 58.7% |
| Vermilion Bird | healPercent 0.3 -> 0.1268 | 55.5% | 49.6% | 59.5% |
| Mars | atkBonus 30 -> 39; critBonus 30 -> 26 | 51.6% | 42.5% | 58.1% |
| Jupiter | missingHeal 0.2 -> 0.0973 | 51.1% | 43.3% | 58.3% |
| Attacking Shield | damageCut 0.8 -> 0.7943 | 49.8% | 56.7% | 57.5% |
| Comet | atkPercent 0.1 -> 0.0831 | 49.4% | 44.2% | 58.6% |
| Black Tortoise | defBonus 0.14 -> 0.3374 | 45.1% | 56.7% | 57.9% |
| Azure Dragon | speedBonus 0.15 -> 0.2409 | 32.0% | 46.3% | 55.6% |
| Mercury | - | 23.9% | 44.6% | 54.7% |
| White Tiger | - | 19.4% | 47.1% | 54.7% |
| Sun Core | - | 16.6% | 40.8% | 54.6% |

Still outside 45-55%: **Venus** (its barrier hit the balancer's x0.4 limit; the free cast every 2 rounds is what
makes it strong), and in 1v1 **Azure Dragon, Mercury, White Tiger, Sun Core** (one talent per card: a planet can't
align and Sun Core does nothing alone; White Tiger needs a crit first with 5% base crit; the balancer found no number
that helps). Earth, Black Tortoise and Mars pull 1v1 and 3v3 in opposite directions.

### Four Symbols, Solar System and Attacking Shield (2026-12-21)

All 138 locked, numbers as specified (1v1 matrix God 50 battles per pair / 3v3 Talent Balancer 240 battles per talent /
floors cleared alone, LOC 1-100):

| Talent | 1v1 | 3v3 | Floors |
|---|---|---|---|
| Attacking Shield | 100% | 97.9% | 79.9% |
| Venus | 94.9% | 87.1% | 69.7% |
| Saturn | 93.0% | 55.8% | 65.1% |
| Jupiter | 77.1% | 51.3% | 60.7% |
| Vermilion Bird | 76.7% | 57.5% | 61.1% |
| Earth | 75.3% | 41.7% | 61.6% |
| Comet | 64.2% | 42.9% | 59.2% |
| Mars | 49.1% | 39.6% | 57.8% |
| Azure Dragon | 31.4% | 45.8% | 55.6% |
| Black Tortoise | 29.3% | 47.5% | 56.3% |
| Mercury | 24.0% | 43.8% | 54.7% |
| White Tiger | 19.3% | 46.3% | 54.7% |
| Sun Core | 16.6% | 39.6% | 54.6% |

The 1v1 matrix gives each card one talent, so a planet alone can never align and Sun Core does nothing there.
**Attacking Shield as written** hits 2.8x as hard (DEF + ATK in both ATK slots of the damage formula) and takes half the
damage: in-memory trials (`matrixtry`) give 73% 1v1 with `damageCut` 0.75 and 9% with 0.85, so about 0.8 would be even.
Planets get a free cast every orbit on top of their Mana casts, which is why the active planets measure high.

Choices made while building (21 Dec): only the free orbit cast is 50% stronger in an aligned round (a Mana cast that
round isn't); Venus refreshes its barrier (keeps the bigger one) instead of stacking, a cloud stolen by Knight or
removed by Dispel doesn't burn, Damaged Shield breaking its own barrier does; Saturn's rings add up and the newest cast
sets their %; Mars's crit lasts the round it fired, its ATK is a 1-turn timed buff; Azure Dragon and Black Tortoise
don't count skill hits; an enemy's awakened Black Tortoise also cancels the locked side's Tortoise / Alignment DEF bonus;
Vermilion Bird's 30% uses the team's HP in 3v3 and its heal isn't cut by the 3v3 talent scale.

### Yin & Yang and Combo (2026-12-16)

All 125 locked (1v1 / 3v3): Sun's Grace 48% / 53%, Shadow's Grip 37% / 47%, Equilibrium 66% / 49%, Taiji 61% / 53%,
Combo 70% / 47%. In 1v1 a Light card against a Dark card keeps the meter near 0, so Equilibrium is on most of the time
and Taiji often flips little. The other talents moved −0.3 / +0.2 points on average; Pawn is now 51% / 45% after its
Inspector change (damage cut 60%, barrier 50%).

### Lunar cards turn Dark, Note chances, Blood Pact joins the moon (2026-12-15, night)

All 120 locked (1v1 / 3v3): Werewolf 78% / 51%, Moon Priestess 34% / 61% (was 32 / 49: Dark, weakness-proof, and Dark /
Light cards now move the moon), Moonblade 28% / 43%, **Blood Pact 44% / 38%** (was 56 / 47: no recast while the buff
is on and −80% Mana Regeneration), Perfect Rhythm 48% / 40% (was 70 / 42: 15% Note chance), Requiem 61% / 48%,
Death's Elegy 83% / 63%, Song of Swiftness 69% / 41%, Harmony 46% / 54% (per element), the weathers 62–64% / 45–48%
(every weather now has `perStack` 1%).

### Talent series and Elemental Reaction (2026-12-15, later)

Talent Balancer, all 120 locked, the assets as they are (1v1 / 3v3 win rate against random opponents):

| Talent | 1v1 | 3v3 | Note |
|---|---|---|---|
| Elemental Reaction | 66% | 71% | strongest new talent in 3v3: mixed-element teams change the mark on almost every hit |
| Werewolf | 76% | 48% | +80% damage and 80% healing per empowered attack |
| Moon Priestess / Moonblade | 32% / 27% | 49% / 43% | weak in 1v1: one card moves the moon only on its own attacks |
| Pawn | 86% | 49% | the Queen (+50% of all base stats) is very strong in 1v1 |
| Rook / Bishop / King | 53% / 66% / 49% | 45% / 47% / 43% | |
| Knight (was Thief) | 23% | 41% | unchanged |
| Song of Swiftness (was Dexterity Drive) | 72% | 42% | was 75% / 49%: the "+2 per SPD above the enemy" part was replaced by Notes |
| Lullaby (was Sleep) | 77% | 52% | was 67% / 55% |
| Harmony | 46% | 49% | about as before (46% / 47%) |
| Requiem | 65% | 52% | |
| Death's Elegy (was Soul Link) | 83% | 66% | was 80% / 60% |
| Perfect Rhythm | 70% | 42% | 1v1 grows with the Notes (no limit) |

The 98 other talents moved −0.5 points in 1v1 (sd 1.2) and +0.6 in 3v3 (sd 3.8). Five weathers now have
`perStack` 0.01 (set in the Inspector before the series sync existed) and measure 60–64% in 1v1; Solar and Lunar
Eclipse still have 0.02 (71–72%).

Use the **1v1 Talent Matrix** (Test Mode > 1v1 TALENT MATRIX, or *Tools > AniGame > 1v1 Talent Matrix*): every
talent fights every other talent on identical God cards, sides swapping every battle. About 50% is balanced.

### Weather, eight more talents, Prism Shift rework (2026-12-15)

Talent Balancer, all 110 locked (1v1 / 3v3): the **weathers 70–73% / 42–51%** (in 1v1 the weather card is immune and
the other card takes 5% of max HP every round), **Echo of Pain 64% / 68%**, **Prism Shift 90% / 75%** (was 49% / 50%:
the element swap is permanent and turns the enemy weak to it), Backfire (debuffs only) 31% / 62%, Mecha-like defenders
Ironclad 43% / 43%, Mother of Nature 29% / 43%, Thief 23% / 43%, Tax Collector 23% / 40%, Time Dilation 21% / 41%,
Elemental Fury 22% / 47% (the 1v1 balancer cards are Neutral, so it rarely has element advantage there),
**Investment 12% / 32%**. The 3v3 average ATK / DEF change left the old talents where they were (+0.5 on average).

### LOC climb with the best element (2026-12-15)

`floorsim:6|1-100|best` (matrix card) and `floorsim:6|1-100|max|best` (max God), all 95 talents, the card taking the
element that counters each floor's enemy; table in the *AniGame Balance Results* Sheet, tab **LOC Climb**; CSVs in
`Logs/AniGameBridge/FloorSim_best_matrix`, `_best_max`, `_neutral_matrix`, `_neutral_max`.
- **Max God:** the best climbs stop at LOC 68 F14 (Gamble, Endurance, Burst Barrier, Doppelganger, Soul Link: 1,594
  of 2,358 floors); most stop at LOC 67 F4–F14 (Yuuki Suwa, Divine Blessing) or LOC 61 F33 (Chiaki Oogaki, Soul Swap +
  Momentum). Lowest: Overload DEF (LOC 42 F10), Charge Attack (LOC 55 F8), Precision (LOC 58 F29). With retries the
  furthest are Gamble (LOC 75 F12), Chaotic (LOC 72 F18), Jackpot (LOC 71 F25) and Dexterity Drive (LOC 71 F15).
- **Matrix card:** best Dexterity Drive (LOC 43 F23), Double Edged Strike (LOC 43 F1), Overload ATK (LOC 42 F5);
  lowest Soul Swap (LOC 16 F7) and Charge Attack (LOC 24 F2); the wall is LOC 35–36 (Shouyou Yoshida, Bloodthirster).
- **The element's worth:** the average climb goes from 1,470 to 1,524 floors (max God) and from 753 to 856 (matrix card)
  compared with a Neutral card.

### Four more talents (2026-12-13, later)

Talent Balancer, all 95 locked (1v1 / 3v3): **Backfire 42% / 74%** with its first version, which also stole the enemy's
buffs (changed the same day: it now only sends debuffs back; not measured again yet), Mecha Suit 43% / 42%, Final Countdown 26% / 48%
(it only pays off in long stalls that reach the round limit), Aura Farming 22% / 48% (does nothing in battle, as
designed). Jackpot moved to 62% in 3v3 in the same run (±3% noise).

### Talent scope and three new talents (2026-12-13)

3v3 talents now follow the scope words (actives: their own card's share; passives: the whole team, with the
exceptions in [hidden-location-and-boss.md](hidden-location-and-boss.md#how-a-3v3-battle-works)). Measured with the
Talent Balancer with all 91 talents locked (1v1 18 battles per opponent, 3v3 240 per talent; ±3% noise in 3v3):
- **Biggest 3v3 drops** (old → new): Haste 56.7 → 40.8%, Blood Pact 51.3 → 38.3%, Overcharge 58.8 → 46.3%,
  Amplifier DEF 49.6 → 39.2%, Amplifier ATK 46.5 → 38.1%, Infernus 48.3 → 40.4%, Guts 51.3 → 44.2%,
  Evasion 47.3 → 40.4%. Team-wide defence gained from the weaker self-buffs: Endurance 48.8 → 58.8%,
  Protector 52.5 → 59.6%, Mana Conduit 52.5 → 58.8%. 1v1 didn't move (within noise).
- **New:** Jackpot 72.1% (1v1) / 56.3% (3v3), Damaged Shield 34.6% / 43.8%, Sword & Shield 38.6% / 50.8%.
- **Bosses** (`bosssim:150`, the same random max God teams, `legacyscope:on` for the old rules): gates 1–13 average
  49.4% → 45.5% won (−1 to −6 points per gate); gates 14–20 stay at 1–7%.
- **3v3 combos vs random God teams** (`teamsim` 300): Drain & Burn 94%, Skill Nuke 95%, Dodge Counter 81%,
  Crit Momentum 71%, Low-HP Bait 83%, Heal Steal 63%, CC Punish 79%, Multi-DoT 91%, Slow Tank 36%, Spell Echo 85%.
  The team-wide combos rose 4–12 points because random teams lost their self-buffs.

### Talent pack 3 and the 3v3 combo check (2026-12-11)

**Talent Balancer** (`balance`, 1v1 18 battles per opponent at every rarity + 3v3 240 per talent, band 45–55%) on the
14 new and 15 reworked talents plus Mimic, Precision, Silence and Final Gambit (the other 55 locked):

| Talent | 1v1 before → after | 3v3 before → after | Change |
|---|---|---|---|
| Flurry | 92 → 63% | 54 → 45% | each hit 45% → 18% of a normal attack, Armor Rend 2% → 0.8%, Healing Sprout 3% → 1.2% (3 hits and 35% Mana per hit kept) |
| Overcharge | 84 → 55% | 67 → 57% | skill damage 10% → 1.6% ATK, +0.06% per extra Mana (5-Mana steps, 3 turns kept) |
| Celestial Influence | 70 → 46% | 69 → 56% | Mana → damage 120% → 49% |
| Blind | 71 → 50% | 61 → 50% | miss chance 50% → 25% |
| Hypnotize | 66 → 50% | 48 → 50% | chance per stack 25% → 12% |
| Prism Shift | 66 → 47% | 53 → 47% | strike 15% → 8.2% ATK |
| Assassinate | 62 → 50% | 52 → 51% | strike 100% → 82% of a normal attack |
| Guts | 68 → 55% | 56 → 52% | emergency barrier 12% → 6%, lifesteal 40 → 39% |
| Glass Cannon | 10 → 45% | 37 → 55% | ATK +35% → +87.5%, DEF −25% → −22.8% |
| Harmony | 31 → 45% | 49 → 51% | 1v1 lowest stat +12% → +25.8% |
| True Sight | 34 → 45% | 45 → 45% | mark crit +25% → +58% |
| Restricted Instinct | 23 → 33% | 44 → 48% | Silence 2 → 4 turns |
| Opportunist | 24 → 29% | 39 → 40% | free strike 50% → 125% of a normal attack |
| Silence | 40 → 42% | 63 → 59% | regen stop 3 → 4 turns, damage cut 25% → 22.1% |
| Purify, Unlucky / Lucky Coin, Paralysis, Precision, Soul Link, Blood Pact, Hemorrhage | 37–58 → 45–55% | 42–55 → 46–56% | small number changes (see `Docs/talents.csv`) |

Kept as specified (counter-picks or locked): Mirror Coat (strong only against skill damage), Mana Conduit, Charge
Strike, Vanguard (only against faster enemies), Shatter Shield (only against barriers / Endurance / Thorns), Spell
Echo (needs actives on the team), Catalyst (needs debuffs), Nothingness, Chaotic. Passives that need context sit at
~20% in the 1v1 matrix, where a card has only that talent, and at 40–55% in 3v3.

**3v3 combos** (`teamsim`, 400 battles vs random God teams, average rolls):

| Combo | Before the fixes | After |
|---|---|---|
| Drain & Burn (Blaze/Leech, Burst Barrier/Cursed, Elemental Strike/Silence) | **96%**, 3.4 rounds | 84%, 6.2 rounds |
| Skill-Nuke (Breaker DEF/Celestial Influence, Elemental Strike/Cursed, Final Gambit/Piercing Edge) | **96%**, 2.3 rounds | 81%, 4.5 rounds |
| Spell-Echo engine (Prism Shift/CI, Elemental Strike/Spell Echo, Overcharge/Mana Conduit) | **97%**, 2.6 rounds | 53%, 6.3 rounds |
| Dodge-Counter, Crit-Momentum, Low-HP Bait, Heal-Steal, CC-Punish, Multi-DoT, Slow-Tank | 19–78% | 35–83% |

Fixes: the team talent scale (`teamSkillScale` 0.33, team vs team only), attack-only active buffs staying on their
card, the Celestial Influence nerf above, and Final Gambit / Blood Pact paying their HP price ×0.33 in team vs team.
In a round robin the strongest is Drain & Burn (75% average) but Multi-DoT beats it 82–18, so no combo beats
everything.

**Later on 11 Dec** (after hand-tuning in the Inspector and a second batch of changes): `teamSkillScale` 0.33 → **0.40**;
Elemental Strike 20 → 16.5%, Berserk Strike 12 → 10%, Vengeance ATK / DEF 18 → 15%, Double Edged Strike 24 → 20%;
Final Gambit pays with `PayHealth` (past your own barrier) and hits ×2.4 in team vs team; a Spell Echo of Overcharge
spends no Mana and gives 40% of the last bonus (max bonus 60 → 45); Protector gives a 20% barrier instead of a heal;
Shatter Shield heals 100% of the damage that gets blocked. Measured right after (balancer with every talent locked):

| Talent | 1v1 | 3v3 |
|---|---|---|
| Elemental / Berserk / Vengeance ATK / Vengeance DEF / Double Edged | 73 / 72 / 68 / 68 / 66% | 48 / 52 / 55 / 48 / 52% |
| Final Gambit | 54% | 59% (was 24%) |
| Overcharge (skill damage 5% ATK) | 74% | 59% |
| Protector / Shatter Shield | 72% / 20% | 52% / 41% |
| Above 60% in 3v3 | | Celestial Influence 66, Silence 63, Leech 62, Blind 60, Regeneration 60 |
| Above 75% in 1v1 | Flurry 88, Endurance 82, Soul Swap 81, Soul Link 79, Overload DEF 76, Burst Barrier 76, Dexterity Drive 75 | |

Combos vs random God teams then: Skill-Nuke 91% (Celestial Influence at 100% Mana damage is most of it; without it
78%), Drain & Burn 89%, Dodge-Counter 84%, Multi-DoT 85%, Spell-Echo 80%, Low-HP Bait 79%. In the round robin Drain &
Burn averages 82% but Multi-DoT still beats it 71–29.

Earlier run (2026-11-26, 30 battles per pair, HP ×20, after the changes below):

- **Strongest:** Burst Barrier 95%, Life Sap 93%, Regeneration 90%, Celestial Blessing 90%, Leech 87%, Blaze 86%.
- **Weakest:** Nothingness 13%, Silence 14%, Celestial Influence 14%, Restricted Instinct 14%, True Sight 17%,
  Trick Room DEF 18%, Rot 19%.
- The matrix cards have equal ATK and DEF, so it undersells talents that feed on stat gaps (Hex, Trick Room) or on
  the enemy healing (Rot).

Changes on 2026-11-25/26:

- **Blaze / Poison:** every tick can miss (Blaze 10%, Poison 15% with one stack, +5% per extra stack); a miss
  removes every stack.
- **Leech:** heals only the damage it dealt. **Burst Barrier:** −50% Mana Regeneration while the barrier is up.
- **Overload ATK / DEF:** keep decaying below base (optional floor). **Death's Dance:** each hit removes 10% of the
  stored damage. **Dexterity Drive:** each cast first gives +10% base SPD.
- **Sleep:** attacks don't wake the target; normal attacks on it deal −30% and the caster's Mana Regeneration is
  halved while it sleeps. **Celestial Blessing:** fires at its Mana cost even after the bar grows.
- **Rot:** gains ATK equal to 5% of the healing it stops. **Silence** is now a passive: when the enemy casts, its
  Mana Regeneration stops for that turn and 2 more. **Nothingness:** punishes every way of getting it; Mimic never keeps it and pays on every copy (Mimic,
  Gamble…). **Hex:** the swap is permanent (only another Hex swaps back) and you gain the ATK/DEF gap. **Blackhole:** 30% of what it swallows goes to you,
  and you keep half of your own gains.
- **Regeneration:** each turn's heal can fail (10% with one stack, +10% per extra stack); a failed turn heals
  nothing and loses a stack. **Slayer:** extra damage is a % of the enemy's *current* HP. **Counter Stance:** can
  evade (and counter) skill damage too. **Assassinate:** the strike is that turn's normal attack (no second
  attack). **Frostbite:** the Freeze chance grows as the enemy's SPD drops (25% at full SPD, up to 60% at 35% SPD).

## Adding a talent

See [data-pipeline.md](../tech/data-pipeline.md#add-a-talent). Put every number in a field, build
`DefaultDescription` from those fields with the `Pct/PctF/Num/N/TurnsS` helpers (they add the "(Max …)" text),
add the class to `TalentCatalog` for its Library category, and add the asset to `CardDatabase.talents`.
