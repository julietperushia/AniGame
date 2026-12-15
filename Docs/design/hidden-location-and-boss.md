# Hidden Location and bosses (3v3)

**Source of truth:** `Assets/Scripts/Data/PlayerProfile.Hidden.cs`, `PlayerProfile.Boss.cs`, `Data/BossConfig.cs`,
`Assets/Resources/Config/bosses.json`, `Assets/Data/hidden_locations.csv`, `Rules/GameRules.cs` (Hidden),
`Rules/GameBalance.cs` + `Assets/Resources/GameBalance.asset`, `Card/CardRuntime.cs` (`ForTeam`),
`UI/HiddenLocationScreen.cs`, `UI/BossScreen.cs`, `UI/TeamBattleScreen.cs`

Two late-game modes use your **3 build slots as one team**. Both play in the `TeamBattle` scene. The Hidden Portal
(north of town) leads to the Hidden Location, the Old Mine (east) to the bosses
([town-and-open-world.md](town-and-open-world.md#landmarks)).

## How a 3v3 battle works

- Each side is **one team**: the three cards' HP is **added together** (one shared pool); **ATK, DEF**, SPD and evasion
  are the **averages** of the cards (global stats since 15 Dec 2026: every change moves the average); the team has one
  shared **mana pool** (at least 100) and one set of statuses (`CardRuntime.ForTeam`).
- Each card still **acts on its own SPD** and casts its own talents (who a talent affects: *Talent scope* below).
  Actives cost exactly their `manaCost` from the shared pool (`ActiveTalent.TeamCost`: Damaged Shield costs 1 per
  barrier point while the barrier is under 100).
- The hit formula multiplies the average ATK and DEF back by the card count (`CardRuntime.StatN`), and talent damage
  "X% of YOUR ATK" uses `SumAttack`, so the battle pace is the same as with the old summed pool. Normal attack damage
  is then multiplied by **`teamAttackScale` = 0.33** (`GameBalance.asset`), which keeps 3v3 about as long as 1v1.
  A solo boss hits at ×1 (`0.33 × 3 / members`). Stat comparisons (Trick Room, Hex) use the averages.
- **Talent scale (Dec 2026):** every card casts its own active and passives fire on all 6 attacks, so a team's
  talents fire about 3× as often per round as a 1v1 card's while working on 3-card totals. In **team vs team**
  fights (Hidden Location, NPCs, simulator) skill and true damage from a team, and the healing of its own actives,
  are × **`teamSkillScale` = 0.40** (`GameBalance.asset`, `DamageCalculator.SkillScale`; 0.33 on 11 Dec, raised to 0.40 the
  same day together with a ~17% cut to the 1v1 skill nukers). Boss fights are not cut.
  Hits that are already in proportion keep their full size (the true part of a normal attack, lifesteal,
  Celestial Influence's mana damage, Death's Elegy, Assassinate's finisher).
- **Talent scope (13 Dec 2026):** every description names who a talent affects, in capitals.
  **THIS CARD / YOU / YOUR** = only the card that has the talent; **ALLIES / YOUR TEAM** = the whole team (its shared
  HP, Mana and statuses); **TEAMMATES** = the other two cards. In 1v1 they all mean the card itself.
  - **Active talents affect their own card.** A stat gain (ATK, DEF, max HP, SPD, evasion, crit, lifesteal) counts
    only that card's part of the team's global (average) stats: three 100-ATK cards have ATK 100; +14% ATK for
    THIS CARD makes it (100 + 100 + 114) / 3 = 104.7, +14% for ALLIES makes it 114
    (`CardRuntime.SelfBaseAttack` / `AddTimedBuff(..., holder)`). SPD gains stay on the card (`TeamMember.bonusSpeed`:
    its turn order and its own SPD checks); evasion gains count once among the cards (`SelfEvasion`). What lands on the
    shared pool (heals, barriers, Mana, statuses, damage taken) still covers everyone. Trick Room ATK / DEF is the
    exception: ALLIES gain what it steals.
  - **Passive talents affect the whole team**, except Haste (THIS CARD's SPD and extra attacks), Guts (the team
    survives; THIS CARD gets the ATK and lifesteal), Rot (THIS CARD gains the ATK), Infernus (full on THIS CARD's
    attacks; TEAMMATES' attacks get half and no healing), Vanguard (THIS CARD's SPD is compared; the whole team gets
    the bonus), Shatter Shield (TEAMMATES' hits get half the barrier bonus), Opportunist (THIS CARD strikes),
    Gamble (THIS CARD draws) and Sword & Shield (THIS CARD's attacks switch the team's form).
  - **True Sight** marks every enemy card, but only the marking card's attacks and skills get the crit bonus and
    can't be evaded (`BattleEngine.MarkedFor`); the enemy card with the highest evasion loses the rating.
  - The rules apply in every 3v3, Boss fights included.
  - Aura Farming gives +50% rewards after a 3v3 win (+100% in 1v1); its instant win is for campaign LOC battles only.
- A boss can act several times per round (`actionsPerRound`; the k-th action comes at a lower SPD).
- Battle playback, speed (x1 / x1.5), PAUSE and the scrollable log work as in 1v1 ([combat.md](combat.md#speed-and-randomness)).

## Hidden Location

| Rule | Value |
|---|---|
| Unlock | Own **3 cards of Mythic or higher** (`GameBalance.hiddenUnlockCards`) |
| Team | All 3 build slots unlocked and filled |
| Size | **20 LOCs × 3 floors**, 3 enemies per floor (180 characters) |
| Order | Floors unlock one at a time (`SaveData.hiddenCleared` = floors cleared, LOC 1 floor 1 = 1 … LOC 20 floor 3 = 60) |
| Cost | 5 stamina per fight |
| Enemy stats | Every stat = the best possible stat of the enemy's rarity × (100 + LOC)%: `GameRules.HiddenEnemyStat` |
| Enemy talents / elements | Random but fixed per character name |

Each LOC is one anime with its 9 most popular characters on AniList (floor 3 = the top 3). Names and pictures were
fetched once by **Tools › AniGame › Hidden Location › Generate** and are kept in `Assets/Data/hidden_locations.csv`.

| LOC | Anime | Rarity |
|---|---|---|
| 1–2 | Attack on Titan; Fullmetal Alchemist: Brotherhood | Common |
| 3–4 | Frieren: Beyond Journey's End; Steins;Gate | Uncommon |
| 5–6 | One Piece; Hunter x Hunter | Rare |
| 7–8 | Death Note; Cowboy Bebop | Super Rare |
| 9–10 | Vinland Saga; Naruto: Shippuden | Ultra Rare |
| 11–12 | Demon Slayer; Jujutsu Kaisen | Epic |
| 13–14 | Code Geass; Monster | Legendary |
| 15–16 | Gintama; Mob Psycho 100 | Mythic |
| 17–20 | Cyberpunk: Edgerunners; Chainsaw Man; Dragon Ball Z; Haikyuu!! | God |

Because enemy stats follow `GameRules.MaxStat`, they grew about 24% with the December 2026 stat rolls
(God max stat 203 → 252).

### Rewards

From `ApplyHiddenVictory` and `GameBalance.asset`:

| | First clear of a floor | Replay |
|---|---|---|
| Gold | 1,500 × LOC + 500 × floor (Golden Touch applies) | 25% of that |
| Diamonds | 20 × LOC + 10 × floor | none |
| Stamina | +2; clearing a LOC's floor 3 refills stamina | none |

### Endless floors (Dec 2026)

When all 60 floors are cleared, the list gets **ENDLESS 1, 2, 3…** (LOC 21+ inside the game, 3 floors each,
`Data/Endless.cs`):

- Each floor is **2% stronger than the one before it**: floor *k* has the stats of LOC 20 floor 3's enemies
  × 1.02^*k* (ENDLESS 1 floor 1 = +2%, floor 3 = +6.1%, ENDLESS 2 floor 1 = +8.2%…).
- Enemies are **God** cards with a random campaign character's name and picture, a random element and a random
  active + passive from every talent (not the reroll-only Aura Farming). Everything is seeded by the floor number, so a floor is the same each time.
- Rewards are LOC 20 floor 3's × 1.02^*k* (a leftover fraction is a chance for one more); progress keeps counting
  in `SaveData.hiddenCleared` (61+), and floor 3 of each ENDLESS LOC still refills stamina.
- Test Mode shows the first three ENDLESS LOCs. Bridge `endlesstest` prints them and how max God teams do.

## Boss

| Rule | Value |
|---|---|
| Unlock | Own **1 God card** (`PlayerProfile.BossUnlockGodCards`) |
| Team | All 3 build slots unlocked and filled |
| Gates | **20**, beaten in order (`SaveData.bossCleared`) |
| Cost | `staminaCost` in `bosses.json`: **5** per fight (code default 10) |
| Boss stats | Each stat = `MaxStat(rarity)` × the gate's percentage (HP also × the HP multiplier); crit damage 150% |
| Replay | `replayRewardPercent` = **25%** of every reward (a leftover fraction is a chance for one more) |

Gates are edited in Test Mode › **BOSS EDITOR** (`UI/BossEditorPanel.cs`): character and picture, rarity, element,
talents, stat percentages, actions per round, crit, evasion and rewards; TEST FIGHT gives nothing. Gate pictures are
`Assets/Resources/Config/Pictures/boss_<name>.png`.

### The 20 gates (current `bosses.json`)

Stats are % of the max stat of the boss's rarity. Rewards: God Orbs, God-rarity card materials, gold.

| Gate | Boss | Rarity | Element | Talents | HP / ATK / DEF / SPD % | Rewards |
|---|---|---|---|---|---|---|
| 1 | Gintoki Sakata | Mythic | Fire | Silence | 200 / 500 / 800 / 1200 | 1 orb, 1 mat, 5,000 |
| 2 | Mai Sakurajima | Mythic | Light | Blind | 206 / 515 / 775 / 1310 | 1, 1, 7,500 |
| 3 | Maomao | Mythic | Tree | Poison | 233 / 488 / 849 / 1260 | 1, 1, 10,000 |
| 4 | Violet Evergarden | Mythic | Lightning | Precision | 201 / 579 / 874 / 1364 | 1, 2, 12,500 |
| 5 | Megumin | Mythic | Fire | Final Gambit | 207 / 647 / 828 / 1351 | 1, 2, 15,000 |
| 6 | Rem | Mythic | Water | Berserker | 250 / 609 / 881 / 1322 | 2, 2, 17,500 |
| 7 | Kaguya Shinomiya | Mythic | Dark | Hypnotize | 239 / 549 / 1013 / 1490 | 2, 3, 20,000 |
| 8 | L | Mythic | Rock | True Sight | 246 / 566 / 1082 / 1476 | 2, 3, 22,500 |
| 9 | Light Yagami | Mythic | Dark | Assassinate | 253 / 671 / 973 / 1520 | 2, 3, 25,000 |
| 10 | Asuna Yuuki | Mythic | Light | Flurry | 235 / 678 / 1023 / 1691 | 2, 4, 27,500 |
| 11 | Edward Elric | Mythic | Rock | Amplifier DEF + Counter Stance | 282 / 632 / 1204 / 1484 | 3, 4, 30,000 |
| 12 | Zero Two | Mythic | Fire | Berserk Strike + Blood Surge | 291 / 761 / 997 / 1611 | 3, 4, 32,500 |
| 13 | Ken Kaneki | Mythic | Dark | Vengeance ATK + Bloodthirster | 328 / 699 / 1049 / 1677 | 3, 5, 35,000 |
| 14 | Saber | Mythic | Light | Elemental Strike + Divine Blessing | 279 / 778 / 1245 / 1657 | 3, 5, 37,500 |
| 15 | Frieren the Slayer | Mythic | Water | Dispel + Lethal Clarity | 278 / 817 / 1234 / 1815 | 3, 5, 40,000 |
| 16 | Levi | God | Lightning | Song of Swiftness (was Dexterity Drive) + Haste | 217 / 655 / 929 / 1661 | 4, 6, 42,500 |
| 17 | Eren Yeager | God | Rock | Breaker ATK + Gigantify | 293 / 687 / 957 / 1344 | 4, 6, 45,000 |
| 18 | Naruto Uzumaki | God | Tree | Charge Strike + Guts | 288 / 669 / 1007 / 1479 | 4, 6, 47,500 |
| 19 | Monkey D. Luffy | God | Light | Amplifier ATK + Momentum | 292 / 716 / 994 / 1555 | 4, 7, 50,000 |
| 20 | Satoru Gojou | God | Lightning | Burst Barrier + Piercing Edge | 239 / 695 / 1224 / 1769 | 4, 7, 52,500 |

### Endless gates (Dec 2026)

After gate 20 the list gets **ENDLESS 1, 2, 3…** (gate 21+, `BossConfig.Gate` → `Endless.Gate`): gate 20's stat
percentages × 1.02^*k*, a God boss with a random campaign character, element, active and passive (seeded by the
gate number), and gate 20's rewards × 1.02^*k*. `SaveData.bossCleared` keeps counting. Nothing is added to
`bosses.json`; editing the last designed gate changes every endless gate.

Gates 16–20 are God with lower percentages, so their real stats keep climbing smoothly. The bridge command
`bosssim[:battles]` measures every gate against your build slots and against max God teams
([editor-tools.md](../tech/editor-tools.md#dev-bridge)).

## Test Mode switch

Test Mode (editor and development builds only) has **3v3 TEST (HIDDEN + BOSS)**: both modes open without their
unlock rule, empty slots are filled with test cards, and fights give no rewards or progress.
