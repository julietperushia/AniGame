# Talents

**Source of truth:** the talent ScriptableObjects in `Assets/Scriptable Objects/Talent/Active|Passive/` (every
number is a field there) and their classes in `Assets/Scripts/Talents/Active|Passive/*.cs` (base class
`Assets/Scripts/Card/Talent.cs`). A spreadsheet of the same list, with every field value, is in
[`Docs/talents.csv`](../talents.csv).

There are **88 talents: 46 active and 42 passive** (the assets on 2026-12-11).
Every talent can appear at every rarity. A card has one talent; **God** cards have two (an active and a passive).
Gamble and Mimic can add more during a battle.

## How talents work

| Kind | Fires when | Hooks |
|---|---|---|
| **Active** | At the start of the card's turn, when it has enough Mana: in 1v1 the cost is `max(manaCost, max Mana)`, a full bar (Celestial Blessing only needs its own cost). The card still makes its normal attack afterwards. Silenced cards (Restricted Instinct) can't cast. A card with several actives takes turns between them and skips one that can't be cast any more (Soul Swap after its use). In 3v3 the team pays exactly `manaCost` from its shared pool | `Activate`, `CanActivate` |
| **Passive** | Automatically on its hook | `OnBattleStart`, `OnTurnStart`, `OnBeforeAttack`, `OnAfterAttack`, `OnTakeDamage`, `OnHitTaken`, `OnAnyAttack`, `OnEnemySkill`, `OnEvade`, `OnAttackMissed`, `OnLearnedInBattle`, `OnOwnSkill` (after your own cast: Spell Echo, Mana Conduit), `OnEnemyWhiff` (enemy skipped / missed / was evaded: Opportunist) |

- **Descriptions are generated from the numbers** (`DefaultDescription`, `autoDescription` on the asset). Change a
  number in the Inspector and the text follows; *Tools > AniGame > Sync Talent Descriptions* refreshes all of them.
  No talent has custom text (Chaotic's was switched back to automatic on 11 Dec).
- **Stat rules** run after every talent call (`BattleEngine.Guarded`): Purify immunity and Gigantify resist block
  stat drops from the enemy, Chaotic reverses every change, Blackhole swallows the enemy's gains (30% of them go
  to the Blackhole card) and halves its owner's, Doppelganger copies 30% of the enemy's gains.
- **Per-battle state never lives in talent fields** (the assets are shared): use `CardRuntime.Get/SetTalentState`.

### Rarity scaling

Talent power is `1 + 0.20 × tier / 8`: **×1.00 at Common up to ×1.20 at God**. Numbers that scale are written
"5% (Max 6%)": the first value is the Common value, Max is the God value. Numbers without a Max are fixed.
The Library shows this "(Max …)" text; a card in the Collection or in battle shows its own value for its rarity.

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

## Active talents (46)

| Talent | Category | Effect (base value, **Max** = God) | Mana |
|---|---|---|---|
| **Assassinate** | Attack | Strike once for 81.88% (Max 98.26%) of a normal attack. The hit is always a critical hit (your crit damage applies) and can't be evaded. Then finish: bonus true damage equal to 8% of the enemy's missing HP (at most 25% of your max HP). It is your normal attack for this turn (you don't attack again), so lifesteal and on-hit effects work. | 100 |
| **Balancing Strike** | Attack | Deal true damage equal to 15% (Max 18%) of your max HP if your HP% is lower than the enemy's; otherwise 5% (Max 6%) of your max HP. | 100 |
| **Berserk Strike** | Attack | Deal damage of your element equal to 10% (Max 12%) of your ATK. It grows with the HP you are missing: +50% at half HP, up to +100% near 0 HP. Element advantage applies. | 100 |
| **Charge Strike** | Attack | Skip your attack this turn to charge up. Your next normal attack deals 3x damage and can't be evaded, and until it lands you take 20% less damage. 3v3: the charged attack is the casting card's own next attack. | 100 |
| **Dexterity Drive** | Attack | Raise your SPD by 8% (Max 10%) of your base SPD for the rest of the battle, then deal damage of your element equal to 8% (Max 9.6%) of your SPD, plus 2 damage for every point of SPD you have above the enemy. Element advantage applies. Every cast makes you faster, so the hits keep growing. | 100 |
| **Double Edged Strike** | Attack | Deal damage of your element equal to 20% (Max 24%) of your ATK. You take 1/4 of the damage dealt as recoil (true damage). Element advantage applies. | 100 |
| **Elemental Strike** | Attack | Deal damage of your element equal to 16.5% (Max 19.8%) of your ATK. Element advantage applies (more damage against a weak element, less against a strong one). | 100 |
| **Final Gambit** | Attack | Sacrifice 25% of your current HP (it never drops you below 1 HP and goes past your barrier), then deal true damage equal to 1.6x (Max 1.92x) the HP you lost. 3v3 against a team: the price is cut like every team talent, and the damage is 2.4x (Max 2.88x) the HP lost. | 100 |
| **Flurry** | Attack | Strike 3 times for 35% (Max 42%) of a normal attack each (105% (Max 126%) in total). Every hit can crit and be evaded on its own, and counts as a normal attack (lifesteal and on-hit effects apply). Every hit that lands also does one of these at random: Break (the enemy loses 3% of its base DEF for good), Armor Rend (+1% of its max HP as true damage) or Healing Sprout (you heal 2% of your max HP). Each hit counts as an attack for Mana: this turn gives 35% of a normal turn's Mana per hit instead of the usual 10 after a skill. | 100 |
| **Overcharge** | Attack | Drain all of your remaining Mana as well. For every 5 Mana spent (the cost included) gain +1% ATK and SPD for 3 turns (max +45%), then deal 5% (Max 6%) of your ATK + 0.06% per extra Mana drained as skill damage. A Spell Echo copy spends no Mana: it gives its share of the last cast's bonus. | 100 |
| **Vengeance ATK** | Attack | Deal true damage equal to 15% (Max 18%) of the enemy's ATK: the stronger its ATK, the harder this hits. | 100 |
| **Vengeance DEF** | Attack | Deal true damage equal to 15% (Max 18%) of the enemy's DEF: the tankier it is, the harder this hits. | 100 |
| **Burst Barrier** | Defense | Raise a barrier worth 4.5% (Max 5.4%) of your max HP for 2 turns. It absorbs all damage before your HP. If it breaks, it explodes and deals true damage equal to 15% (Max 18%) of your ATK to the enemy; if it lasts, it fades without exploding. While the barrier is up, your Mana Regeneration is reduced by 80%. Casting again refreshes the time and keeps the bigger barrier. | 100 |
| **Endurance** | Defense | For 3 turns, take 40% less damage from normal attacks, and 35% (Max 42%) of the damage blocked goes back to the attacker as true damage. Piercing Edge weakens the reduction. | 100 |
| **Evasion** | Defense | Gain +17 (Max 20) evasion rating every cast (stacks, no limit). The real chance to evade a normal attack has diminishing returns and never passes 75% (rating 25 = 21.3%, 50 = 36.5%, 100 = 55.2%). | 100 |
| **Mirror Coat** | Defense | For 3 turns, skill and true damage you take (not Burn, Poison or Bleed) is cut by 35% (Max 42%), and 65% (Max 78%) of the blocked damage goes back to the enemy as true damage. | 100 |
| **Blood Pact** | Healing | Sacrifice 13.71% of your current HP to gain +25% (Max 30%) ATK and +30% (Max 36%) Lifesteal for 3 turns (3v3: the lifesteal is for the casting card's own attacks). | 100 |
| **Regeneration** | Healing | Heal 5% (Max 6%) of your max HP now and gain a Regeneration stack: at the start of each of your turns you heal 5% (Max 6%) of your max HP per stack (max 3 stacks = 15% (Max 18%) per turn). Each turn's heal can fail: 10% with one stack, +10% for every extra stack (max 30%). A failed turn heals nothing and loses one stack. | 100 |
| **Soul Link** | Healing | Link souls with the enemy for 3 turns: 50% (Max 60%) of all healing you receive also hits the enemy as true damage, and 30% of the damage you take from its attacks and skills is passed on to it instead. If the enemy heals, the link breaks. | 100 |
| **Amplifier ATK** | Stat Boost | Permanently raise your ATK by 20% (Max 24%) of your base ATK. Every cast stacks. | 100 |
| **Amplifier DEF** | Stat Boost | Permanently raise your DEF by 20% (Max 24%) of your base DEF. Every cast stacks. | 100 |
| **Lucky Coin** | Stat Boost | Roll a 20-sided dice: one random stat (ATK, DEF, SPD or max HP) rises by the roll x 1.23% (Max 1.48%) of its base value (1.23% (Max 1.48%) to 24.6% (Max 29.52%)); HP gained is healed at once. Jackpot on 18+: two different stats rise. A roll of 3 or less refunds 50 Mana. | 100 |
| **Precision** | Stat Boost | Gain +20% (Max 24%) crit rate (max 100%) and +25% (Max 30%) crit damage. Every cast stacks. From the first cast on, your critical hits can't be evaded. 3v3: only the card that casts it gets the crit (it only matters for that card's own attacks). | 100 |
| **Trick Room ATK** | Stat Boost | If the enemy's ATK is higher than yours, take 80% (Max 96%) of the difference: you gain that much ATK and the enemy loses it. No effect if your ATK is already higher. | 100 |
| **Trick Room DEF** | Stat Boost | If the enemy's DEF is higher than yours, take 80% (Max 96%) of the difference: you gain that much DEF and the enemy loses it. No effect if your DEF is already higher. | 100 |
| **True Sight** | Stat Boost | The enemy loses 40% (Max 48%) of its evasion rating, and you gain 70% of the rating it lost. It is also marked for 2 turns: none of your attacks or skills can be evaded, and your normal attacks get +30% (Max 36%) crit rate against it (3v3: the crit bonus is for the casting card's attacks). | 100 |
| **Blaze** | Debuff | Inflict a stack of Burn. At the start of each of its turns a burning enemy takes true damage equal to 3% (Max 3.6%) of its max HP per stack (max 5 stacks = 15% (Max 18%)), and all healing it receives is reduced by 80%. Each tick can miss: 12% with one stack, +7% for every extra stack (max 40%). A miss puts the fire out and removes every stack. | 100 |
| **Blind** | Debuff | Blind the enemy for 2 turns: each of its normal attacks has a 50% chance to miss, and each of its skill hits a 25% chance to deal 50% less damage. Every time it misses or is evaded while blinded, it loses 15 Mana, you gain 10, and it takes true damage equal to 4% of your ATK. | 100 |
| **Breaker ATK** | Debuff | Lower the enemy's ATK by 18% (Max 22%) of its base ATK. Every cast stacks. | 100 |
| **Breaker DEF** | Debuff | Lower the enemy's DEF by 14% (Max 17%) of its base DEF. Every cast stacks. | 100 |
| **Frostbite** | Debuff | Lower the enemy's SPD by 15% (Max 18%) of its base SPD (stacks up to 3 times), then try to Freeze it: 30% (Max 36%) chance at full SPD, growing as its SPD drops, up to 70% once its SPD is 35% of its base SPD or lower. A frozen card skips its next turn and can't evade until then. | 100 |
| **Hemorrhage** | Debuff | Give the enemy 4 Bleed stacks (max 8). Every time it makes a normal attack, one stack opens: it takes true damage equal to 3.13% (Max 3.76%) of its max HP. | 100 |
| **Hex** | Debuff | Swap the enemy's ATK and DEF for good: they only swap back if it is hexed again (Purify doesn't undo it). Then, if its ATK is higher than its DEF, you permanently gain ATK equal to the difference; if its DEF is higher, you gain DEF instead. | 100 |
| **Hypnotize** | Debuff | Drain 15 of the enemy's Mana and add a Hypnotize stack to it. Each stack gives it a 25% (Max 30%) chance to attack itself instead of you (that hit deals 65% of its normal damage; in 3v3 at the card's full strength, so it hurts the whole pool). When it hits itself it loses one stack and can't be hypnotized for 0 turns. | 100 |
| **Paralysis** | Debuff | 33% (Max 40%) chance to Stun the enemy: it skips its next turn and permanently loses 10% of its base DEF. If the stun fails, the enemy still loses 5% of its base DEF and your next cast has a 73% chance to stun. | 100 |
| **Poison** | Debuff | Inflict a stack of Poison. At the start of each of its turns a poisoned enemy takes 5 true damage plus 4% (Max 4.8%) of its max HP per stack. Each tick can miss: 15% with one stack, +7% for every extra stack. A miss cures the poison and removes every stack. | 100 |
| **Sleep** | Debuff | Put the enemy to sleep for 2 turns: it skips them and can't evade, and attacks don't wake it up. While it sleeps, your normal attacks on it deal 60% less damage and your Mana Regeneration is cut to 80%. | 100 |
| **Unlucky Coin** | Debuff | Roll a 20-sided dice: one random enemy stat (ATK, DEF, SPD or max HP) drops by the roll x 1.67% (Max 2%) of its base value (1.67% (Max 2%) to 33.4% (Max 40.08%)). Jackpot on 18+: two different stats drop. A roll of 3 or less refunds 50 Mana. | 100 |
| **Celestial Blessing** | Control | Raise your max Mana by 50 (up to 300; not while silenced) and your Mana Regeneration by 15% (Max 18%), then heal HP equal to 0.8x (Max 0.96x) your max Mana. It fires again every time you have 100 Mana: the bigger bar stores extra Mana and makes each heal bigger. | 100 |
| **Dispel** | Control | Strip every buff from the enemy: raised ATK / DEF / SPD, timed buffs, crit rate above 5%, crit damage above 135%, Precision's evasion pierce, evasion rating above 5, Regeneration stacks, Endurance, barriers, lifesteal, debuff immunity and Momentum. Then deal true damage equal to 12% (Max 14.4%) of your ATK for each buff removed (every Regeneration stack counts). | 100 |
| **Mana Reaver** | Control | Absorb 20% (Max 24%) of the enemy's current Mana (you gain it) and deal true damage equal to the absorbed Mana x 10. | 100 |
| **Purify** | Control | Remove every Burn, Poison, Bleed, mark, Stun, Freeze, Sleep, Blind, Hypnotize, Silence, Mana Regeneration stop and stat drop on you, and heal 7.41% (Max 8.89%) of your max HP plus 4% (Max 4.8%) for each effect removed. For 2 turns you can't get new debuffs, and every debuff the enemy tries to give you turns into +5% of your base ATK for good, +15 Mana and a heal of 3% of your max HP. | 100 |
| **Restricted Instinct** | Control | Silence the enemy for 2 turns: it can't use its active talent, and its max Mana is cut to 100 (any Mana above that is lost). If the enemy has no active talent, you heal 6% (Max 7.2%) of your max HP for each passive talent it has when the Silence ends. | 100 |
| **Mimic** | Special | Copy one talent per cast. First choice: Nothingness on your own side: Mimic copies it instead of an enemy talent, and the enemy takes part of its price as true damage (see Nothingness). Next: Nothingness, if any enemy has it: a trap that costs you HP and teaches you nothing, so the next cast copies it again and pays again. Next: an active talent of the strongest enemy card, which you cast yourself at once. Otherwise: a passive talent of the strongest enemy card, which you keep for the rest of the battle. Once Mimic has learned a passive, every later cast heals you 10% (Max 12%) of your max HP instead. | 100 |
| **Prism Shift** | Special | Turn into the element that counters the enemy best (3v3: the best average against all enemy cards) for 3 turns, then strike for 8.21% (Max 9.85%) of your ATK as elemental skill damage. If your element is already effective, Prism Shift reshapes another card instead: 1v1, the enemy turns into an element that is weak against yours and weak against you; 3v3, your ally with the worst element turns into the best one. | 100 |
| **Soul Swap** | Special | If your HP% is lower than the enemy's, swap HP% with it (you get its HP%, it gets yours). Usable once per battle. Your Mana bar grows to 225 at the start of the battle so you can pay for it. | 225 |

## Passive talents (42)

| Talent | Category | Effect (base value, **Max** = God) |
|---|---|---|
| **Charge Attack** | Attack | While your HP is above 30%, your normal attacks are stored instead of hitting (up to 4). When 4 are stored, or once your HP is 30% or lower, your next attack releases them: its normal damage plus 130% of all the stored damage. |
| **Glass Cannon** | Attack | Start the battle with -25% DEF and -10% max HP, but +45% (Max 54%) ATK and +20% (Max 24%) crit chance. |
| **Haste** | Attack | +15% (Max 18%) SPD. While your SPD is higher than the enemy's, each of your turns has a 20% (Max 24%) chance to attack a second time. |
| **Infernus** | Attack | 25% (Max 30%) of your normal attack damage is dealt as true damage (it ignores DEF and damage reduction), and you heal 75% of that true damage. |
| **Lethal Clarity** | Attack | +18% (Max 22%) crit rate and +12% (Max 14%) ATK. Whenever you land a critical hit, heal 50% (Max 60%) of the damage dealt. |
| **Momentum** | Attack | Every normal attack that deals damage gives a stack of +12% (Max 14.4%) attack damage, up to 5 stacks (+60% (Max 72%)). Missing or getting evaded resets all stacks. While at max stacks, your normal attacks also heal you 20% (Max 24%) of the damage they deal. |
| **Opportunist** | Attack | Whenever the enemy skips a turn (Stun, Freeze, Sleep), misses, or has an attack evaded, strike at once for 60% (Max 72%) of a normal attack and gain 10 Mana. The free strike can't be countered and doesn't trigger another free strike. |
| **Piercing Edge** | Attack | Your normal attacks ignore 20% of the enemy's DEF, and the enemy's damage reduction (Endurance, Protector) loses 50% of its effect against you. |
| **Shatter Shield** | Attack | Your normal attacks and skills deal +100% (Max 120%) damage to barriers, and the enemy's Endurance reflect and Thorns can't hurt you. You heal 100% of every damage that gets blocked: what the enemy's barrier, Endurance or Mirror Coat stops of your hits, and the reflect and Thorns you ignore. |
| **Slayer** | Attack | Each of your normal attacks deals extra damage equal to 5% (Max 6%) of the enemy's current HP (strongest against a healthy enemy). |
| **Vanguard** | Attack | For every 5 SPD the enemy has above you (checked live; 3v3: the teams' average SPD), deal +1.5% (Max 1.8%) damage and take 1% less damage (up to +45% damage and -30% damage taken). |
| **Counter Stance** | Defense | +12 (Max 14) evasion rating, and you can evade skill damage too (Elemental Strike, Dexterity Drive, Life Sap...), not only normal attacks. Every time you evade, you strike back at once for 40% (Max 48%) of a normal attack. The counter can't be countered and gives no Mana. |
| **Death's Dance** | Defense | 40% (Max 48%) of all damage you take is stored instead of hitting your HP. If the stored damage ever reaches your current HP, you fall at once. Each evade removes 30% of the stored damage; each of your attacks that hits removes 10%, and a critical hit removes another 15%. |
| **Gigantify** | Defense | +18% (Max 22%) max HP, and a 60% (Max 72%) chance to shrug off each debuff (statuses and stat drops from the enemy). |
| **Guts** | Defense | Once per battle, survive a hit that would knock you out with 1 HP left. Then remove your Burn and Poison (with neither on you, gain a barrier of 6% of your max HP for 1 turn instead), and gain +40% (Max 48%) ATK and +39% Lifesteal for 3 turns. |
| **Protector** | Defense | The first time your HP is below 30% at the start of your turn: gain a barrier of 20% (Max 24%) of your max HP (it lasts until it breaks), raise your DEF by 35% (Max 42%) of base DEF and take 5% (Max 6%) less damage for the rest of the battle. Once per battle. |
| **Reversion** | Defense | The first time your HP is below 20% at the start of your turn, both sides go back to their base stats and full base HP, then you gain +12% (Max 14%) DEF and SPD. Once per battle. |
| **Thorns** | Defense | 20% (Max 24%) of the damage you take from normal attacks goes back to the attacker as true damage (25% (Max 30%) from critical hits). |
| **Blood Surge** | Healing | The first time your HP is at or below 50% at the start of your turn, gain +45% (Max 54%) Lifesteal for the rest of the battle (you heal that % of the damage your normal attacks deal). |
| **Bloodthirster** | Healing | On your first turn gain 18% (Max 22%) Lifesteal and +23% (Max 27.6%) healing received (max +50%). Every turn after that, gain +3% (Max 4%) Lifesteal (max 75%). Lifesteal heals you that % of the damage your normal attacks deal. |
| **Cursed** | Healing | Every time the enemy casts an active talent, it takes true damage equal to 8% (Max 9.6%) of its max HP, and you heal 50% of it. |
| **Greedy** | Healing | 80% of every heal the enemy gets (talents, regeneration, lifesteal) heals you instead. |
| **Leech** | Healing | After every normal attack (yours and the enemy's): deal true damage equal to 1% (Max 1.2%) of the enemy's max HP, raise your max HP by 1% (Max 1.2%) of your base max HP, and heal exactly the damage dealt. |
| **Life Sap** | Healing | At the start of each of your turns, deal damage equal to 1% (Max 1.2%) of the enemy's max HP and heal 150% of the damage dealt. |
| **Mana Conduit** | Healing | Every 20 Mana you gain heals you 1% (Max 1.2%) of your max HP, and whenever you cast an active talent you gain a barrier of 4% of your max HP for 1 turn. |
| **Berserker** | Stat Boost | While your HP is below 40%, your ATK is raised by 50% (Max 60%) of your base ATK. The bonus goes away if you heal back above 40% (checked at the start of each of your turns). |
| **Divine Blessing** | Stat Boost | Start the battle blessed: +30% (Max 36%) ATK and +30% (Max 36%) DEF for your first 5 turns. |
| **Dominance** | Stat Boost | While your HP% is greater than or equal to the enemy's, your ATK is raised by 50% (Max 60%) of your base ATK. While your HP% is lower, your DEF is raised by 12% (Max 14%) of your base DEF instead. Checked at the start of each of your turns. |
| **Doppelganger** | Stat Boost | Whenever the enemy raises its ATK, DEF, SPD or max HP, or heals, you gain 110% of that amount too. |
| **Harmony** | Stat Boost | 3v3: if every card on your team has a different element, the team gains +10% (Max 12%) ATK, DEF and SPD. 1v1: your lowest base stat gains +25.8% (Max 30.96%), and when your element is effective it deals +15% more damage. |
| **Overload ATK** | Stat Boost | When the battle starts, raise your ATK by 80% (Max 96%) of your base ATK. At the start of each of your turns it drops by 8% of your base ATK, and it keeps dropping below base: the longer the battle, the lower it gets. |
| **Overload DEF** | Stat Boost | When the battle starts, raise your DEF by 80% (Max 96%) of your base DEF. At the start of each of your turns it drops by 8% of your base DEF, and it keeps dropping below base: the longer the battle, the lower it gets. |
| **Catalyst** | Debuff | After each of your hits, each of these can happen on its own: 50% (Max 60%) chance one of your debuffs loses 1 turn (or stack) and the enemy gets 1 turn of it; 50% (Max 60%) chance one of the enemy's debuffs lasts 1 more turn (Burn, Poison, Bleed: +1 stack); 30% (Max 36%) chance one of your buffs lasts 1 more turn; 30% (Max 36%) chance one of the enemy's buffs loses 1 turn (or stack) and you get 1 turn of it. Buffs: timed ATK/DEF, Endurance, timed barriers, debuff immunity, Mirror Coat, Soul Link, timed lifesteal, Regeneration. |
| **Grievous Limiter** | Debuff | When the battle starts, lower the enemy's ATK by 72% (Max 86%) of its base ATK. It gets back 12% of its base ATK at the start of each of your turns until the whole debuff is gone. |
| **Rot** | Debuff | The enemy's healing and lifesteal are 75% (Max 90%) weaker for the whole battle. Every time Rot cuts a heal, you permanently gain ATK equal to 15% (Max 18%) of the healing it stopped. |
| **Celestial Influence** | Control | Start the battle with +40% (Max 48%) Mana Regeneration, while the enemy's Mana Regeneration is reduced by 40% (Max 48%). Every time you or the enemy gain Mana, the enemy takes true damage equal to 100% of the Mana gained. |
| **Silence** | Control | Whenever the enemy uses its active talent, it gets no Mana Regeneration for the rest of that turn and its next 4 turns. Mana from being hit or evading still counts. While it is silenced like that, you take 22.1% (Max 26.52%) less damage (not true damage). |
| **Blackhole** | Special | While this card is in battle, the enemy can't raise its ATK, DEF, SPD or max HP: every stat gain is swallowed. 30% of what it swallows from the enemy goes to you as permanent stats, and you keep 50% of your own stat gains. Stat drops and healing still work. |
| **Chaotic** | Special | While this card is in battle, stat changes are reversed for both sides: anything that would raise ATK, DEF, SPD or max HP lowers it instead, and anything that would lower it raises it. Every time a change is reversed, you heal the amount that was reversed (ATK, DEF and SPD points count like HP stat points; at most 10% of your max HP per change). |
| **Gamble** | Special | At the start of the battle you draw 1 random active and 1 random passive talents that you don't have yet. They work at 60% strength for this battle. |
| **Nothingness** | Special | Does nothing by itself... but any card that gets it from another talent (copied by Mimic, drawn by Gamble, or any other way) instantly takes true damage equal to 30% of its max HP. Mimic can't keep it: every Mimic cast copies it again and pays again. A Mimic on your own side copies this talent instead of an enemy's, and the price is paid by the enemy: 15% (Max 18%) of its max HP as true damage per copy. |
| **Spell Echo** | Special | When you cast an active talent (3v3: any card of your team), 25% (Max 30%) chance to cast it again at once at 40% power for no Mana; every 3rd cast always echoes. Once per turn. |

## Balance notes

Use the **1v1 Talent Matrix** (Test Mode > 1v1 TALENT MATRIX, or *Tools > AniGame > 1v1 Talent Matrix*): every
talent fights every other talent on identical God cards, sides swapping every battle. About 50% is balanced.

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
