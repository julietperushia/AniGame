# Combat

**Source of truth:** `Assets/Scripts/Battle/BattleEngine.cs`, `Assets/Scripts/Battle/StatusEffects.cs`,
`Assets/Scripts/Card/CardRuntime.cs`, `Assets/Scripts/UI/BattleScreen.cs`

Combat is a fully automatic **1v1** fight between your active build slot and the floor's enemy (3v3 team battles
use the same engine: [hidden-location-and-boss.md](hidden-location-and-boss.md#how-a-3v3-battle-works)). The engine is
pure C#: it computes each turn instantly and records events, and `BattleScreen` plays those events back with
animations. See [architecture](../tech/architecture.md#battle-engine).

## Battle flow

```mermaid
flowchart TD
    S[Battle start] --> SH{Strongest Hero buff?<br/>1%}
    SH -->|yes| H50[Enemy loses 50% HP]
    SH --> BS
    H50 --> BS[OnBattleStart talents:<br/>player, then enemy]
    BS --> R[New round<br/>order by SPD<br/>after round 10: healing fatigue]
    R --> EN{Round ≥ 20?}
    EN -->|yes| ENR[Enrage: both +10% base ATK]
    EN --> T1
    ENR --> T1[Turn: first card]
    T1 --> T2[Turn: second card]
    T2 --> END{Someone at 0 HP?<br/>or round 50?}
    END -->|no| R
    END -->|yes| RES[Result]
```

### Turn order

Each round, the card with the higher **SPD** acts first. **Ties go to the player.** Order is recalculated every
round, because talents change speed (`BattleEngine.cs:144`).

### One turn

`BattleEngine.ExecuteTurn`:

1. **Status effects** (`StatusEffects.ProcessStatusEffects`), in this order: Regeneration heal → Burn damage →
   Poison damage (each Burn / Poison tick can miss, and a miss removes every stack) → barrier, immunity, Silence
   and Endurance countdowns → Stun / Freeze / Sleep check. A stunned, frozen or sleeping card skips the rest of
   the turn.
2. **Turn-start talent** (`OnTurnStart`): most passive talents act here.
3. **Active talent**, if the card has one, is not silenced, and has `mana ≥ max(manaCost, maxMana)` (in
   practice, a full bar; Celestial Blessing only needs its own cost). The mana is spent and the talent fires.
   A card with several actives takes turns between them, skipping any that can't be cast any more.
4. **Normal attack.** It always happens, even after a talent fires.
5. **Mana gain** (below).
6. **Timed buffs tick down** (for example Divine Blessing).

### Mana

From `BattleEngine.cs:260`:

| Event | Mana |
|---|---|
| End of your turn, no talent used | `ceil(80 / round) + 20`, × Mana Regen % |
| End of your turn, talent used | 10, × Mana Regen % |
| You are hit by a normal attack | +5 |
| You evade an attack | +5 |

Round 1 gives 100, so an active talent normally fires on the card's **second turn** (later if the enemy
lowered its Mana Regen). After that the bar refills
more slowly: 60 in round 2, 47 in round 3, 40 in round 4, 28 in round 10. Mana Regen starts at 100%, and
Celestial Blessing and Celestial Influence change it.

Things that change the turn mana (the "× Mana Regen %" rows):

| Effect | Mana Regen |
|---|---|
| **Silence** (passive) on the enemy, after you cast | 0 for the rest of that turn and your next 3 turns (the Silence card takes 25% (Max 30%) less damage meanwhile) |
| Your **Burst Barrier** is up | −80% |
| The enemy is asleep from your **Lullaby** (was Sleep) | cut to 80% |

Mana from being hit or evading (+5) is never changed.

## Normal attack

`BattleEngine.NormalAttack`:

1. Attacker's `OnBeforeAttack` talent hook.
2. **Evasion:** the defender dodges with a chance from its evasion **rating**: 75% × (1 − e^(−rating / 75))
   (5 → 4.8%, 50 → 36.5%, never above 75%; `GameRules.EvadeChance`). A dodge deals no damage and gives the
   defender +5 mana. Skill damage (Elemental Strike, Song of Swiftness, Life Sap…) can only be dodged by a card with
   **Counter Stance**, which also strikes back after every dodge. During CRESCENT MOON a **Moonblade** side's attacks
   can't be evaded (and the Moonblade card gets +15% (Max 18%) crit).
3. **Damage** from the formula below, including the element multiplier and crit. A **Werewolf** empowered attack is
   +80% (Max 96%) and heals ALLIES 80% of what it dealt; **Perfect Rhythm** (3v3) adds its stored bonus to the next
   normal attack.
4. **Sleep** (Lullaby): attacks don't wake a sleeping defender, but normal attacks on it deal −60% (5 points less
   per Note the Lullaby consumed).
5. **Endurance:** if the defender has it, the damage is cut (45% with the current asset), and 35% of the blocked
   amount is reflected to the attacker as true damage. The 35% scales with talent power.
6. Defender's `OnTakeDamage` talent hook.
7. After the hit: **Elemental Reaction** marks the defender (a different mark reacts), then lifesteal and the hit
   hooks. After every attack (missed too, not skill hits) a Lunar Phase attacker moves the moon and the Song &
   Chorus Note rules run (`BattleEngine.AfterAnyAttack`).
7. The damage is applied: first the percent reduction (`damageTakenReduction`), then the flat reduction
   (`damageReduction`), minimum 1. A **barrier** (Burst Barrier) absorbs it first; what it can't hold goes on to
   the HP, then the broken barrier explodes on the attacker. This holds for every kind of damage, true damage too.
8. Reflect, then **lifesteal** (the attacker heals `lifesteal %` of the damage dealt).
9. The defender gains +5 mana. Then the attacker's `OnAfterAttack` hook runs.

### Damage formula

From the community Anigame calculator, `BattleEngine.cs:327-350`:

```
damage = (100 × baseATK × currentATK + 638,000) / (87 × DEF)
       × element multiplier
       × (critDamage / 100)   if the crit roll succeeds
```

- `baseATK` is the card's ATK at the start of battle; `currentATK` includes every buff and debuff. ATK
  increases count twice through the product, so ATK buffs are strong.
- The flat 638,000 means even very low ATK still hurts low-DEF targets.
- Every hit deals at least 1 damage.

**Talent damage** that says "X% of a stat" is `stat × X × 10`, so it is on the same ×10 scale as HP
(`DamageCalculator.FromStat`). "Elemental" talent damage then applies the element multiplier.

### Damage types

| Type | Reduced by DEF | Reduced by damage reduction | Examples |
|---|---|---|---|
| Normal / Critical | yes (formula) | yes | Normal attacks |
| Skill | no (already computed) | yes | Elemental Strike, Berserk Strike, Life Sap |
| True | no | no | Balancing Strike, Vengeance, Mana Reaver, Burn, Poison, Bleed, Endurance reflect, recoil |

Burn, Poison, Bleed, reflected damage and recoil are *indirect*: attacker bonuses (Vanguard, Blind's skill fumble),
Mirror Coat and Soul Link ignore them. In team-vs-team 3v3, skill and true damage from a team is ×0.40
(`teamSkillScale`, see [hidden-location-and-boss.md](hidden-location-and-boss.md#how-a-3v3-battle-works)).

## Status effects

From `Assets/Scripts/Battle/StatusEffects.cs`:

| Effect | Applied by | Effect | Lasts |
|---|---|---|---|
| **Burn** | Blaze | 5% (Max 6%) max HP true damage per stack at the start of its turns (max 5 stacks); healing received −80%. Each tick can miss: 10% with one stack, +7% per extra stack (max 38%); **a miss removes every stack** | Until it misses or is removed |
| **Poison** | Poison | 5 + 4% (Max 4.8%) max HP true damage per stack. Each tick can miss: 15% with one stack, +7% per extra stack; **a miss removes every stack** | Until it misses or is removed |
| **Stun** | Paralysis (33% (Max 40%) chance) | Skip the next turn. **DEF −10% permanently** (base DEF too). A failed try still costs the enemy 5% of its base DEF, and the next try has 73% | 1 turn |
| **Freeze** | Frostbite | Skip the next turn and can't evade until then (the chance grows as the target's SPD drops) | 1 turn |
| **Sleep** | Lullaby (was Sleep) | Skip turns, can't evade; attacks don't wake it, normal attacks on it −60%; the caster's Mana Regen is cut to 80% | 2 turns |
| **Blind** | Blind | Each normal attack has a 50% chance to miss; each skill hit a 25% chance to deal −50%. Every miss or evaded attack while blinded: −15 Mana, the caster +10, and true damage = 4% of the caster's ATK | 2 turns |
| **Hypnotize** | Hypnotize | Each stack: 25% (Max 30%) chance to attack itself (65% damage; in 3v3 at the card's full strength); a self-hit removes one stack. With `immuneTurns` 0 (the current asset) it can be hypnotized again at once. Each cast also drains 15 Mana | Until the stacks run out |
| **Mark** | True Sight | Can't evade the marker's attacks or skills; the marker's normal attacks get +30% (Max 36%) crit rate against it. 3v3: only the marking card's attacks and skills use it | 2 turns (its own) |
| **Bleed** | Hemorrhage | Each normal attack the bleeding card makes opens one stack: 3.13% (Max 3.76%) of its max HP as true damage (4 stacks per cast, max 8) | Until the stacks run out |
| **Hex** | Hex | ATK and DEF swapped (base stats too) | **Permanent** until hexed again; Purify doesn't undo it |
| **Silence** | Restricted Instinct | Can't use the active talent; max mana capped at 100. If the enemy has no active talent, the caster heals 5% max HP per enemy passive when it ends | 2 turns |
| **No Mana Regen** | Silence (passive) | No Mana Regeneration after casting an active; meanwhile the Silence card takes 22.1% (Max 26.5%) less damage | That turn + 4 turns |
| **Barrier** | Burst Barrier (4.5% (Max 5.4%) max HP), Guts, Mana Conduit, Protector (20% (Max 24%) max HP, until broken), Damaged Shield (130% (Max 156%) of the HP paid, until broken or cashed in) | Absorbs damage first (excess goes through); a broken Burst Barrier explodes; Burst Barrier's owner has Mana Regen −80% while it's up | Burst Barrier 2 turns |
| **Regeneration** | Regeneration | Heal 5% (Max 6%) max HP per stack (max 3 stacks). Each tick can fail: 10% with one stack, +10% per extra stack; a failed tick heals nothing and removes one stack | Until the stacks run out |
| **Endurance** | Endurance | Normal attacks −40%, 35% (Max 42%) of the blocked damage reflected as true damage (not against Shatter Shield) | 3 turns |
| **Mirror Coat** | Mirror Coat | Skill and true damage taken (not Burn / Poison / Bleed) −35% (Max 42%), 65% (Max 78%) of the blocked part reflected as true damage | 3 turns |
| **Death's Elegy** | Death's Elegy (was Soul Link) | 50% (Max 60%) of the healing it receives also hits the enemy as true damage; 30% of the damage it takes from the enemy is passed on to it. Each time the enemy heals the link consumes 3 Notes, and breaks if the Song has fewer; each hit of the Music adds 1 Note | 3 turns |
| **Element mark** | Elemental Reaction | The element of the last ally hit; a different mark reacts: 4% (Max 4.8%) of max HP true damage, ALLIES heal 50% of it | Until replaced |
| **Requiem** | Requiem | Every time it takes damage it takes extra elemental damage: 5% (Max 6%) of the marking card's ATK, +1% per Note the cast consumed | 3 turns (its own) |
| **Charged** | Charge Strike | Next normal attack ×2.5, can't be evaded; until it lands, damage taken −20% (3v3: the charging card's own next attack) | Until it attacks |
| **Timed lifesteal** | Guts, Blood Pact | +39% (Guts) / +30% (Max 36%) (Blood Pact) lifesteal; in 3v3 it belongs to the talent's own card | 3 turns |
| **Soaked** | Elemental Fury (Water) | Healing received −80% | 2 turns |
| **Form** | Sword & Shield | ATTACKING: damage dealt and taken +50%, a hit taken has 20% (Max 24%) to switch to DEFENDING first. DEFENDING: dealt and taken −50%, the team's attacks and skills have 20% (Max 24%) to switch to ATTACKING first. Random at the start; switches after every normal attack of the Sword & Shield card | The whole battle |
| **Timed buff** | Divine Blessing | +30% (Max 36%) ATK and DEF of base | First 5 turns |

The numbers in this table are the current values on the talent assets; [talents.md](talents.md) and
`Docs/talents.csv` list them all.

Percentages marked as scaling grow with the caster's [talent power](talents.md#rarity-scaling).

## Ending a battle

| Condition | Engine result | Shown as | Rewards |
|---|---|---|---|
| Enemy at 0 HP | PlayerWon | VICTORY / FLOOR CLEARED | Full victory rewards |
| Player at 0 HP | EnemyWon | DEFEAT | Returning Heroes stamina only |
| Both at 0 HP in the same action | Draw | **Counted as a victory** (`BattleScreen.cs:209`) | Full victory rewards |
| Round limit reached (50 at HP ×10) | Draw | TIME UP (a defeat) | Returning Heroes stamina only |
| A draw (either kind) with **Final Countdown** on one side only | that side wins (`BattleEngine.Finish`) | VICTORY / DEFEAT | As a win / defeat |

- **Enrage:** from round **20**, at the start of every round, both living fighters gain +10% of base ATK. It
  stacks, so long fights end quickly. The round limit and the enrage start scale with the HP multiplier
  (×20 → round 100 and 40; `GameBalance.asset`). No enrage at all while a **Final Countdown** card is in the battle.
- **Weather** (15 Dec 2026: Weatherstorm, Sandstorm, Heatwave, Tsunami, Deforestation, Solar Eclipse, Lunar Eclipse):
  at the start of every round both sides take true damage, 3% of max HP (3v3: 1% of each card's own max HP) + 2% per
  Weather Forecast stack (one per weather card in the battle). Cards of the weather's element are immune, cards of the
  element it beats take +50% (`victimMultiplier` 1.5, shared by the series; double until 15 Dec). The weather card
  becomes that element for good and can't be hit super-effectively. Each weather's element flashes in the middle of
  the screen (50% opacity, then fades) when it hits.
  Several weathers all hit (`WeatherTalent.TickRound`).
- **Ironclad:** no single hit takes more than 15% of max HP. **Tax Collector:** the enemy's actives cost 30% more Mana
  (1v1: its bar grows to hold it) and the extra goes to the collector (`BattleEngine.CostWithTax`). **Time Dilation:**
  timed buffs last ×2 on its side and ×0.5 on the other (`CardRuntime.BuffTurns`). **Knight** (was Thief): its card's
  normal attacks ignore barriers and damage reduction and steal barriers; its teammates' hits give the enemy a small barrier.
- **The moon** (Lunar Phase series): NEW MOON → CRESCENT → FULL MOON → CRESCENT, one step per attack of a Lunar Phase,
  Dark or Light card (only when a Lunar Phase talent is in the battle). Lunar Phase cards are Dark for good and can't be
  hit super-effectively (weather included). NEW MOON: Moon Priestess heals ALLIES 8% (Max 9.6%). FULL MOON: Moon
  Priestess's side takes 5% (Max 6%) less damage; Werewolf's Blood stacks become empowered attacks; Blood Pact costs no
  HP. CRESCENT: Moonblade (above); Blood Pact's buff lasts 1 more turn. While Blood Pact's buff is on, ALLIES' Mana
  Regeneration is −80% and it can't be cast again.
- **The Song** (Song & Chorus series): each side's bar of Notes, no limit. Notes come from: a slower card's normal
  attack (Song of Swiftness, 30% chance of +1), any card skipping a turn or evading (Lullaby, +2), any card's stat
  change (Harmony: +1, or +2 when ALLIES gain), an ALLY taking damage (Requiem, 50% chance of +1), the Music hurting the
  enemy (Death's Elegy, 50% chance of +1), every normal attack (Perfect Rhythm 1v1, 15% chance of +1), and 3 per Song & Chorus talent in the battle at the start (Perfect
  Rhythm). Consumed by Song of Swiftness (+1% of SPD each), Lullaby (up to 12), Requiem (+1% of ATK each) and Death's
  Elegy (3 per enemy heal). Read without consuming: Harmony 1v1 (+1% effective-hit bonus each), Perfect Rhythm 1v1
  (+5% damage each). Perfect Rhythm 3v3: a consume of 2+ Notes gives 1 back and +5% (Max 6%) to the next normal attack.
- **Yin & Yang:** the Balance meter (−5 YIN .. +5 YANG) moves 1 per landed normal attack of a Light (YANG) or Dark
  (YIN) card. Start of every round: **Sun's Grace** heals ALLIES 1% (Max 1.2%) of max HP, 5% (Max 6%) at YANG +3 or
  more; **Shadow's Grip** takes 2% (Max 2.4%) of the ENEMIES' current DEF, 5% (Max 6%) at YIN −3 or less.
  **Equilibrium:** while the meter is −1..+1, ALLIES take 15% (Max 18%) less and deal 10% (Max 12%) more. **Taiji:**
  flips the meter (YIN 3 → YANG 3) and deals 10% (Max 12%) of ATK +2% per point converted.
- **Combo:** THIS CARD's landed normal attacks put 1–3 Combo Marks on the enemy (hidden passive); the cast deals 5%
  (Max 6%) of ATK +3% per Combo Mark, then removes them.
- **Chess:** a **Pawn** card deals −50% damage and gets a barrier of 100% (Max 120%) of what it deals; at the start of
  its 7th own turn it becomes a **Queen** (+50% (Max 60%) of its base ATK, DEF, SPD and max HP; the cut and barrier
  end). **Rook:** −12% of the card's current SPD, +1 (Max 1.2) ATK and DEF per point; while that card is the slowest in
  the battle ALLIES take 8% (Max 9.6%) less damage. **Bishop:** the enemy's fastest card loses 8% (Max 9.6%) of its
  current ATK and DEF, ALLIES' slowest card gains them. **King:** each cast becomes a random piece (Rook and Bishop
  cast at once, Knight held) until the next cast. If YOUR TEAM has a King and a Queen (1v1: the card's own promoted
  Pawn), the King castles at once: it keeps the 3 pieces for good (Knight always on, every cast makes both moves).
  1v1 also has a 10% (Max 12%) chance to castle on each cast; 3v3 has no random castling.
- **Mecha Suit:** the team's max HP is split into 3 parts; the first hit that crosses a line stops on it (the rest
  of that hit is lost) and the line is gone for the battle (`CardRuntime.ApplyHpDamage`).
- **Backfire:** the enemy's debuffs on the Backfire side (stat drops too) land on the enemy instead
  (`StatusEffects.Aim`, bounced stat drops in `BattleEngine.ApplyStatRules`). It doesn't take the enemy's buffs.
- **Healing fatigue:** after round **10**, all healing received drops by 5% more every round (−50% in round 20,
  none from round 30), so healing talents can't stall forever (`GameRules.HealingMultiplier`,
  `GameBalance.asset`).
- **Second Wind** (buff): the first time the player would die, a 1% chance to stand back up with 1 HP.
- After a defeat, the result screen suggests a counter element and the next upgrade to try.

## Speed and randomness

- Playback speed is **1× or 1.5×** (Dec 2026; was 1×/2×/4×), saved as `battleSpeed` 1 or 2 (old 2/4 saves play
  at 1.5×). **SKIP was removed** (button and Space key). Auto-battles keep running when the window loses focus
  (Run In Background is enabled by the setup tool).
- **PAUSE** (the old SKIP button; also BACK and Escape during a fight) opens `BattlePauseMenu`: the fight stops
  (`BattlePause.Paused` stops `PausableWait` and the event loop), the battle log can be scrolled, and RESUME /
  RETRY / EXIT. A paid fight asks twice and warns that its stamina is lost (a retry pays again); NPC and test
  fights are free. Leaving counts as neither a win nor a loss.
- **LOC 80 and later**: campaign floor enemies get **+10%** HP, ATK, DEF and SPD (`GameRules.EnemyStatScaleFor`,
  shown in POWER). Hidden Location cards and bosses don't (they scale with `MaxStat`).
- Battle randomness goes through `BattleRandom` and can be seeded (`new BattleEngine(player, enemy, seed)`),
  which makes balance simulations repeatable.
