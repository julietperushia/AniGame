using UnityEngine;

/// <summary>
/// Status effects in battle. Every number comes from the talent that applies the status (its ScriptableObject
/// fields), passed in here and stored on the target; the defaults below are only used when nothing is passed.
/// </summary>
public static class StatusEffects
{
    /// <summary>Backfire (Dec 2026): a debuff the enemy gives a Backfire card lands on the enemy instead.
    /// Safe to call twice (the bounced target has no Backfire against its own effects).</summary>
    public static CardRuntime Aim(CardRuntime target)
    {
        if (target == null || !target.backfire) return target;
        var src = target.opponent;
        var engine = BattleLog.Current;
        if (src == null || src.backfire || !src.IsAlive || engine == null || engine.CurrentActor != src) return target;
        BattleLog.Status(target, $"<color=#FF7043>[Backfire] {target.DisplayName} sends the debuff back to {src.DisplayName}!</color>");
        return src;
    }

    public const float BurnPercentPerStack = 0.05f;
    public const int MaxBurnStacks = 4;

    /// <summary>Apply Burn status: 5% max HP true damage per stack per turn (max 4), reduces healing by 75%.
    /// Each tick can miss (missBase% with one stack, +missPerStack% per extra stack); a miss removes every stack.</summary>
    public static void ApplyBurn(CardRuntime target, int stacks = 1, float percentPerStack = BurnPercentPerStack,
                                 int maxStacks = MaxBurnStacks, float healingCut = 0.75f, int missBase = 15, int missPerStack = 5)
    {
        target = Aim(target); // Backfire
        if (target.ResistsDebuff()) return;
        target.burnMissBase = missBase;
        target.burnMissPerStack = missPerStack;
        target.burnPercent = target.burnStacks > 0 ? Mathf.Max(target.burnPercent, percentPerStack) : percentPerStack;
        target.burnStacks = Mathf.Min(Mathf.Max(1, maxStacks), target.burnStacks + Mathf.Max(1, stacks));
        target.burnSource = BattleLog.SourceTalent ?? target.burnSource;
        target.healingReduction = Mathf.Clamp01(healingCut);
        BattleLog.Status(target, $"<color=#FF8A3D>{target.DisplayName} is burning! (x{target.burnStacks})</color>");
    }

    /// <summary>Apply Poison status: deals 5 + 5% max HP true damage per stack per turn.
    /// Each tick can miss (missBase% with one stack, +missPerStack% per extra stack); a miss removes every stack.</summary>
    public static void ApplyPoison(CardRuntime target, int stacks = 1, float percentPerStack = 0.05f,
                                   int flatDamage = 5, int missBase = 15, int missPerStack = 5)
    {
        target = Aim(target); // Backfire
        if (target.ResistsDebuff()) return;
        target.poisonFlat = flatDamage;
        target.poisonMissBase = missBase;
        target.poisonMissPerStack = missPerStack;
        target.poisonPercent = target.poisonStacks > 0 ? Mathf.Max(target.poisonPercent, percentPerStack) : percentPerStack;
        target.poisonStacks += stacks;
        target.poisonSource = BattleLog.SourceTalent ?? target.poisonSource;
        BattleLog.Status(target, $"<color=#7CFC6A>{target.DisplayName} is poisoned! (x{target.poisonStacks})</color>");
    }

    /// <summary>Apply Stun: skips next turn, permanently reduces DEF by 10%.</summary>
    public static void ApplyStun(CardRuntime target, int defLossPercent = 10)
    {
        target = Aim(target); // Backfire
        if (target.ResistsDebuff()) return;
        target.isStunned = true;
        int defReduction = target.baseDefense * Mathf.Max(0, defLossPercent) / 100;
        target.defense -= defReduction;
        target.baseDefense -= defReduction; // Permanent reduction
        BattleLog.Status(target, $"<color=#FFE14D>{target.DisplayName} is stunned! DEF -{defReduction} permanently</color>");
    }

    /// <summary>Apply Silence: prevents talent usage for the given turns and caps mana at 100.</summary>
    public static void ApplySilence(CardRuntime target, int turns = 3, bool capMana = true, int manaCap = 100)
    {
        target = Aim(target); // Backfire
        if (target.ResistsDebuff()) return;
        target.silenceTurns = Mathf.Max(target.silenceTurns, turns);
        if (capMana)
        {
            // 3v3: the cap is per card, so a team keeps its starting pool scaled the same way
            int cap = target.IsTeam ? Mathf.RoundToInt(target.basePool * manaCap / 100f) : manaCap;
            target.maxMana = Mathf.Min(target.maxMana, cap);
            target.mana = Mathf.Min(target.mana, target.maxMana);
        }
        BattleLog.Status(target, $"<color=#C78BFF>{target.DisplayName} is silenced for {turns} turns!</color>");
    }

    /// <summary>Apply Endurance: reduces normal attack damage by 65% for the given turns.</summary>
    public static void ApplyEndurance(CardRuntime target, int turns = 3, float reflectPercent = 0.35f, float reduction = 0.65f)
    {
        target.enduranceReflect = reflectPercent;
        target.enduranceReduction = Mathf.Clamp01(reduction);
        target.hasEndurance = true;
        target.enduranceTurns = Mathf.Max(target.enduranceTurns, target.BuffTurns(turns)); // Time Dilation
        BattleLog.Status(target, $"<color=#6FD3FF>{target.DisplayName} braces with Endurance ({turns} turns)</color>");
    }

    /// <summary>Frostbite: the target skips its next turn (no DEF loss).</summary>
    public static void ApplyFreeze(CardRuntime target)
    {
        target = Aim(target); // Backfire
        if (target.ResistsDebuff()) return;
        target.frozen = true;
        BattleLog.Status(target, $"<color=#81D4FA>{target.DisplayName} is frozen solid!</color>");
    }

    /// <summary>Sleep: skips <paramref name="turns"/> turns (attacks don't wake it). While it sleeps, normal attacks on it deal
    /// <paramref name="damageCut"/> less and the opponent's Mana Regeneration is multiplied by <paramref name="casterRegen"/>.</summary>
    public static void ApplySleep(CardRuntime target, int turns = 2, float damageCut = 0.3f, float casterRegen = 0.5f)
    {
        target = Aim(target); // Backfire
        if (target.ResistsDebuff()) return;
        target.sleepDamageCut = Mathf.Clamp01(damageCut);
        target.sleepCasterRegen = Mathf.Max(0f, casterRegen);
        target.sleepTurns = Mathf.Max(target.sleepTurns, turns);
        BattleLog.Status(target, $"<color=#9FA8DA>{target.DisplayName} falls asleep...</color>");
    }

    /// <summary>Blind: the target's normal attacks have a 50% chance to miss.</summary>
    public static bool ApplyBlind(CardRuntime target, int turns = 2, int missChance = 50)
    {
        target = Aim(target); // Backfire
        if (target.ResistsDebuff()) return false;
        target.blindMissChance = target.blindTurns > 0 ? Mathf.Max(target.blindMissChance, missChance) : missChance; // the stronger Blind counts while it lasts
        target.blindTurns = Mathf.Max(target.blindTurns, turns);
        BattleLog.Status(target, $"<color=#B0BEC5>{target.DisplayName} is blinded for {turns} turns!</color>");
        return true;
    }

    /// <summary>Hex (Dec 2026): swaps the target's ATK and DEF for good, base stats included, so nothing resets it;
    /// only another Hex swaps them back. hexTurns is 1 while they are swapped. Returns false when resisted.</summary>
    public static bool ApplyHex(CardRuntime target)
    {
        target = Aim(target); // Backfire
        if (target.ResistsDebuff()) return false;
        int a = target.attack;
        target.attack = target.defense;
        target.defense = a;
        int b = target.baseAttack;
        target.baseAttack = target.baseDefense;
        target.baseDefense = b;
        target.hexTurns = target.hexTurns > 0 ? 0 : 1;
        BattleLog.Status(target, target.hexTurns > 0
            ? $"<color=#CE93D8>{target.DisplayName} is hexed: ATK and DEF swapped for good!</color>"
            : $"<color=#CE93D8>{target.DisplayName} is hexed again: ATK and DEF swap back!</color>");
        return true;
    }

    /// <summary>True Sight's mark: for <paramref name="turns"/> of the target's turns, nothing it does can evade the
    /// opponent's attacks and skills, and the opponent's normal attacks (3v3: the marking card's) get +critBonus% crit.</summary>
    public static bool ApplyMark(CardRuntime target, int turns, int critBonus, TeamMember owner = null)
    {
        target = Aim(target); // Backfire
        if (target.ResistsDebuff()) return false;
        target.markedTurns = Mathf.Max(target.markedTurns, turns);
        target.markCritBonus = Mathf.Max(0, critBonus);
        target.markOwner = owner;
        BattleLog.Status(target, $"<color=#64FFDA>{target.DisplayName} is marked for {turns} turns: it can't evade, +{critBonus}% crit against it</color>");
        return true;
    }

    /// <summary>Elemental Fury (Water): healing the target receives is cut by <paramref name="cut"/> for <paramref name="turns"/> of its turns.</summary>
    public static bool ApplyWound(CardRuntime target, int turns, float cut)
    {
        target = Aim(target); // Backfire
        if (target.ResistsDebuff()) return false;
        target.woundTurns = Mathf.Max(target.woundTurns, turns);
        target.woundCut = Mathf.Max(target.woundCut, Mathf.Clamp01(cut));
        BattleLog.Status(target, $"<color=#4FC3F7>{target.DisplayName} is soaked: healing -{cut * 100f:0}% for {turns} turns</color>");
        return true;
    }

    /// <summary>Hemorrhage: Bleed stacks. Each normal attack the target makes opens one: <paramref name="percent"/> of its max HP as true damage.</summary>
    public static bool ApplyBleed(CardRuntime target, int stacks, float percent, int maxStacks = 8)
    {
        target = Aim(target); // Backfire
        if (target.ResistsDebuff()) return false;
        target.bleedPercent = target.bleedStacks > 0 ? Mathf.Max(target.bleedPercent, percent) : percent;
        target.bleedStacks = Mathf.Min(Mathf.Max(1, maxStacks), target.bleedStacks + Mathf.Max(1, stacks));
        target.bleedSource = BattleLog.SourceTalent ?? target.bleedSource;
        BattleLog.Status(target, $"<color=#E53935>{target.DisplayName} is bleeding! (x{target.bleedStacks}, {target.bleedPercent * 100f:0.#}% max HP per attack)</color>");
        return true;
    }

    /// <summary>Hypnotize: +1 stack (+20% chance to hit itself). Not while immune after a trigger.</summary>
    public static void ApplyHypnotize(CardRuntime target, int stacks = 1, int chancePerStack = 20, float selfDamage = 0.5f, int immuneTurns = 2)
    {
        target = Aim(target); // Backfire
        if (target.hypnoImmuneTurns > 0)
        {
            BattleLog.Status(target, $"<color=#BA68C8>{target.DisplayName} resists the hypnosis ({target.hypnoImmuneTurns} turns)</color>");
            return;
        }
        if (target.ResistsDebuff()) return;
        target.hypnoChancePerStack = chancePerStack;
        target.hypnoSelfDamage = selfDamage;
        target.hypnoImmuneAfter = immuneTurns;
        target.hypnoStacks += Mathf.Max(1, stacks);
        target.hypnoSource = BattleLog.SourceTalent ?? target.hypnoSource;
        BattleLog.Status(target, $"<color=#BA68C8>{target.DisplayName} is hypnotized (x{target.hypnoStacks}, {chancePerStack * target.hypnoStacks}% to hit itself)</color>");
    }

    /// <summary>Chance (%) the next Regeneration tick fails (heals nothing, loses one stack).</summary>
    public static int RegenMissChance(CardRuntime card) =>
        Mathf.Clamp(card.regenMissBase + card.regenMissPerStack * Mathf.Max(0, card.regenerationStacks - 1), 0, 100);

    /// <summary>Chance (%) the next Burn tick misses and removes every stack.</summary>
    public static int BurnMissChance(CardRuntime card) =>
        Mathf.Clamp(card.burnMissBase + card.burnMissPerStack * Mathf.Max(0, card.burnStacks - 1), 0, 100);

    /// <summary>Chance (%) the next Poison tick misses and removes every stack.</summary>
    public static int PoisonMissChance(CardRuntime card) =>
        Mathf.Clamp(card.poisonMissBase + card.poisonMissPerStack * Mathf.Max(0, card.poisonStacks - 1), 0, 100);

    /// <summary>Removes every negative effect (Purify). Returns how many were removed.</summary>
    public static int Cleanse(CardRuntime card)
    {
        int n = 0;
        if (card.burnStacks > 0) { card.burnStacks = 0; card.healingReduction = 0f; n++; }
        if (card.poisonStacks > 0) { card.poisonStacks = 0; card.poisonTurns = 0; n++; }
        if (card.isStunned) { card.isStunned = false; n++; }
        if (card.silenceTurns > 0) { card.silenceTurns = 0; n++; }
        if (card.frozen) { card.frozen = false; n++; }
        if (card.sleepTurns > 0) { card.sleepTurns = 0; n++; }
        if (card.blindTurns > 0) { card.blindTurns = 0; n++; }
        // Hex is a permanent swap (Dec 2026): Purify doesn't undo it
        if (card.hypnoStacks > 0) { card.hypnoStacks = 0; n++; }
        if (card.manaBlockTurns > 0) { card.manaBlockTurns = 0; n++; }
        if (card.bleedStacks > 0) { card.bleedStacks = 0; n++; }
        if (card.markedTurns > 0) { card.markedTurns = 0; n++; }
        if (card.woundTurns > 0) { card.woundTurns = 0; card.woundCut = 0f; n++; }
        if (card.requiemTurns > 0) { card.requiemTurns = 0; n++; }
        if (card.attack < card.baseAttack) { card.attack = card.baseAttack; n++; }
        if (card.defense < card.baseDefense) { card.defense = card.baseDefense; n++; }
        if (card.speed < card.baseSpeed) { card.speed = card.baseSpeed; n++; }
        if (card.bonusAttack < 0) { card.bonusAttack = 0; n++; }
        if (card.bonusDefense < 0) { card.bonusDefense = 0; n++; }
        return n;
    }

    /// <summary>End of this card's own turn: Blind / hypnosis immunity / Mana block count down (Hex is permanent).</summary>
    public static void EndOfTurn(CardRuntime card)
    {
        if (card.blindTurns > 0) card.blindTurns--;
        if (card.markedTurns > 0 && --card.markedTurns == 0) BattleLog.Status(card, $"{card.DisplayName} is no longer marked");
        if (card.hypnoImmuneTurns > 0) card.hypnoImmuneTurns--;
        if (card.woundTurns > 0 && --card.woundTurns == 0) card.woundCut = 0f;
        if (card.requiemTurns > 0 && --card.requiemTurns == 0) BattleLog.Status(card, $"{card.DisplayName}'s Requiem ends");
        if (card.manaBlockTurns > 0 && --card.manaBlockTurns == 0) BattleLog.Status(card, $"{card.DisplayName}'s Mana Regeneration is back");
    }

    /// <summary>
    /// Process all status effects at the start of a card's turn.
    /// Returns true if the card can act this turn, false if stunned.
    /// </summary>
    public static bool ProcessStatusEffects(CardRuntime card)
    {
        if (!TickStatuses(card)) return false;
        return ConsumeSkip(card);
    }

    /// <summary>
    /// Regeneration, Burn, Poison and the shield / immunity / silence / endurance countdowns.
    /// 1v1: every turn. 3v3: once per round per team (on its first card's turn). Returns false if the card died.
    /// </summary>
    public static bool TickStatuses(CardRuntime card)
    {
        // Regeneration (heal first). A tick can miss: then it heals nothing and loses one stack
        if (card.regenerationStacks > 0)
        {
            int missChance = RegenMissChance(card);
            if (BattleRandom.Chance(missChance))
            {
                card.regenerationStacks--;
                BattleLog.Status(card, $"<color=#5DFFB0>{card.DisplayName}'s Regeneration fails and loses a stack (x{card.regenerationStacks} left, {missChance}% chance)</color>");
            }
            else
            {
                int healAmount = Mathf.RoundToInt(card.maxHealth * card.regenPercent * card.regenerationStacks);
                BattleLog.From(card.regenSource, () => card.Heal(healAmount));
            }
        }

        // Burn damage (a miss puts the fire out: every stack is removed)
        if (card.burnStacks > 0 && card.IsAlive)
        {
            int missChance = BurnMissChance(card);
            if (BattleRandom.Chance(missChance))
            {
                BattleLog.Status(card, $"<color=#FF8A3D>The burn fizzles out on {card.DisplayName}! All {card.burnStacks} stacks removed ({missChance}% chance)</color>");
                card.burnStacks = 0;
                card.healingReduction = 0f;
            }
            else
            {
                int burnDamage = Mathf.Max(1, Mathf.RoundToInt(card.maxHealth * card.burnPercent * card.burnStacks));
                BattleLog.From(card.burnSource, () => card.TakeTrueDamage(burnDamage, DamageKind.Burn));
            }
        }

        // Poison damage (a miss cures it: every stack is removed)
        if (card.poisonStacks > 0 && card.IsAlive)
        {
            int missChance = PoisonMissChance(card);
            if (BattleRandom.Chance(missChance))
            {
                BattleLog.Status(card, $"<color=#7CFC6A>The poison misses {card.DisplayName} and wears off! All {card.poisonStacks} stacks removed ({missChance}% chance)</color>");
                card.poisonStacks = 0;
                card.poisonTurns = 0;
            }
            else
            {
                int poisonDamage = card.poisonFlat + Mathf.RoundToInt(card.maxHealth * card.poisonPercent * card.poisonStacks);
                BattleLog.From(card.poisonSource, () => card.TakeTrueDamage(poisonDamage, DamageKind.Poison));
                card.poisonTurns++;
            }
        }

        if (!card.IsAlive) return false;
        card.skipReason = null;

        // Shield and immunity count down on the owner's turn
        if (card.shieldTurns > 0 && --card.shieldTurns == 0 && card.shield > 0)
        {
            card.shield = 0;
            card.shieldBurst = 0;
            card.cloudBurn = 0; // Venus: a cloud that fades doesn't burn
            BattleLog.Status(card, $"{card.DisplayName}'s barrier fades");
        }
        if (card.debuffImmuneTurns > 0) card.debuffImmuneTurns--;
        if (card.mirrorCoatTurns > 0 && --card.mirrorCoatTurns == 0) BattleLog.Status(card, $"{card.DisplayName}'s Mirror Coat fades");
        if (card.soulLinkTurns > 0 && --card.soulLinkTurns == 0) BattleLog.Status(card, $"{card.DisplayName}'s Death's Elegy fades");

        // Silence countdown
        if (card.silenceTurns > 0)
        {
            card.silenceTurns--;
            if (card.silenceTurns == 0) BattleLog.Status(card, $"{card.DisplayName} is no longer silenced");
        }

        // Endurance countdown
        if (card.hasEndurance && card.enduranceTurns > 0)
        {
            card.enduranceTurns--;
            if (card.enduranceTurns == 0)
            {
                card.hasEndurance = false;
                BattleLog.Status(card, $"{card.DisplayName}'s Endurance faded");
            }
        }
        return true;
    }

    /// <summary>Stun / Freeze / Sleep: returns false (and sets skipReason) if this turn is skipped.
    /// 3v3: called for every card turn, so a Stun only skips the team's next card.</summary>
    public static bool ConsumeSkip(CardRuntime card)
    {
        card.skipReason = null;
        if (card.isStunned)
        {
            card.isStunned = false; // Clear stun after skipping turn
            card.skipReason = "stunned";
            return false;
        }
        if (card.frozen)
        {
            card.frozen = false;
            card.skipReason = "frozen";
            return false;
        }
        if (card.sleepTurns > 0)
        {
            card.sleepTurns--;
            card.skipReason = "asleep";
            return false;
        }

        return true;
    }
}
