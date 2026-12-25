using UnityEngine;
using System.Collections.Generic;

/// <summary>What kind of damage was dealt (drives popup colours and log text).</summary>
public enum DamageKind
{
    Normal,
    Critical,
    Skill,
    True,
    Burn,
    Poison,
    Reflect,
    Recoil,
    Bleed
}

/// <summary>
/// In-battle state of one card. Created from a <see cref="Card"/> asset plus the owner's level/evolution.
/// All HP changes go through TakeDamage / TakeTrueDamage / Heal so the battle log (and the UI) see them.
/// </summary>
public class CardRuntime
{
    public Card baseCard;          // character art / name (may be null for a missing key)
    /// <summary>Main talent (the first of <see cref="talents"/>).</summary>
    public Talent talent;
    /// <summary>Every talent this card has in battle: God cards have an active + a passive; Gamble and Mimic add more.</summary>
    public readonly List<Talent> talents = new List<Talent>();
    readonly Dictionary<Talent, float> talentScale = new Dictionary<Talent, float>();
    int nextActive;
    /// <summary>The other fighter (set by the battle engine).</summary>
    public CardRuntime opponent;

    // ---- 3v3 teams: this runtime is the team's shared pool (HP, ATK, DEF, mana, evasion, statuses)
    /// <summary>The cards of this team (null in 1v1).</summary>
    public List<TeamMember> members;
    /// <summary>The card acting right now (3v3).</summary>
    public TeamMember currentMember;
    public string nameOverride;
    public int baseCrit = 5, baseCritDamage = 135;
    readonly Dictionary<Talent, TeamMember> talentOwner = new Dictionary<Talent, TeamMember>();
    public bool IsTeam => members != null && members.Count > 0;
    /// <summary>3v3: the team's starting mana pool (100 per card, more for 200-mana actives).</summary>
    public int basePool = 100;

    public CardRarity rarity;
    public CardElement element;
    /// <summary>Talent strength multiplier from rarity (1.0 at Common ... 1.2 at God).</summary>
    public float talentPower = 1f;
    public CardInstance instance;  // set for the player's card
    public BuildData build;        // set for the player's card
    public bool isPlayer;

    // Strength of status effects this card currently suffers / owns (set by the talent that applied them)
    public float burnPercent = 0.05f;
    public float poisonPercent = 0.05f;
    public float regenPercent = 0.075f;
    public float enduranceReflect = 0.35f;

    public int baseMaxHealth;
    public int maxHealth;
    public int health;

    public int baseAttack;
    public int baseDefense;
    public int baseSpeed;

    public int attack;
    public int defense;
    public int speed;

    public int mana;
    public int maxMana = 100;
    /// <summary>Mana regeneration in percent. 100 = normal gain, 140 = +40% (Celestial Influence).</summary>
    public int manaRegen = 100;

    // Status Effects
    public int burnStacks;
    public int poisonStacks;
    public int poisonTurns; // Tracks how many turns poison has been active (for miss chance)
    public bool isStunned;
    public int silenceTurns;
    public int regenerationStacks;
    /// <summary>The talents that put the Burn / Poison / Bleed / Regeneration on this card (saved battle logs only).</summary>
    public Talent burnSource, poisonSource, bleedSource, regenSource, hypnoSource;
    public bool hasEndurance;
    public int enduranceTurns;

    // Combat modifiers
    public int lifesteal;   // percent of normal-attack damage healed back
    public int critRate;
    public int critDamage;
    public int evasion;     // evasion RATING (no limit); real chance = GameRules.EvadeChance(evasion), max 75%
    public bool critIgnoresEvasion; // Precision: critical hits can't be evaded

    // ---- New statuses (talent pack 2)
    public int shield;               // Burst Barrier: absorbs damage first
    public int shieldTurns;
    public int shieldBurst;          // true damage dealt to the opponent when the shield breaks
    public Talent shieldBurstSource, shatterSource; // the talents behind the barrier blast / Shatter Shield heal (saved battle logs only)
    public int debuffImmuneTurns;    // Purify
    public float debuffResistChance; // Gigantify: chance to shrug off each debuff
    public bool frozen;              // Frostbite: skips the next turn
    public int sleepTurns;           // Sleep: skips turns until hit
    public int blindTurns;           // Blind: chance to miss each normal attack
    public int blindMissChance = 50;
    public int hexTurns;             // Hex: 1 while ATK and DEF are swapped (permanent until hexed again)
    public int hypnoStacks;          // Hypnotize: chance per stack to hit itself
    public int hypnoImmuneTurns;
    public int hypnoChancePerStack = 20;
    public float hypnoSelfDamage = 0.5f;
    public int hypnoImmuneAfter = 2;
    public float sleepDamageCut = 0.3f;   // Sleep: normal attacks on this sleeping card deal this much less (0.3 = -30%)
    public float sleepCasterRegen = 0.5f; // Sleep: the opponent's Mana Regeneration multiplier while this card sleeps
    public int poisonFlat = 5;           // Poison: flat damage per tick
    public int poisonMissBase = 15;      // Poison: chance (%) a tick misses with one stack; a miss removes every stack
    public int poisonMissPerStack = 5;   // Poison: miss chance added per stack after the first
    public int burnMissBase = 15;        // Burn: same rule as Poison
    public int burnMissPerStack = 5;
    public float shieldManaRegen = 1f;   // Burst Barrier: Mana Regeneration multiplier while the barrier is up (0.5 = half)
    public float enduranceReduction = 0.65f; // Endurance: normal attack damage blocked
    public float silenceManaMultiplier = 1f; // Silence talent: mana gain multiplier while silenced
    public float healTakenMultiplier = 1f; // Rot: healing and lifesteal received
    public CardRuntime rotSource;          // Rot: the card whose Rot weakens this card's healing (gains ATK from it)
    public Talent rotTalent;
    public float rotAtkShare;              // Rot: ATK the Rot card gains per point of healing it stopped (0.05 = 5%)
    public int manaBlockTurns;             // Silence (passive): no Mana Regeneration while > 0 (counts down at the end of this card's turns)
    public float silenceGuard;             // Silence (passive): less damage taken while the opponent has no Mana Regeneration (0.25 = 25%)
    public float greedyPercent;      // Greedy: share of the opponent's healing that heals this card instead
    public float doppelgangerPercent;// Doppelganger: share of the opponent's stat gains and heals copied
    public bool gutsReady;           // Guts: survive one lethal hit
    public int gutsHp = 1;
    public int gutsAtkBonus = 30;
    public int gutsTurns = 3;
    public float damageStoreRate;    // Death's Dance: part of the damage taken is stored instead
    public int storedDamage;
    public float defIgnore;          // Piercing Edge: part of the enemy DEF ignored
    public float reductionPierce;    // Piercing Edge: share of the enemy's damage reduction ignored (0.5 = half)
    public float slayerPercent;      // Slayer: + enemy CURRENT HP per attack
    public float infernusPercent;    // Infernus: part of attack damage dealt as true damage
    public float infernusHeal;
    public int momentumStacks;       // Momentum
    public float momentumPerStack;
    public int momentumMax = 5;
    public float hasteChance;        // Haste: extra attack when faster
    public bool counterStance;       // Counter Stance: hit back after evading
    public float counterDamage = 0.4f;
    public bool chargeStrikeReady;   // Charge Strike: next attack xN, can't be evaded
    public float chargeStrikeMultiplier = 3f;
    public bool chargeStrikeUnevadable = true;
    public bool skipAttackThisTurn;
    public string skipAttackText;    // why the attack is skipped (null = Charge Strike's "charges up")
    public int regenMissBase = 10;   // Regeneration: chance (%) a tick misses with one stack; a miss removes 1 stack
    public int regenMissPerStack = 10;
    public bool chargeAttackPassive; // Charge Attack: store attacks while above a HP threshold
    public float chargeAttackThreshold = 0.3f;
    public int chargeAttackMax = 4;
    public float chargeAttackRelease = 1.3f;
    public int chargeStored;
    public int chargeCount;
    public string skipReason;

    // ---- Talent pack 3 (Dec 2026)
    public int markedTurns;              // True Sight: the opponent's attacks and skills can't be evaded (counts down at the end of this card's turns)
    public int markCritBonus;            // True Sight: crit rate (%) the opponent's normal attacks gain against this card
    public int lifestealTimed;           // Guts / Blood Pact: extra lifesteal (%) for lifestealTurns of this card's turns
    public int lifestealTurns;
    public int bleedStacks;              // Hemorrhage: each normal attack this card makes opens one stack (bleedPercent of its max HP)
    public float bleedPercent = 0.03f;
    public int blindManaLoss;            // Blind: Mana the blinded card loses on every miss...
    public int blindManaGain;            // ...Mana its opponent gains...
    public int blindMissDamage;          // ...and the true damage it takes
    public int blindSkillCutChance;      // Blind: chance (%) each skill hit of the blinded card deals less
    public float blindSkillCut;
    public float chargeGuard;            // Charge Strike: damage taken cut while charged
    public int mirrorCoatTurns;          // Mirror Coat: skill / true damage cut, part of the blocked damage reflected
    public float mirrorCoatCut;
    public float mirrorCoatReflect;
    public int soulLinkTurns;            // Death's Elegy (was Soul Link): healing received also hurts the opponent; part of the damage taken is passed on
    public float soulLinkHeal;
    public float soulLinkShare;
    public float vanguardPer5;           // Vanguard: bonus damage per 5 SPD the opponent has above this card
    public float vanguardCutPer5;        // Vanguard: damage reduction per 5 SPD
    public float vanguardMax;
    public float vanguardCutMax;
    public float shatterBonus;           // Shatter Shield: extra damage dealt to barriers (1 = +100%)
    public bool suppressReflect;         // Shatter Shield: the opponent's Endurance reflect and Thorns don't hurt this card
    public float shatterHeal;            // Shatter Shield: heal this part of every damage blocked (barrier, Endurance, Thorns, Mirror Coat)
    public float purifyBlockAtk;         // Purify: permanent ATK (part of base ATK) for every debuff blocked while immune
    public int purifyBlockMana;
    public float purifyBlockHeal;
    public int pendingAttack;            // ATK earned while the stat rules run (added right after them)
    public float celestialManaDamage;    // Celestial Influence: damage to the opponent per Mana either side gains (x HP multiplier / 10)
    public float manaConduitHeal;        // Mana Conduit: heal (part of max HP) per 20 Mana gained
    public int manaConduitStore;
    public int gutsLifesteal;            // Guts: lifesteal (%) gained with the ATK bonus
    public float gutsBarrier;            // Guts: barrier (part of max HP) when there is no Burn / Poison to remove
    public float harmonyElementBonus;    // Harmony (1v1): extra element advantage
    public float powerMultiplier = 1f;   // Spell Echo: the echoed talent fires at a share of its power
    public float turnManaShare;          // Flurry: this turn's Mana is this share of a no-skill turn's Mana (0 = normal rule)
    public bool hittingSelf;             // the damage being taken now comes from this card itself (Hypnotize, Nothingness)
    public bool lastAttackLanded;        // the last attack reached the damage step (not missed / evaded)
    public bool fullScale;               // 3v3: what this card deals / heals now is already in proportion (no team talent scale)
    public int pendingChaoticHeal;       // Chaotic: healing earned while the stat rules run (healed right after them)
    public TeamMember chargeOwner;       // 3v3: Charge Strike's charged attack belongs to the card that charged
    public TeamMember markOwner;         // 3v3: True Sight's mark (crit, no evading) works for the card that marked
    // 3v3 scope (Dec 2026): passives that stay with their own card, or work weaker for its allies
    public TeamMember infernusOwner;       // Infernus: full effect on this card's attacks...
    public float infernusAllyShare = 0.5f; // ...its allies' attacks get this share and don't heal
    public TeamMember vanguardOwner;       // Vanguard: this card's SPD is compared with the enemy's
    public TeamMember shatterOwner;        // Shatter Shield: allies' hits get a share of the barrier bonus
    public float shatterAllyShare = 0.5f;
    public TeamMember gutsOwner;           // Guts: the ATK and lifesteal go to this card
    public TeamMember purifyOwner;         // Purify: the ATK reward goes to this card
    public int stance;                     // Sword & Shield: 0 none, 1 Attacking, 2 Defending (the whole team)
    public TeamMember stanceOwner;         // ...switches after this card's normal attacks
    public float stanceBoost = 0.5f;       // Attacking: +50% damage dealt and taken; Defending: -50%
    public float stanceFlip = 0.2f;        // chance a hit switches the form first
    public bool backfire;                  // Backfire: the enemy's debuffs bounce back, its buffs come to this side
    public bool finalCountdown;            // Final Countdown: no enrage while it is in battle; a draw is a win for this side
    public int mechaParts;                 // Mecha Suit: max HP split into this many parts...
    public int mechaBroken;                // ...bit k set = the line at k/parts of max HP is already broken
    public bool elementLocked;             // Weather talents (1v1): the card keeps its weather element (Prism Shift can't change it)
    public bool ignoreWeakness;            // Weather talents (1v1): enemy element advantage (and weather double damage) can't hurt it
    public float hitCap;                   // Ironclad: no single hit takes more than this part of max HP
    public float manaTax;                  // Tax Collector (set on the taxed card): its actives cost this much more...
    public CardRuntime taxCollector;       // ...and the extra Mana goes to this card
    public int taxBarExtra;                // 1v1: room the Mana bar got to hold the tax
    public bool timeDilation;              // Time Dilation: own timed buffs last twice as long, the enemy's half as long
    public int woundTurns;                 // Elemental Fury (Water): healing received is cut...
    public float woundCut;                 // ...by this much
    public bool thief;                     // Knight (was Thief): its card's normal attacks ignore barriers and damage reduction and steal barriers...
    public TeamMember thiefOwner;          // ...(3v3: that card's); TEAMMATES' attacks give the enemy a barrier of this share of the damage
    public float thiefShieldShare = 0.1f;
    public bool bypassDefenses;            // set while a Knight hit lands: no barrier, no damage reduction

    // ---- talent series (Dec 2026)
    public int notes;                      // Song & Chorus: Notes in this side's Song (no limit)
    public int moonSeen = -1;              // Lunar Phase: the battle's moon step (-1 = no moon in this battle), for the status chip
    public float attackBoost;              // the attack being made: extra damage (Werewolf), set in OnBeforeAttack, used once
    public float attackDrain;              // the attack being made: ALLIES heal this part of the damage dealt (Werewolf)
    public float rhythmNextBoost;          // Perfect Rhythm (3v3): extra damage on ALLIES' next normal attack
    public float rhythmPerNote;            // Perfect Rhythm (1v1): extra damage per Note in the Song
    public float harmonyPerNote;           // Harmony (1v1): extra effective-hit bonus per Note in the Song
    public int soulLinkNoteCost;           // Death's Elegy: Notes the link consumes each time the enemy heals (0 = old rule: it breaks)
    public int soulLinkNoteGain;           // Death's Elegy: Notes added when the Music damages the enemy...
    public float soulLinkNoteChance = 1f;  // ...with this chance
    public float equilibriumGuard;         // Equilibrium (Yin & Yang): while the Balance is -1..+1, ALLIES take this much less damage...
    public float equilibriumBoost;         // ...and deal this much more
    public int equilibriumRange = 1;       // ...the Balance range that counts (1 = -1..+1)
    public int comboMarks;                 // Combo: Combo Marks on this side (added by the enemy Combo card's normal attacks)
    public int bloodPactTurns;             // Blood Pact (Lunar Phase): its buff is on (no new cast, less Mana Regeneration)...
    public float bloodPactRegenCut;        // ...Mana Regeneration cut while it lasts (0.8 = -80%)
    public bool hasMark;                   // Elemental Reaction: an element mark is on this side...
    public CardElement mark;               // ...of this element
    public ElementalReaction reaction;     // Elemental Reaction on this side (its numbers)...
    public TeamMember reactionOwner;       // ...3v3: the card whose attacks leave random marks
    public float moonGuard;                // Moon Priestess: ALLIES take this much less damage during FULL MOON
    public bool moonbladeSight;            // Moonblade: during CRESCENT MOON the enemy can't evade ALLIES' attacks...
    public int moonbladeCrit;              // ...and the Moonblade card gets this crit rate
    public TeamMember moonbladeOwner;
    public float pawnCut;                  // Pawn: THIS CARD deals this much less damage...
    public float pawnBarrier;              // ...and gets a barrier of this part of what it deals (both 0 once it is a Queen)
    public TeamMember pawnOwner;
    public bool hasQueen;                  // a Pawn of this side promoted (3v3: the King castles)
    public TeamMember queenMember;
    public float rookGuard;                // Rook (or a King holding it): ALLIES take this much less damage while that card is the slowest in the battle
    public TeamMember rookOwner;
    public int requiemTurns;               // Requiem (on the marked card): extra elemental damage whenever it takes damage...
    public float requiemPercent;           // ...this part of the caster's ATK...
    public CardRuntime requiemSource;      // ...from this fighter...
    public TeamMember requiemOwner;        // ...(3v3: this card's own ATK and element)
    // ---- Attacking Shield (Dec 2026): ALLIES' ATK counts as DEF (ATK shows 0); attacks and ATK-based talents use DEF, x(1 - cut)
    public bool atkToDef;
    public float atkToDefCut;
    // ---- Four Symbols (Dec 2026): awakened guardians
    public bool dragonAwake;               // Azure Dragon: ALLIES' first attack each round can't miss and slows the enemy...
    public int dragonRound = -1;           // ...the round that first attack was already made
    public float dragonSlow;               // ...permanent SPD cut on the enemy (part of its base SPD)
    public Talent dragonSource;
    public float tortoiseDef;              // Black Tortoise: all DEF x(1 + this), now and later
    public bool defLocked;                 // Black Tortoise (on the enemy of the awakened card): it can't increase its DEF
    // ---- Solar System (Dec 2026): planets orbit; 2+ completing in the same round = Planetary Alignment
    public List<SolarSystem.Orbit> orbits; // this side's planets (null = none)
    public bool sunCore;                   // Sun Core: planets orbit 1 round faster...
    public float sunAlign;                 // ...and Alignment gives this instead of the series' bonus
    public int alignRound = -1;            // the last round this side aligned
    public float alignStat;                // +all stats (ATK, DEF, SPD) for the aligned round (cleared at the next round)
    public int mercuryStacks;              // Mercury: SPD stacks...
    public float mercuryBoost;             // ...at max stacks ALLIES deal this much more damage
    public int cloudBurn;                  // Venus: Burn stacks the ENEMIES get when the barrier breaks...
    public float cloudBurnChance = 1f;     // ...with this chance (40%)
    public Talent cloudSource;
    public int marsCrit;                   // Mars: crit rate for the round it fired...
    public int marsRound = -1;
    public TeamMember marsOwner;           // ...(3v3: that card's attacks)
    public int saturnRings;                // Saturn: each ring cuts one normal attack...
    public float saturnAbsorb;             // ...by this much...
    public float saturnAccel;              // ...and a fading ring may speed Saturn's orbit up by 1 round
    public Talent saturnSource;

    // ---- Alchemy (Dec 2026): the side's pouch of ingredients (null = no Alchemy talent), brewed at 3
    public List<int> pouch;                // Ingredient values, in the order they came
    public float mineralsBoost;            // Minerals Potion: the next normal attack that lands deals this much more...
    public int mineralsBurn;               // ...and inflicts this many Burn stacks (like Blaze)
    public float mineralsBurnPower = 1f;   // rarity strength of that Burn
    public int pigmentAttacks;             // Pigments Potion: attacks still to make
    public bool pigmentBusy;               // ...while they are being made
    public int metalloidCast = -1;         // the skill cast that last gave Metalloids (one per skill)

    // ---- Poker Hand (Dec 2026): the side's hand of playing cards (null = no Poker Hand talent)
    public List<int> pokerHand;            // cards 0..51 (rank = c % 13, 2..A; suit = c / 13)
    public bool pokerJoker;                // Joker: a wild card that stays in the hand
    public float pokerBonus;               // the next normal attack of a Poker Hand card deals this much more (0.5 x Score)
    public string pokerBonusHand;          // ...and the hand that gave it

    // ---- Overflow / Underdog / Adaptation / Ricochet (Dec 2026)
    public float overflowShare;            // Overflow: this much of the healing above max HP becomes a barrier...
    public float overflowCap;              // ...up to this much of max HP
    public float underdogShare;            // Underdog: share of the ENEMIES' bigger ATK or DEF lead gained...
    public int underdogAtk, underdogDef;   // ...as ATK (their DEF leads) or DEF (their ATK leads), updated every round
    public float adaptPer;                 // Adaptation: less damage per stack of the attacking element...
    public int adaptMax;                   // ...up to this many stacks per element...
    public float adaptChance;              // ...and each own attack may add a stack of a random element
    public int[] adaptStacks;
    public float ricochetMul;              // Ricochet: any missed attack -> a follow-up attack at this much damage
    public TeamMember ricochetOwner;

    /// <summary>Pawn: THIS CARD is the one dealing the damage now (1v1: always).</summary>
    public bool PawnActing => (pawnCut > 0f || pawnBarrier > 0f) && (!IsTeam || pawnOwner == null || currentMember == pawnOwner);
    int damageRound = -1, damageThisRound, damageLastRound; // Echo of Pain: HP lost this round and the round before

    // Battle Log Analyzer (Dec 2026): what the fighter had when the battle began (saved logs, the web Battle Simulator)
    public List<string> startTalents;      // talent names before any battle-start talent ran (Gamble and Mimic add more later)
    public int startEvasion = -1, startLifesteal, startCrit = -1; // startCrit: with Head Hunter's +crit (baseCrit is without)
    public CardElement? startElement;     // element when the battle began (Prism Shift, Sun's Grace... change it)

    // Player buffs (set by PlayerProfile.ApplyCombatBuffs)
    public float secondWindChance;   // revive with 1 HP once
    public bool secondWindUsed;
    public float strongestHeroChance; // enemy starts at 50% HP

    public float healingBonus = 0f;
    public float healingReduction = 0f; // From Burn effect
    public int damageReduction = 0;          // flat damage removed from every non-true hit
    public float damageTakenReduction = 0f;  // percent (0.05 = 5%) removed from every non-true hit

    public int lastDamageDealt;
    public bool lastAttackWasCrit;

    // Buff system
    public int bonusAttack;
    public int bonusDefense;
    public int buffTurnsLeft;

    // Talent state storage (per-instance, not shared)
    private readonly Dictionary<string, object> talentState = new Dictionary<string, object>();

    // Computed properties
    public float healthPercent => maxHealth > 0 ? (float)health / maxHealth : 0f;
    /// <summary>Planetary Alignment: +all stats for the aligned round.</summary>
    float AlignMul => alignStat > 0f ? 1f + alignStat : 1f;
    /// <summary>ATK. Attacking Shield: the DEF stat (ATK included) with its damage cut, so every ATK-based talent uses DEF.</summary>
    public int TotalAttack => atkToDef
        ? Mathf.Max(1, Mathf.RoundToInt(TotalDefense * (1f - Mathf.Clamp01(atkToDefCut))))
        : Mathf.Max(1, (alignStat > 0f ? Mathf.RoundToInt((attack + bonusAttack) * AlignMul) : attack + bonusAttack) + underdogAtk);
    /// <summary>DEF. Attacking Shield adds the ATK; Black Tortoise x(1 + its bonus); an enemy's awakened Black Tortoise stops every increase.</summary>
    public int TotalDefense
    {
        get
        {
            int raw = defense + bonusDefense + (atkToDef ? attack + bonusAttack : 0);
            int underdog = defLocked ? 0 : underdogDef + (atkToDef ? underdogAtk : 0); // Underdog (an increase: Black Tortoise's lock stops it)
            if (defLocked || (tortoiseDef <= 0f && alignStat <= 0f)) return Mathf.Max(1, raw + underdog);
            return Mathf.Max(1, Mathf.RoundToInt(raw * (1f + Mathf.Max(0f, tortoiseDef)) * AlignMul) + underdog);
        }
    }
    /// <summary>ATK as the card shows it (Attacking Shield: always 0).</summary>
    public int ShownAttack => atkToDef ? 0 : TotalAttack;
    public int TotalSpeed => Mathf.Max(1, alignStat > 0f ? Mathf.RoundToInt(speed * AlignMul) : speed);
    /// <summary>Lifesteal of normal attacks: permanent + timed (Guts, Blood Pact).</summary>
    public int TotalLifesteal => lifesteal + lifestealTimed;
    public bool IsAlive => health > 0;
    public string DisplayName => !string.IsNullOrEmpty(nameOverride) ? nameOverride : baseCard != null ? baseCard.DisplayName : "???";
    /// <summary>Attacking element: the acting card's element in 3v3.</summary>
    public CardElement Element => currentMember != null ? currentMember.element : element;
    /// <summary>Crit of the attack being made: in 3v3 the acting card's own crit plus the team's crit buffs.</summary>
    /// <remarks>3v3 (Dec 2026): crit from an active talent (Precision) stays on the card that cast it (<see cref="TeamMember.bonusCrit"/>);
    /// passives and global buffs (team critRate / critDamage) count for every card.</remarks>
    public int ActingCritRate => Mathf.Clamp((currentMember != null ? currentMember.critRate + currentMember.bonusCrit + (critRate - baseCrit) : critRate) + MarsCrit, 0, 100);
    /// <summary>Mars (Solar System): crit for the round it fired (3v3: that card's attacks).</summary>
    int MarsCrit => marsCrit > 0 && BattleLog.Current != null && BattleLog.Current.Round == marsRound && (marsOwner == null || currentMember == null || currentMember == marsOwner) ? marsCrit : 0;
    public int ActingCritDamage => currentMember != null ? currentMember.critDamage + currentMember.bonusCritDamage + (critDamage - baseCritDamage) : critDamage;
    /// <summary>Precision's evasion pierce: the team's (passive / 1v1) or the acting card's own (3v3 active).</summary>
    public bool ActingCritIgnoresEvasion => critIgnoresEvasion || (currentMember != null && currentMember.critIgnoresEvasion);
    /// <summary>Lifesteal of the attack being made: the fighter's plus the acting card's own timed lifesteal (3v3 Blood Pact).</summary>
    public int ActingLifesteal => TotalLifesteal + (currentMember != null ? currentMember.lifestealTimed : 0);
    /// <summary>SPD of the acting card (3v3) or of this fighter.</summary>
    public int ActingSpeed => currentMember != null ? currentMember.Speed(this) : TotalSpeed;
    /// <summary>Name for the log: "Card (Team)" in 3v3.</summary>
    public string ActorName => currentMember != null ? currentMember.name : DisplayName;
    public int Tier => GameRules.Tier(rarity);

    CardRuntime() { }

    /// <summary>Floor enemy: the sheet's stats (already scaled by POWER; +10% from LOC 80), its own element and talent.</summary>
    public CardRuntime(Card card)
    {
        baseCard = card;
        talent = card.talent;
        AddTalent(card.talent);
        AddTalent(card.talent2);
        rarity = card.rarity;
        element = card.element;
        talentPower = GameRules.TalentPower(Tier);
        float s = GameRules.EnemyStatScaleFor(card);
        // card.health is stored x10 (sheet HP x 10): rescale it to the current HP multiplier
        SetBaseStats(Mathf.RoundToInt(card.health / 10f * GameRules.HpMultiplier * s), Mathf.RoundToInt(card.attack * s),
                     Mathf.RoundToInt(card.defense * s), Mathf.RoundToInt(card.speed * s));
        mana = Mathf.Max(0, card.mana);
        maxMana = card.maxMana > 0 ? card.maxMana : 100;
        critRate = card.critRate;
        critDamage = card.critDamage > 0 ? card.critDamage : 135;
        evasion = card.evasion;
    }

    /// <summary>Player card from a build: (Base 100 + Roll) x rarity multiplier, build element and talent.</summary>
    public static CardRuntime ForBuild(CardInstance card, BuildData build)
    {
        var db = CardDatabase.Instance;
        var rt = new CardRuntime
        {
            instance = card,
            build = build,
            baseCard = PlayerProfile.Art(card, build), // the player's own character (or the picture given to this copy)
            rarity = card.rarity,
            element = build.element,
            talent = db != null ? db.FindTalent(build.talent) : null,
            nameOverride = string.IsNullOrWhiteSpace(build.name) ? null : build.name, // the name the player gave this copy
        };
        rt.talentPower = GameRules.TalentPower(rt.Tier);
        rt.AddTalent(rt.talent);
        if (rt.Tier >= GameRules.MaxTier && db != null) rt.AddTalent(db.FindTalent(build.talent2));
        rt.SetBaseStats(CardStats.HpOf(card.rarity, build, card.godBonus), CardStats.AtkOf(card.rarity, build, card.godBonus),
                        CardStats.DefOf(card.rarity, build, card.godBonus), CardStats.SpdOf(card.rarity, build, card.godBonus));
        rt.mana = 0;
        rt.maxMana = 100;
        rt.critRate = 5;
        rt.critDamage = 135;
        rt.evasion = 5;
        return rt;
    }

    /// <summary>
    /// A 3v3 team: HP is the total of the 3 cards (one shared pool); ATK and DEF are the AVERAGES of the cards (global stats,
    /// Dec 2026: every change moves the average; the damage math multiplies them back by the card count, <see cref="StatN"/>);
    /// evasion is shared (average rating); SPD stays per card (the team's SPD is the average, the reference for SPD changes).
    /// The mana pool holds 100 per card (more for cards whose active costs more). All talents are global.
    /// </summary>
    public static CardRuntime ForTeam(string name, List<TeamMember> cards)
    {
        var rt = new CardRuntime { nameOverride = name, members = cards };
        int hp = 0, atk = 0, def = 0, spd = 0, eva = 0, pool = 0;
        var best = CardRarity.Common;
        for (int i = 0; i < cards.Count; i++)
        {
            var c = cards[i];
            c.index = i;
            hp += c.hp; atk += c.atk; def += c.def; spd += c.baseSpeed; eva += c.evasion;
            pool += c.PoolShare;
            if (c.rarity > best) best = c.rarity;
        }
        int n = Mathf.Max(1, cards.Count);
        rt.rarity = best;
        rt.element = cards.Count > 0 ? cards[0].element : CardElement.Neutral;
        rt.talentPower = GameRules.TalentPower(rt.Tier);
        rt.SetBaseStats(hp, Mathf.RoundToInt(atk / (float)n), Mathf.RoundToInt(def / (float)n), Mathf.RoundToInt(spd / (float)n));
        rt.mana = 0;
        rt.maxMana = Mathf.Max(100, pool);
        rt.basePool = rt.maxMana;
        rt.critRate = rt.baseCrit;
        rt.critDamage = rt.baseCritDamage;
        rt.evasion = Mathf.RoundToInt(eva / (float)n);
        foreach (var c in cards)
            for (int i = 0; i < c.talents.Count; i++)
            {
                var t = c.talents[i];
                if (t == null) continue;
                if (rt.talentOwner.ContainsKey(t))
                {
                    // A passive another card already has is global anyway: it applies once.
                    // Two cards with the same active each keep their own copy.
                    if (!(t is ActiveTalent)) continue;
                    t = DuplicateOf(t, rt);
                    c.talents[i] = t;
                }
                rt.talentOwner[t] = c;
                rt.AddTalent(t);
            }
        return rt;
    }

    static readonly Dictionary<Talent, List<Talent>> duplicates = new Dictionary<Talent, List<Talent>>();

    /// <summary>A reusable copy of a shared talent asset (talent state is kept per CardRuntime, so copies are safe to reuse).</summary>
    static Talent DuplicateOf(Talent t, CardRuntime team)
    {
        if (!duplicates.TryGetValue(t, out var list)) duplicates[t] = list = new List<Talent>();
        foreach (var d in list) if (d != null && !team.talentOwner.ContainsKey(d)) return d;
        var copy = UnityEngine.Object.Instantiate(t);
        copy.name = t.name;
        copy.hideFlags = HideFlags.DontSave;
        list.Add(copy);
        return copy;
    }

    /// <summary>The card that owns a talent (3v3), or null.</summary>
    public TeamMember OwnerOf(Talent t) => t != null && talentOwner.TryGetValue(t, out var m) ? m : null;

    // ========== 3v3 scope (Dec 2026) ==========
    // "THIS CARD" changes only move that card's own share of the team's global stats: in a team of three 100 ATK cards
    // (pool 300, average 100), +14% ATK for THIS CARD adds 14 (average 104.7); +14% for ALLIES adds 42 (average 114).

    /// <summary>Simulator only (bridge "legacyscope:on"): the 3v3 rules before 13 Dec 2026 (every talent team-wide), to compare.</summary>
    public static bool LegacyScope;

    /// <summary>3v3: the card a talent belongs to (its owner, else the acting card). 1v1: null.</summary>
    public TeamMember Holder(Talent t) => IsTeam && !LegacyScope ? (OwnerOf(t) ?? currentMember) : null;

    /// <summary>THIS CARD's base ATK: 3v3 its own share of the team's ATK, 1v1 the base ATK.</summary>
    /// 3v3 ATK / DEF are averages: one card's own part of the average is its stat / card count ((100 + 100 + 114) / 3).
    public int SelfBaseAttack(Talent t) { var m = Holder(t); return m != null ? Mathf.Max(1, Mathf.RoundToInt(m.atk / (float)StatN)) : baseAttack; }
    public int SelfBaseDefense(Talent t) { var m = Holder(t); return m != null ? Mathf.Max(1, Mathf.RoundToInt(m.def / (float)StatN)) : baseDefense; }
    public int SelfBaseHealth(Talent t) { var m = Holder(t); return m != null ? Mathf.Max(1, m.hp) : baseMaxHealth; }
    public int SelfBaseSpeed(Talent t) { var m = Holder(t); return m != null ? Mathf.Max(1, m.baseSpeed) : baseSpeed; }

    /// <summary>THIS CARD's part of the team's ATK (1 in 1v1), for gains counted in points (Hex, Rot).</summary>
    public float AttackShare(Talent t) { var m = Holder(t); return m != null ? Mathf.Clamp01(m.atk / (float)Mathf.Max(1, baseAttack * StatN)) : 1f; }

    /// <summary>Cards whose ATK / DEF make up this fighter's average (1 for a single card or a lone boss).</summary>
    public int StatN => IsTeam ? Mathf.Max(1, members.Count) : 1;
    /// <summary>ATK / DEF as the team's totals: talent damage "X% of YOUR ATK" and the hit formula use these, so the
    /// average stats keep the battle pace of the old summed pool.</summary>
    public int SumAttack => TotalAttack * StatN;
    public int SumDefense => TotalDefense * StatN;

    /// <summary>Time Dilation: a timed buff this card gets lasts twice as long (its own Time Dilation) or half as long (the enemy's).</summary>
    public int BuffTurns(int turns)
    {
        if (turns <= 0) return turns;
        bool mine = timeDilation, theirs = opponent != null && opponent.timeDilation;
        if (mine && !theirs) return turns * 2;
        if (theirs && !mine) return Mathf.Max(1, Mathf.CeilToInt(turns / 2f));
        return turns;
    }

    /// <summary>Echo of Pain: HP this card lost this round and the round before.</summary>
    public int DamageTakenRecent()
    {
        SyncDamageRound();
        return damageThisRound + damageLastRound;
    }

    void SyncDamageRound()
    {
        int r = BattleLog.Current != null ? BattleLog.Current.Round : 0;
        if (r == damageRound) return;
        damageLastRound = r == damageRound + 1 ? damageThisRound : 0;
        damageThisRound = 0;
        damageRound = r;
    }

    /// <summary>Weather: true damage from the field (no attacker, so no attacker bonuses, Mirror Coat or Soul Link).</summary>
    public int TakeWeatherDamage(int amount) => TakeSelfDamage(amount, DamageKind.True, true);

    /// <summary>Evasion is the team's average rating: one card's own gain counts once among the cards.</summary>
    public int SelfEvasion(int rating) => IsTeam && !LegacyScope ? Mathf.RoundToInt(rating / (float)Mathf.Max(1, members.Count)) : rating;

    /// <summary>THIS CARD's current SPD (3v3: its own turn SPD).</summary>
    public int SelfSpeed(Talent t) { var m = Holder(t); return m != null ? m.Speed(this) : TotalSpeed; }

    /// <summary>SPD for THIS CARD only. 1v1: the card's SPD (the stat rules run after the talent call). 3v3: that card's own SPD,
    /// with the same rules applied here (Chaotic reverses it, Blackhole keeps part of a gain). Returns the SPD really added.</summary>
    public int AddSelfSpeed(Talent t, int amount)
    {
        var m = Holder(t);
        if (m == null) { speed += amount; return amount; }
        if (amount == 0) return 0;
        if (HasTalent<Chaotic>() || (opponent != null && opponent.HasTalent<Chaotic>())) amount = -amount;
        if (amount > 0) amount = Mathf.RoundToInt(amount * Blackhole.GainKept(this));
        m.bonusSpeed += amount;
        Song.OnStatChange(this, amount > 0, amount < 0); // Harmony
        return amount;
    }

    /// <summary>Takes back SPD that <see cref="AddSelfSpeed"/> gave (Overcharge wearing off), without the stat rules in 3v3.</summary>
    public void RemoveSelfSpeed(Talent t, int amount)
    {
        var m = Holder(t);
        if (m == null) speed -= amount;
        else m.bonusSpeed -= amount;
    }

    /// <summary>Sword & Shield: damage multiplier of the current form.</summary>
    public float StanceMultiplier => stance == 1 ? 1f + stanceBoost : stance == 2 ? Mathf.Max(0f, 1f - stanceBoost) : 1f;

    /// <summary>Sword & Shield: switches the team's form (1 Attacking, 2 Defending).</summary>
    public void SetStance(int s, string why = null)
    {
        if (stance == 0 || s == stance) return;
        stance = s;
        BattleLog.Status(this, $"<color=#9FA8DA>[Sword & Shield] {DisplayName} {(why != null ? why + ": " : "")}{(s == 1 ? "ATTACKING form" : "DEFENDING form")}</color>");
    }

    /// <summary>Strength of one talent: its owner's rarity (3v3) or this card's, times its scale (Gamble 60%).</summary>
    public float PowerOf(Talent t)
    {
        var owner = OwnerOf(t);
        return GameRules.TalentPower(owner != null ? owner.Tier : Tier) * ScaleOf(t) * Mathf.Max(0.05f, powerMultiplier);
    }

    /// <summary>The next active talent of a card (3v3: only that card's actives; cards with several take turns).</summary>
    public ActiveTalent NextActiveOf(TeamMember m, CardRuntime enemy = null)
    {
        if (m == null) return NextActive(enemy);
        var list = new List<ActiveTalent>();
        foreach (var t in talents) if (t is ActiveTalent a && OwnerOf(t) == m) list.Add(a);
        if (list.Count == 0) return null;
        if (enemy != null && list.Count > 1) m.nextActive += PickUsable(list, m.nextActive, enemy);
        return list[m.nextActive % list.Count];
    }

    void SetBaseStats(int hp, int atk, int def, int spd)
    {
        baseMaxHealth = Mathf.Max(1, hp);
        maxHealth = baseMaxHealth;
        health = maxHealth;
        baseAttack = Mathf.Max(1, atk);
        baseDefense = Mathf.Max(1, def);
        baseSpeed = Mathf.Max(1, spd);
        attack = baseAttack;
        defense = baseDefense;
        speed = baseSpeed;
        manaRegen = 100;
    }

    /// <summary>
    /// Heals the card by the specified amount (affected by healing bonus / Burn reduction), capped at max health.
    /// </summary>
    public void Heal(int amount) => Heal(amount, false);

    /// <summary>redirected = this heal was sent here by Greedy / Doppelganger (no further redirects).</summary>
    public void Heal(int amount, bool redirected)
    {
        if (!IsAlive || amount <= 0) return;
        // 3v3: a team's own actives heal x the team talent scale (a team casts ~3x as often per round)
        var caster = BattleLog.Current;
        if (!redirected && IsTeam && !fullScale && caster != null && caster.ActiveCaster == this)
            amount = Mathf.Max(1, Mathf.RoundToInt(amount * DamageCalculator.SkillScale(this)));
        // Greedy: the opponent takes (part of) this healing instead
        if (!redirected && opponent != null && opponent.greedyPercent > 0f && opponent.IsAlive)
        {
            int stolen = Mathf.Clamp(Mathf.RoundToInt(amount * opponent.greedyPercent), 0, amount);
            if (stolen > 0)
            {
                BattleLog.Status(opponent, $"<color=#FFD54F>[Greedy] {opponent.DisplayName} steals the healing!</color>");
                opponent.Heal(stolen, true);
                amount -= stolen;
                if (amount <= 0) return;
            }
        }
        var engine = BattleLog.Current;
        float fatigue = GameRules.HealingMultiplier(engine != null ? engine.Round : 0); // healing fatigue after round 10
        float withoutRot = (1f + healingBonus) * (1f - healingReduction) * fatigue;
        if (woundTurns > 0) withoutRot *= 1f - Mathf.Clamp01(woundCut); // Elemental Fury (Water)
        float multiplier = withoutRot * Mathf.Max(0f, healTakenMultiplier);
        int actualHeal = Mathf.Max(0, Mathf.RoundToInt(amount * multiplier)); // Can't heal if reduction >= 100%
        int before = health;
        health = Mathf.Min(maxHealth, health + actualHeal);
        BattleLog.Healed(this, health - before);
        if (overflowShare > 0f && actualHeal > 0 && before + actualHeal > maxHealth) Overflow.Spill(this, before + actualHeal - maxHealth); // healing above max HP
        SoulLinkOnHeal(health - before);
        // Rot: part of the healing it stopped becomes ATK for the Rot card (only healing that could have landed counts)
        if (rotSource != null && rotAtkShare > 0f && healTakenMultiplier < 1f && engine != null && rotSource.IsAlive)
        {
            int would = Mathf.Min(Mathf.Max(0, maxHealth - before), Mathf.Max(0, Mathf.RoundToInt(amount * withoutRot)));
            int gain = Mathf.RoundToInt(Mathf.Max(0, would - (health - before)) * rotAtkShare * rotSource.AttackShare(rotTalent) / rotSource.StatN); // 3v3: THIS CARD's part of the average ATK
            if (gain > 0)
            {
                var src = rotSource;
                engine.ApplyStatChange(src, rotTalent, () => src.attack += gain);
                BattleLog.Passive(src, $"<color=#9CCC65>[Rot] {src.DisplayName} feeds on the rotten healing: +{gain} ATK</color>");
            }
        }
        // Doppelganger: the opponent copies part of every heal
        if (!redirected && health > before && opponent != null && opponent.doppelgangerPercent > 0f && opponent.IsAlive)
            opponent.Heal(Mathf.Max(1, Mathf.RoundToInt((health - before) * opponent.doppelgangerPercent)), true);
    }

    /// <summary>Deals damage to the card, applying flat damage reduction (min 1).</summary>
    public void TakeDamage(int amount)
    {
        TakeDamage(amount, DamageKind.Skill);
    }

    /// <summary>Deals damage of a given kind. Returns the damage actually taken.</summary>
    public int TakeDamage(int amount, DamageKind kind) => TakeDamage(amount, kind, 1f);

    /// <summary>reductionScale: 0.5 = the attacker halves this card's damage reduction (Piercing Edge).</summary>
    public int TakeDamage(int amount, DamageKind kind, float reductionScale)
    {
        if (!IsAlive) return 0;
        // Counter Stance: skill damage can be evaded too (and countered)
        if (kind == DamageKind.Skill && counterStance && BattleLog.Current != null && BattleLog.Current.TryEvadeSkill(this)) return 0;
        if (bypassDefenses) reductionScale = 0f; // Knight: damage reduction doesn't count
        float scaled = amount * (1f - Mathf.Clamp01(damageTakenReduction * reductionScale));
        if (!bypassDefenses && silenceGuard > 0f && opponent != null && opponent.manaBlockTurns > 0) scaled *= 1f - Mathf.Clamp01(silenceGuard); // Silence
        scaled *= DamageMultiplier(kind);
        int actualDamage = Mathf.Max(1, Mathf.RoundToInt(scaled) - Mathf.RoundToInt(damageReduction * reductionScale));
        actualDamage = MirrorAndLink(actualDamage, kind);
        int taken = ApplyDamage(actualDamage, kind);
        AfterHit(kind);
        return taken;
    }

    /// <summary>Dec 2026: an attack or a skill of the opponent hit this card (barrier included): Adaptation's stack, Alchemy's Metalloids.</summary>
    void AfterHit(DamageKind kind)
    {
        if (adaptPer <= 0f && pouch == null) return;
        var src = DamageSource(kind);
        if (src == null) return;
        if (adaptPer > 0f) Adaptation.AddStack(this, src.Element, $"{src.ActorName}'s hit");
        if (pouch != null) Alchemy.OnHitTaken(this, src, kind);
    }

    /// <summary>Damage this card does to itself (Hypnotize, Nothingness): no attacker bonuses, no Mirror Coat or Soul Link.</summary>
    public int TakeSelfDamage(int amount, DamageKind kind, bool trueDamage)
    {
        bool prev = hittingSelf;
        hittingSelf = true;
        try { return trueDamage ? TakeTrueDamage(amount, kind) : TakeDamage(amount, kind); }
        finally { hittingSelf = prev; }
    }

    /// <summary>Pays HP for a talent (Blood Pact): no barrier, Guts or Death's Dance, never below 1 HP.</summary>
    public int PayHealth(int amount)
    {
        int lost = Mathf.Clamp(amount, 0, Mathf.Max(0, health - 1));
        if (lost <= 0) return 0;
        health -= lost;
        BattleLog.Damaged(this, lost, DamageKind.Recoil);
        return lost;
    }

    /// <summary>Damage from a status or bounced back: no attacker bonuses, no Mirror Coat / Soul Link.</summary>
    static bool IsIndirect(DamageKind k) =>
        k == DamageKind.Burn || k == DamageKind.Poison || k == DamageKind.Bleed || k == DamageKind.Reflect || k == DamageKind.Recoil;

    /// <summary>The fighter dealing the damage being taken now (null: this card itself, a status or a bounce).</summary>
    CardRuntime DamageSource(DamageKind kind) => hittingSelf || IsIndirect(kind) ? null : opponent;

    /// <summary>Vanguard: bonus damage (cut = false) or damage reduction (cut = true) from the opponent's SPD lead (live).</summary>
    public float VanguardBonus(bool cut)
    {
        float per = cut ? vanguardCutPer5 : vanguardPer5;
        if (per <= 0f || opponent == null) return 0f;
        int mine = vanguardOwner != null && IsTeam ? vanguardOwner.Speed(this) : TotalSpeed; // 3v3: the Vanguard card's own SPD
        int lead = opponent.TotalSpeed - mine;
        if (lead < 5) return 0f;
        return Mathf.Min(cut ? vanguardCutMax : vanguardMax, lead / 5 * per);
    }

    /// <summary>Talent pack 3 damage modifiers: Vanguard (both sides), Charge Strike's guard, Blind's skill fumble.</summary>
    float DamageMultiplier(DamageKind kind)
    {
        float m = 1f;
        if (chargeStrikeReady && chargeGuard > 0f && !hittingSelf && !bypassDefenses && kind != DamageKind.Recoil) m *= 1f - Mathf.Clamp01(chargeGuard); // Charge Strike
        if (kind != DamageKind.Recoil)
        {
            if (moonGuard > 0f && LunarCycle.Current == MoonPhase.FullMoon) m *= 1f - Mathf.Clamp01(moonGuard);             // Moon Priestess
            if (rookGuard > 0f && ChessBoard.IsSlowest(this, rookOwner)) m *= 1f - Mathf.Clamp01(rookGuard);               // Rook
            if (equilibriumGuard > 0f && YinYang.Within(equilibriumRange)) m *= 1f - Mathf.Clamp01(equilibriumGuard);                    // Equilibrium
        }
        var src = DamageSource(kind);
        if (src == null) return m;
        if (adaptPer > 0f && adaptStacks != null) m *= 1f - Mathf.Clamp01(adaptPer * adaptStacks[(int)src.Element]);    // Adaptation
        if (src.PawnActing && src.pawnCut > 0f) m *= 1f - Mathf.Clamp01(src.pawnCut);                                    // Pawn
        if (!src.IsTeam && src.rhythmPerNote > 0f && src.notes > 0) m *= 1f + src.rhythmPerNote * src.notes;             // Perfect Rhythm (1v1)
        if (src.equilibriumBoost > 0f && YinYang.Within(src.equilibriumRange)) m *= 1f + src.equilibriumBoost;                                // Equilibrium
        if (src.mercuryBoost > 0f) m *= 1f + src.mercuryBoost;                                                                               // Mercury (max stacks)
        // 3v3 (Dec 2026): talent damage from a team is cut like its normal attacks
        if (src.IsTeam && !src.fullScale && (kind == DamageKind.Skill || kind == DamageKind.True)) m *= DamageCalculator.SkillScale(src);
        m *= 1f + src.VanguardBonus(false);
        m *= 1f - VanguardBonus(true);
        var engine = BattleLog.Current;
        // Sword & Shield: a strike (normal attack or skill) may switch a form first, then both forms apply
        if (src.stance != 0 || stance != 0)
        {
            bool strike = kind == DamageKind.Normal || kind == DamageKind.Critical || (engine != null && engine.ActiveCaster == src);
            if (strike && src.stance == 2 && BattleRandom.Value < src.stanceFlip) src.SetStance(1, "seizes the moment");
            if (strike && stance == 1 && BattleRandom.Value < stanceFlip) SetStance(2, "raises the shield");
            m *= src.StanceMultiplier * StanceMultiplier;
        }
        if (src.blindTurns > 0 && src.blindSkillCutChance > 0 && engine != null && engine.ActiveCaster == src && BattleRandom.Chance(src.blindSkillCutChance))
        {
            m *= 1f - Mathf.Clamp01(src.blindSkillCut);
            BattleLog.Status(src, $"<color=#B0BEC5>[Blind] {src.ActorName}'s skill goes wide: -{src.blindSkillCut * 100f:0}% damage</color>");
        }
        return m;
    }

    /// <summary>Mirror Coat (skill / true damage cut and reflected) and Soul Link (part of the damage passed on), before the HP loss.</summary>
    int MirrorAndLink(int amount, DamageKind kind)
    {
        var src = DamageSource(kind);
        if (src == null || amount <= 0) return amount;
        var engine = BattleLog.Current;
        bool skill = kind == DamageKind.Skill || kind == DamageKind.True || (engine != null && engine.ActiveCaster == src);
        if (mirrorCoatTurns > 0 && mirrorCoatCut > 0f && skill)
        {
            int blocked = Mathf.Min(amount - 1, Mathf.RoundToInt(amount * Mathf.Clamp01(mirrorCoatCut)));
            if (blocked > 0)
            {
                amount -= blocked;
                int back = Mathf.RoundToInt(blocked * Mathf.Max(0f, mirrorCoatReflect));
                BattleLog.Status(this, $"<color=#80DEEA>[Mirror Coat] {DisplayName} blocks {blocked}{(back > 0 ? $" and reflects {back}" : "")}</color>");
                if (back > 0 && src.IsAlive) src.TakeTrueDamage(back, DamageKind.Reflect);
                src.ShatterHeal(blocked);
            }
        }
        if (soulLinkTurns > 0 && soulLinkShare > 0f && src.IsAlive)
        {
            int shared = Mathf.Min(amount - 1, Mathf.RoundToInt(amount * Mathf.Clamp01(soulLinkShare)));
            if (shared > 0)
            {
                amount -= shared;
                BattleLog.Status(this, $"<color=#F48FB1>[Death's Elegy] {shared} damage is passed on to {src.DisplayName}</color>");
                if (src.TakeTrueDamage(shared, DamageKind.Reflect) > 0 && BattleRandom.Value < soulLinkNoteChance) Song.Gain(this, soulLinkNoteGain, "Death's Elegy (the Music hurts the enemy)");
            }
        }
        return Mathf.Max(1, amount);
    }

    /// <summary>Shatter Shield (Dec 2026): heals a share of damage that was blocked (the enemy's barrier, Endurance, Thorns, Mirror Coat).
    /// The blocked amount is already in proportion, so the 3v3 talent scale doesn't cut it again.</summary>
    public void ShatterHeal(int blocked)
    {
        if (shatterHeal <= 0f || blocked <= 0 || !IsAlive) return;
        int h = Mathf.Max(1, Mathf.RoundToInt(blocked * shatterHeal));
        BattleLog.From(shatterSource, () =>
        {
            BattleLog.Status(this, $"<color=#FFCC80>[Shatter Shield] {ActorName} turns {blocked} blocked damage into healing</color>");
            bool was = fullScale;
            fullScale = true;
            Heal(h);
            fullScale = was;
        });
    }

    /// <summary>Death's Elegy (was Soul Link): the opponent's healing costs Notes or breaks the link; the linked card's healing also hurts the opponent.</summary>
    void SoulLinkOnHeal(int healed)
    {
        if (healed <= 0 || opponent == null) return;
        if (opponent.soulLinkTurns > 0)
        {
            // Death's Elegy: the enemy's healing costs the link Notes; without enough Notes it breaks
            if (opponent.soulLinkNoteCost <= 0 || !Song.Pay(opponent, opponent.soulLinkNoteCost, $"Death's Elegy ({DisplayName} heals)"))
            {
                opponent.soulLinkTurns = 0;
                BattleLog.Status(opponent, $"<color=#F48FB1>[Death's Elegy] {DisplayName} heals: the link breaks!</color>");
            }
        }
        if (soulLinkTurns > 0 && soulLinkHeal > 0f && opponent.IsAlive)
        {
            int hurt = Mathf.Max(1, Mathf.RoundToInt(healed * soulLinkHeal));
            BattleLog.Status(this, $"<color=#F48FB1>[Death's Elegy] The healing also hurts {opponent.DisplayName}</color>");
            bool was = fullScale;
            fullScale = true; // in proportion to the healing (already scaled)
            int done = opponent.TakeTrueDamage(hurt, DamageKind.True);
            fullScale = was;
            if (done > 0 && BattleRandom.Value < soulLinkNoteChance) Song.Gain(this, soulLinkNoteGain, "Death's Elegy (the Music hurts the enemy)");
        }
    }

    /// <summary>Shield (penetration: what the barrier can't hold goes on to the HP), Death's Dance and Guts, then the HP loss.</summary>
    int ApplyDamage(int amount, DamageKind kind)
    {
        int burst = 0;
        if (shield > 0 && amount > 0 && !bypassDefenses) // Knight: its hits go past barriers
        {
            // Shatter Shield: the attacker's hits count double (or more) against the barrier
            var src = DamageSource(kind);
            float bonus = src != null ? src.shatterBonus : 0f;
            if (bonus > 0f && src.IsTeam && src.shatterOwner != null && src.currentMember != null && src.currentMember != src.shatterOwner)
                bonus *= src.shatterAllyShare; // 3v3: the Shatter Shield card's allies get half
            float boost = bonus > 0f ? 1f + bonus : 1f;
            int hit = Mathf.RoundToInt(amount * boost);
            int absorbed = Mathf.Min(shield, hit);
            shield -= absorbed;
            amount = boost > 1f ? Mathf.Max(0, Mathf.RoundToInt((hit - absorbed) / boost)) : amount - absorbed;
            if (boost > 1f) BattleLog.Status(this, $"<color=#FFCC80>[Shatter Shield] The barrier takes {boost:0.##}x damage</color>");
            if (src != null && src.shatterHeal > 0f) src.ShatterHeal(Mathf.RoundToInt(absorbed / boost)); // what the barrier stopped of the real hit
            if (shield > 0)
                BattleLog.Status(this, $"<color=#6FD3FF>{DisplayName}'s barrier absorbs {absorbed} ({shield} left)</color>");
            else
            {
                shieldTurns = 0;
                burst = shieldBurst;
                shieldBurst = 0;
                if (cloudBurn > 0) SolarSystem.CloudBreaks(this); // Venus: the broken cloud burns the ENEMIES
                BattleLog.Status(this, amount > 0
                    ? $"<color=#6FD3FF>{DisplayName}'s barrier absorbs {absorbed} and breaks! {amount} damage goes through</color>"
                    : $"<color=#6FD3FF>{DisplayName}'s barrier absorbs {absorbed} and breaks!</color>");
            }
            if (amount <= 0) { Explode(burst); return 0; }
        }
        int taken = ApplyHpDamage(amount, kind);
        Explode(burst); // the excess hits first, then the broken barrier explodes
        return taken;
    }

    /// <summary>Burst Barrier: a broken barrier deals its stored true damage to the opponent.</summary>
    void Explode(int burst)
    {
        if (burst <= 0 || opponent == null || !opponent.IsAlive) return;
        BattleLog.From(shieldBurstSource, () =>
        {
            BattleLog.Status(this, $"<color=#6FD3FF>[Burst Barrier] The barrier explodes!</color>");
            opponent.TakeTrueDamage(burst, DamageKind.Skill);
        });
    }

    int ApplyHpDamage(int amount, DamageKind kind)
    {
        if (damageStoreRate > 0f)
        {
            int stored = Mathf.RoundToInt(amount * damageStoreRate);
            amount -= stored;
            storedDamage += stored;
        }
        int actualDamage = Mathf.Min(Mathf.Max(0, amount), health);
        // Ironclad: no single hit takes more than hitCap of max HP
        if (hitCap > 0f && actualDamage > 0)
        {
            int cap = Mathf.Max(1, Mathf.RoundToInt(maxHealth * hitCap));
            if (actualDamage > cap)
            {
                BattleLog.Status(this, $"<color=#B0BEC5>[Ironclad] {DisplayName} holds: {actualDamage - cap} damage is stopped</color>");
                actualDamage = cap;
            }
        }
        // Mecha Suit: the first hit that crosses a part line stops on it (each line once per battle)
        if (mechaParts > 1 && actualDamage > 0)
            for (int k = mechaParts - 1; k >= 1; k--)
            {
                if ((mechaBroken & (1 << k)) != 0) continue;
                int line = Mathf.RoundToInt(maxHealth * k / (float)mechaParts);
                if (health <= line || health - actualDamage > line) continue;
                mechaBroken |= 1 << k;
                int lost = actualDamage - (health - line);
                actualDamage = health - line;
                BattleLog.Status(this, $"<color=#90CAF9>[Mecha Suit] {DisplayName}'s armour part breaks at {line} HP{(lost > 0 ? $": {lost} damage is lost" : "")}</color>");
                break;
            }
        if (gutsReady && actualDamage >= health)
        {
            gutsReady = false;
            actualDamage = Mathf.Max(0, health - Mathf.Max(1, gutsHp));
            AddTimedBuff(gutsAtkBonus, 0, gutsTurns, gutsOwner);            // 3v3: THIS CARD's share
            if (gutsLifesteal > 0) AddTimedLifesteal(gutsLifesteal, gutsTurns, gutsOwner); // 3v3: THIS CARD's attacks
            string extra = "";
            if (burnStacks > 0 || poisonStacks > 0)
            {
                burnStacks = 0; healingReduction = 0f; poisonStacks = 0; poisonTurns = 0;
                extra = ", Burn and Poison cleansed";
            }
            else if (gutsBarrier > 0f)
            {
                int b = Mathf.Max(1, Mathf.RoundToInt(maxHealth * gutsBarrier));
                shield += b;
                shieldTurns = Mathf.Max(shieldTurns, BuffTurns(2)); // the owner's next turn start counts one: it lasts through the enemy's next turn
                extra = $", {b} emergency barrier";
            }
            BattleLog.Status(this, $"<color=#FF8A3D>[Guts] {DisplayName} refuses to fall! +{gutsAtkBonus}% ATK" +
                                   (gutsLifesteal > 0 ? $" and +{gutsLifesteal}% Lifesteal" : "") + $" for {gutsTurns} turns{extra}</color>");
        }
        health -= actualDamage;
        if (actualDamage > 0) { SyncDamageRound(); damageThisRound += actualDamage; } // Echo of Pain
        BattleLog.Damaged(this, actualDamage, kind);
        var dealer = DamageSource(kind);
        if (dealer != null && actualDamage > 0 && dealer.pawnBarrier > 0f && dealer.PawnActing && dealer.IsAlive) // Pawn: a barrier from what it deals
        {
            int b = Mathf.Max(1, Mathf.RoundToInt(actualDamage * dealer.pawnBarrier));
            dealer.shield += b;
            BattleLog.Status(dealer, $"<color=#BCAAA4>[Pawn] {dealer.ActorName} gains a {b} barrier</color>");
        }
        if (actualDamage > 0) Song.OnDamaged(this, actualDamage); // Requiem
        if (actualDamage > 0 && health > 0) FourSymbols.AfterHpLoss(this); // Vermilion Bird awakens under 30% HP
        if (damageStoreRate > 0f && health > 0 && storedDamage >= health)
        {
            BattleLog.Status(this, $"<color=#B39DDB>[Death's Dance] The stored damage ({storedDamage}) catches up with {DisplayName}!</color>");
            int rest = health;
            health = 0;
            BattleLog.Damaged(this, rest, DamageKind.True);
        }
        return actualDamage;
    }

    /// <summary>Deals true damage that bypasses all defenses and damage reduction.</summary>
    public void TakeTrueDamage(int amount)
    {
        TakeTrueDamage(amount, DamageKind.True);
    }

    public int TakeTrueDamage(int amount, DamageKind kind)
    {
        if (!IsAlive || amount <= 0) return 0;
        float m = DamageMultiplier(kind);
        if (!Mathf.Approximately(m, 1f)) amount = Mathf.Max(1, Mathf.RoundToInt(amount * m));
        amount = MirrorAndLink(amount, kind);
        return ApplyDamage(amount, kind);
    }

    /// <summary>Resets stats (and max HP) to base values, clears timed buffs and restores full health.</summary>
    public void ResetToBaseStats()
    {
        attack = baseAttack;
        defense = baseDefense;
        speed = baseSpeed;
        if (IsTeam) foreach (var m in members) m.bonusSpeed = 0;
        bonusAttack = 0;
        bonusDefense = 0;
        buffTurnsLeft = 0;
        maxHealth = baseMaxHealth;
        int before = health;
        health = maxHealth;
        if (health > before) BattleLog.Healed(this, health - before);
    }

    /// <summary>Adds a timed buff with percentage-based stat bonuses. holder (3v3): a THIS CARD buff, in % of that card's own share.</summary>
    public void AddTimedBuff(int atkBonusPercent, int defBonusPercent, int turns, TeamMember holder = null)
    {
        bool own = holder != null && IsTeam;
        bonusAttack += (own ? Mathf.Max(1, Mathf.RoundToInt(holder.atk / (float)StatN)) : baseAttack) * atkBonusPercent / 100;
        if (!(defLocked && defBonusPercent > 0)) // Black Tortoise: the enemy can't increase its DEF
            bonusDefense += (own ? Mathf.Max(1, Mathf.RoundToInt(holder.def / (float)StatN)) : baseDefense) * defBonusPercent / 100;
        buffTurnsLeft = Mathf.Max(buffTurnsLeft, BuffTurns(turns));
    }

    /// <summary>Adds timed lifesteal (Guts, Blood Pact); it ends with <see cref="TickBuffs"/>.</summary>
    public void AddTimedLifesteal(int percent, int turns, TeamMember owner = null)
    {
        if (owner != null && IsTeam) // 3v3 active (Blood Pact): only that card's attacks heal
        {
            owner.lifestealTimed += percent;
            owner.lifestealTurns = Mathf.Max(owner.lifestealTurns, BuffTurns(turns));
            return;
        }
        lifestealTimed += percent;
        lifestealTurns = Mathf.Max(lifestealTurns, BuffTurns(turns));
    }

    /// <summary>Decrements buff duration and removes buffs when expired (called at the end of this card's turn).</summary>
    public void TickBuffs()
    {
        if (bloodPactTurns > 0 && --bloodPactTurns == 0) BattleLog.Status(this, $"{DisplayName}'s Blood Pact ends");
        if (lifestealTurns > 0 && --lifestealTurns == 0 && lifestealTimed != 0)
        {
            lifestealTimed = 0;
            BattleLog.Status(this, $"{DisplayName}'s lifesteal boost expired");
        }
        if (IsTeam)
            foreach (var m in members)
                if (m.lifestealTurns > 0 && --m.lifestealTurns == 0) m.lifestealTimed = 0;
        if (buffTurnsLeft > 0)
        {
            buffTurnsLeft--;
            if (buffTurnsLeft == 0)
            {
                bonusAttack = 0;
                bonusDefense = 0;
                BattleLog.Status(this, $"{DisplayName}'s timed buff expired");
            }
        }
    }

    /// <summary>Adds raw mana, capped at maxMana (no regen modifier).</summary>
    public void GainMana(int amount)
    {
        int before = mana;
        mana = Mathf.Clamp(mana + amount, 0, maxMana);
        if (mana > before && manaHookDepth == 0) ManaGained(mana - before);
    }

    static int manaHookDepth;

    /// <summary>Mana Conduit (heal per 20 Mana) and Celestial Influence (damage per Mana gained by either side).</summary>
    void ManaGained(int gained)
    {
        manaHookDepth++;
        try
        {
            if (manaConduitHeal > 0f && IsAlive)
            {
                manaConduitStore += gained;
                int n = manaConduitStore / 20;
                if (n > 0)
                {
                    manaConduitStore -= n * 20;
                    Heal(Mathf.Max(1, Mathf.RoundToInt(maxHealth * manaConduitHeal * n * DamageCalculator.SkillScale(this))));
                }
            }
            CelestialStrike(this, gained);
            if (opponent != null) CelestialStrike(opponent, gained);
        }
        finally { manaHookDepth--; }
    }

    /// <summary>Celestial Influence: every Mana either fighter gains hurts the owner's opponent.</summary>
    static void CelestialStrike(CardRuntime owner, int gained)
    {
        if (owner == null || owner.celestialManaDamage <= 0f || !owner.IsAlive) return;
        var target = owner.opponent;
        if (target == null || !target.IsAlive) return;
        int dmg = Mathf.Max(1, Mathf.RoundToInt(gained * owner.celestialManaDamage * GameRules.HpMultiplier / 10f));
        BattleLog.Status(owner, $"<color=#C78BFF>[Celestial Influence] +{gained} Mana: {dmg} damage to {target.DisplayName}</color>");
        bool was = owner.fullScale;
        owner.fullScale = true; // a team gains Mana ~3x as often but also has ~3x the HP: already in proportion
        target.TakeTrueDamage(dmg, DamageKind.True);
        owner.fullScale = was;
    }

    /// <summary>Adds mana scaled by <see cref="manaRegen"/> (doubled while silenced by the Silence talent).</summary>
    public void GainManaWithRegen(int amount)
    {
        float boost = silenceTurns > 0 ? Mathf.Max(0f, silenceManaMultiplier) : 1f;
        if (shield > 0) boost *= Mathf.Max(0f, shieldManaRegen);                                     // Burst Barrier
        if (opponent != null && opponent.sleepTurns > 0) boost *= Mathf.Max(0f, opponent.sleepCasterRegen); // Sleep caster
        if (bloodPactTurns > 0) boost *= 1f - Mathf.Clamp01(bloodPactRegenCut);                       // Blood Pact's buff
        if (manaBlockTurns > 0) return;                                                                    // Silence: no regen at all
        GainMana(Mathf.RoundToInt(amount * Mathf.Max(0, manaRegen) / 100f * boost));
    }

    // ========== Talents ==========

    /// <summary>Adds a talent (ignored if null or already there). scale = strength (Gamble talents: 0.6).</summary>
    public void AddTalent(Talent t, float scale = 1f)
    {
        if (t == null || talents.Contains(t)) return;
        talents.Add(t);
        if (IsTeam && currentMember != null && !talentOwner.ContainsKey(t)) talentOwner[t] = currentMember; // learned in battle
        if (talent == null) talent = t;
        if (!Mathf.Approximately(scale, 1f)) talentScale[t] = scale;
    }

    public bool HasTalent<T>() where T : Talent
    {
        foreach (var t in talents) if (t is T) return true;
        return false;
    }

    public bool HasTalent(Talent t) => t != null && talents.Contains(t);

    /// <summary>Strength multiplier of one of this card's talents (1, or 0.6 for Gamble's).</summary>
    public float ScaleOf(Talent t) => t != null && talentScale.TryGetValue(t, out float s) ? s : 1f;

    public IEnumerable<ActiveTalent> Actives()
    {
        foreach (var t in talents) if (t is ActiveTalent a) yield return a;
    }

    public IEnumerable<PassiveTalent> Passives()
    {
        foreach (var t in talents) if (t is PassiveTalent p) yield return p;
    }

    /// <summary>The active talent to try this turn (cards with several actives take turns between them).</summary>
    public ActiveTalent NextActive() => NextActive(null);

    /// <summary>
    /// The active talent to try this turn. With the enemy given, an active that can't be cast any more (Soul Swap after
    /// its uses) is passed over, so it doesn't block the card's other actives for the rest of the battle.
    /// </summary>
    public ActiveTalent NextActive(CardRuntime enemy)
    {
        var list = new List<ActiveTalent>(Actives());
        if (list.Count == 0) return null;
        if (enemy == null || list.Count == 1) return list[nextActive % list.Count];
        int pick = PickUsable(list, nextActive, enemy);
        nextActive += pick;
        return list[nextActive % list.Count];
    }

    /// <summary>Steps from <paramref name="start"/> to the first active that can be cast (0 if none can).</summary>
    int PickUsable(List<ActiveTalent> list, int start, CardRuntime enemy)
    {
        for (int k = 0; k < list.Count; k++)
        {
            var a = list[(start + k) % list.Count];
            bool can = false;
            try { can = a.CanActivate(this, enemy); } catch (System.Exception ex) { Debug.LogException(ex); }
            if (can) return k;
        }
        return 0;
    }

    public void AdvanceActive() => nextActive++;

    /// <summary>True when any debuff on this card is blocked (Purify immunity, Gigantify resist).</summary>
    public bool ResistsDebuff()
    {
        if (debuffImmuneTurns > 0)
        {
            BattleLog.Status(this, $"<color=#E0F7FA>{DisplayName} is immune (Purify)</color>");
            PurifyReward();
            return true;
        }
        if (debuffResistChance > 0f && BattleRandom.Value < debuffResistChance)
        {
            BattleLog.Status(this, $"<color=#E0F7FA>{DisplayName} shrugs it off (Gigantify)</color>");
            return true;
        }
        return false;
    }

    /// <summary>Purify: a debuff blocked by its immunity gives permanent ATK, Mana and a heal.</summary>
    void PurifyReward()
    {
        if (purifyBlockAtk <= 0f && purifyBlockMana <= 0 && purifyBlockHeal <= 0f) return;
        int atk = Mathf.Max(0, Mathf.RoundToInt((purifyOwner != null && IsTeam ? Mathf.Max(1, purifyOwner.atk / (float)StatN) : baseAttack) * purifyBlockAtk)); // 3v3: THIS CARD's part of the average
        var engine = BattleLog.Current;
        if (engine != null && engine.InStatRules) pendingAttack += atk; // the stat rules would overwrite it
        else attack += atk;
        BattleLog.Status(this, $"<color=#E0F7FA>[Purify] The blocked debuff feeds {DisplayName}: +{atk} ATK" + (purifyBlockMana > 0 ? $", +{purifyBlockMana} Mana" : "") + "</color>");
        if (purifyBlockMana > 0) GainMana(purifyBlockMana);
        if (purifyBlockHeal > 0f) Heal(Mathf.Max(1, Mathf.RoundToInt(maxHealth * purifyBlockHeal)));
    }

    // ========== Talent State Management ==========

    /// <summary>Gets talent-specific state data (per-instance, not shared across the ScriptableObject).</summary>
    public T GetTalentState<T>(string key, T defaultValue = default)
    {
        if (talentState.TryGetValue(key, out object value) && value is T typed)
        {
            return typed;
        }
        return defaultValue;
    }

    /// <summary>Sets talent-specific state data.</summary>
    public void SetTalentState<T>(string key, T value)
    {
        talentState[key] = value;
    }

    /// <summary>Checks if talent state exists.</summary>
    public bool HasTalentState(string key)
    {
        return talentState.ContainsKey(key);
    }

    /// <summary>One-line rich-text summary of active status effects (for the UI).</summary>
    public string StatusSummary()
    {
        var parts = new List<string>();
        if (burnStacks > 0) parts.Add($"<color=#FF8A3D>BURN x{burnStacks}</color>");
        if (poisonStacks > 0) parts.Add($"<color=#7CFC6A>POISON x{poisonStacks}</color>");
        if (isStunned) parts.Add("<color=#FFE14D>STUN</color>");
        if (silenceTurns > 0) parts.Add($"<color=#C78BFF>SILENCE {silenceTurns}</color>");
        if (regenerationStacks > 0) parts.Add($"<color=#5DFFB0>REGEN x{regenerationStacks}</color>");
        if (hasEndurance) parts.Add($"<color=#6FD3FF>ENDURE {enduranceTurns}</color>");
        if (buffTurnsLeft > 0) parts.Add($"<color=#FFD54F>BLESS {buffTurnsLeft}</color>");
        if (TotalLifesteal > 0) parts.Add($"<color=#FF6B8B>LIFESTEAL {TotalLifesteal}%</color>");
        if (markedTurns > 0) parts.Add($"<color=#64FFDA>MARKED {markedTurns}</color>");
        if (bleedStacks > 0) parts.Add($"<color=#E53935>BLEED x{bleedStacks}</color>");
        if (mirrorCoatTurns > 0) parts.Add($"<color=#80DEEA>MIRROR {mirrorCoatTurns}</color>");
        if (soulLinkTurns > 0) parts.Add($"<color=#F48FB1>LINK {soulLinkTurns}</color>");
        if (critIgnoresEvasion) parts.Add("<color=#FFB23D>SURE CRIT</color>");
        if (shield > 0) parts.Add($"<color=#6FD3FF>SHIELD {shield}</color>");
        if (debuffImmuneTurns > 0) parts.Add($"<color=#E0F7FA>IMMUNE {debuffImmuneTurns}</color>");
        if (frozen) parts.Add("<color=#81D4FA>FROZEN</color>");
        if (sleepTurns > 0) parts.Add($"<color=#9FA8DA>SLEEP {sleepTurns}</color>");
        if (blindTurns > 0) parts.Add($"<color=#B0BEC5>BLIND {blindTurns}</color>");
        if (hexTurns > 0) parts.Add("<color=#CE93D8>HEX</color>");
        if (hypnoStacks > 0) parts.Add($"<color=#BA68C8>HYPNO x{hypnoStacks}</color>");
        if (momentumStacks > 0) parts.Add($"<color=#FF8A65>MOMENTUM x{momentumStacks}</color>");
        if (chargeStored > 0) parts.Add($"<color=#FFB300>CHARGE {chargeStored}</color>");
        if (chargeStrikeReady) parts.Add("<color=#FFB300>CHARGED</color>");
        if (storedDamage > 0) parts.Add($"<color=#B39DDB>STORED {storedDamage}</color>");
        return string.Join("  ", parts);
    }
}
