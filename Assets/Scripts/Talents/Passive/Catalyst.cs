using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

/// <summary>
/// Catalyst (reworked 11 Dec 2026): after each of your hits, four separate chances -
/// move one turn of your debuff to the enemy, extend the enemy's debuff, extend your buff, steal one turn of the enemy's buff.
/// "1 turn" lasts through the next turn that matters: countdowns that tick at the END of a turn get 2
/// (the current turn ticks once), countdowns that tick at the START of the owner's turn get 1.
/// </summary>
[CreateAssetMenu(menuName = "Talents/Passive/Catalyst")]
public class Catalyst : PassiveTalent
{
    [FormerlySerializedAs("transferChance")]
    [Tooltip("Chance (%) after each of your hits: one of YOUR debuffs loses 1 turn (stacking ones: 1 stack) and the enemy gets 1 turn (1 stack) of it.")]
    public int debuffMoveChance = 30;
    [FormerlySerializedAs("extendChance")]
    [Tooltip("Chance (%) after each of your hits: one of the ENEMY's debuffs lasts 1 turn longer (Burn, Poison, Bleed: +1 stack).")]
    public int debuffExtendChance = 30;
    [Tooltip("Chance (%) after each of your hits: one of YOUR buffs lasts 1 turn longer.")]
    public int buffExtendChance = 30;
    [Tooltip("Chance (%) after each of your hits: one of the ENEMY's buffs loses 1 turn (Regeneration: 1 stack) and you get 1 turn (1 stack) of it.")]
    public int buffStealChance = 30;

    public override string DefaultName => "Catalyst";
    public override string DefaultDescription =>
        "After each of your hits, each of these can happen on its own: " +
        $"{Pct(debuffMoveChance)} chance one of your debuffs loses 1 turn (or stack) and the enemy gets 1 turn of it; " +
        $"{Pct(debuffExtendChance)} chance one of the enemy's debuffs lasts 1 more turn (Burn, Poison, Bleed: +1 stack); " +
        $"{Pct(buffExtendChance)} chance one of your buffs lasts 1 more turn; " +
        $"{Pct(buffStealChance)} chance one of the enemy's buffs loses 1 turn (or stack) and you get 1 turn of it. " +
        "Buffs: timed ATK/DEF, Endurance, timed barriers, debuff immunity, Mirror Coat, Soul Link, timed lifesteal, Regeneration.";

    public override void OnAfterAttack(CardRuntime self, CardRuntime enemy)
    {
        if (enemy == null || !enemy.IsAlive || !self.IsAlive) return;
        if (BattleRandom.Chance(Scaled(debuffMoveChance, self))) MoveDebuff(self, enemy);
        if (enemy.IsAlive && BattleRandom.Chance(Scaled(debuffExtendChance, self))) ExtendDebuff(self, enemy);
        if (BattleRandom.Chance(Scaled(buffExtendChance, self))) ExtendBuff(self);
        if (enemy.IsAlive && BattleRandom.Chance(Scaled(buffStealChance, self))) StealBuff(self, enemy);
    }

    class Pick
    {
        readonly List<Action> acts = new List<Action>();
        readonly List<string> names = new List<string>();
        public void Add(bool ok, string name, Action a) { if (ok) { acts.Add(a); names.Add(name); } }
        /// <summary>Runs one at random; returns its name (null if there was none).</summary>
        public string Run()
        {
            if (acts.Count == 0) return null;
            int k = BattleRandom.Range(0, acts.Count);
            acts[k]();
            return names[k];
        }
    }

    // ---------------------------------------------------------------- your debuff -> 1 turn of it on the enemy

    static void MoveDebuff(CardRuntime self, CardRuntime e)
    {
        var p = new Pick();
        p.Add(self.burnStacks > 0, "Burn", () =>
        {
            if (--self.burnStacks <= 0) self.healingReduction = 0f;
            StatusEffects.ApplyBurn(e, 1, self.burnPercent, StatusEffects.MaxBurnStacks, 0.75f, self.burnMissBase, self.burnMissPerStack);
        });
        p.Add(self.poisonStacks > 0, "Poison", () =>
        {
            if (--self.poisonStacks <= 0) self.poisonTurns = 0;
            StatusEffects.ApplyPoison(e, 1, self.poisonPercent, self.poisonFlat, self.poisonMissBase, self.poisonMissPerStack);
        });
        p.Add(self.bleedStacks > 0, "Bleed", () =>
        {
            self.bleedStacks--;
            StatusEffects.ApplyBleed(e, 1, self.bleedPercent);
        });
        p.Add(self.hypnoStacks > 0, "Hypnotize", () =>
        {
            self.hypnoStacks--;
            StatusEffects.ApplyHypnotize(e, 1, self.hypnoChancePerStack, self.hypnoSelfDamage, self.hypnoImmuneAfter);
        });
        p.Add(self.blindTurns > 0, "Blind", () =>
        {
            self.blindTurns--;
            bool had = e.blindTurns > 0;
            if (StatusEffects.ApplyBlind(e, 1, self.blindMissChance) && !had)
            { e.blindManaLoss = 0; e.blindManaGain = 0; e.blindMissDamage = 0; e.blindSkillCutChance = 0; } // the miss penalty belonged to the Blind caster
        });
        p.Add(self.silenceTurns > 0, "Silence", () =>
        {
            self.silenceTurns--;
            StatusEffects.ApplySilence(e, 2, false); // counts down at the start of its turn: 2 = its next turn
        });
        p.Add(self.markedTurns > 0, "mark", () =>
        {
            self.markedTurns--;
            StatusEffects.ApplyMark(e, 2, self.markCritBonus); // through your next turn
        });
        p.Add(self.manaBlockTurns > 0, "Mana block", () =>
        {
            self.manaBlockTurns--;
            if (!e.ResistsDebuff()) e.manaBlockTurns = Mathf.Max(e.manaBlockTurns, 1);
        });
        string n = p.Run();
        if (n != null) BattleLog.Passive(self, $"<color=#80CBC4>[Catalyst] {self.DisplayName} sheds 1 turn of its {n} onto {e.DisplayName}</color>");
    }

    // ---------------------------------------------------------------- the enemy's debuff lasts longer

    static void ExtendDebuff(CardRuntime self, CardRuntime e)
    {
        var p = new Pick();
        p.Add(e.blindTurns > 0, "Blind", () => e.blindTurns++);
        p.Add(e.silenceTurns > 0, "Silence", () => e.silenceTurns++);
        p.Add(e.sleepTurns > 0, "Sleep", () => e.sleepTurns++);
        p.Add(e.markedTurns > 0, "mark", () => e.markedTurns++);
        p.Add(e.manaBlockTurns > 0, "Mana block", () => e.manaBlockTurns++);
        p.Add(e.burnStacks > 0 && e.burnStacks < StatusEffects.MaxBurnStacks, "Burn", () => e.burnStacks++);
        p.Add(e.poisonStacks > 0, "Poison", () => e.poisonStacks++);
        p.Add(e.bleedStacks > 0, "Bleed", () => e.bleedStacks++);
        string n = p.Run();
        if (n != null) BattleLog.Passive(self, $"<color=#80CBC4>[Catalyst] {e.DisplayName}'s {n} lasts longer</color>");
    }

    // ---------------------------------------------------------------- your buff lasts longer

    static void ExtendBuff(CardRuntime self)
    {
        var p = new Pick();
        p.Add(self.buffTurnsLeft > 0, "ATK/DEF buff", () => self.buffTurnsLeft++);
        p.Add(self.hasEndurance && self.enduranceTurns > 0, "Endurance", () => self.enduranceTurns++);
        p.Add(self.shield > 0 && self.shieldTurns > 0, "barrier", () => self.shieldTurns++);
        p.Add(self.debuffImmuneTurns > 0, "immunity", () => self.debuffImmuneTurns++);
        p.Add(self.mirrorCoatTurns > 0, "Mirror Coat", () => self.mirrorCoatTurns++);
        p.Add(self.soulLinkTurns > 0, "Soul Link", () => self.soulLinkTurns++);
        p.Add(self.lifestealTurns > 0, "lifesteal boost", () => self.lifestealTurns++);
        string n = p.Run();
        if (n != null) BattleLog.Passive(self, $"<color=#80CBC4>[Catalyst] {self.DisplayName}'s {n} lasts longer</color>");
    }

    // ---------------------------------------------------------------- 1 turn of the enemy's buff becomes yours

    static void StealBuff(CardRuntime self, CardRuntime e)
    {
        var p = new Pick();
        p.Add(e.buffTurnsLeft > 0 && (e.bonusAttack > 0 || e.bonusDefense > 0), "ATK/DEF buff", () =>
        {
            int pa = e.baseAttack > 0 ? Mathf.Max(0, e.bonusAttack) * 100 / e.baseAttack : 0;
            int pd = e.baseDefense > 0 ? Mathf.Max(0, e.bonusDefense) * 100 / e.baseDefense : 0;
            if (--e.buffTurnsLeft <= 0) { e.bonusAttack = 0; e.bonusDefense = 0; }
            self.AddTimedBuff(pa, pd, 2); // ticks at the end of this turn: 2 = through your next turn
        });
        p.Add(e.hasEndurance && e.enduranceTurns > 0, "Endurance", () =>
        {
            if (--e.enduranceTurns <= 0) e.hasEndurance = false;
            StatusEffects.ApplyEndurance(self, 1, e.enduranceReflect, e.enduranceReduction);
        });
        p.Add(e.shield > 0 && e.shieldTurns > 0, "barrier", () =>
        {
            int copy = Mathf.Max(1, Mathf.RoundToInt(e.shield * self.maxHealth / (float)Mathf.Max(1, e.maxHealth)));
            if (--e.shieldTurns <= 0) { e.shield = 0; e.shieldBurst = 0; }
            self.shield += copy;
            self.shieldTurns = Mathf.Max(self.shieldTurns, 1);
        });
        p.Add(e.debuffImmuneTurns > 0, "immunity", () =>
        {
            e.debuffImmuneTurns--;
            self.debuffImmuneTurns = Mathf.Max(self.debuffImmuneTurns, 1);
        });
        p.Add(e.mirrorCoatTurns > 0, "Mirror Coat", () =>
        {
            e.mirrorCoatTurns--;
            if (self.mirrorCoatTurns <= 0) { self.mirrorCoatCut = e.mirrorCoatCut; self.mirrorCoatReflect = e.mirrorCoatReflect; }
            self.mirrorCoatTurns = Mathf.Max(self.mirrorCoatTurns, 1);
        });
        p.Add(e.soulLinkTurns > 0, "Soul Link", () =>
        {
            e.soulLinkTurns--;
            if (self.soulLinkTurns <= 0) { self.soulLinkHeal = e.soulLinkHeal; self.soulLinkShare = e.soulLinkShare; }
            self.soulLinkTurns = Mathf.Max(self.soulLinkTurns, 1);
        });
        p.Add(e.lifestealTurns > 0 && e.lifestealTimed > 0, "lifesteal boost", () =>
        {
            int ls = e.lifestealTimed;
            if (--e.lifestealTurns <= 0) e.lifestealTimed = 0;
            self.AddTimedLifesteal(ls, 2);
        });
        p.Add(e.regenerationStacks > 0, "Regeneration", () =>
        {
            e.regenerationStacks--;
            if (self.regenerationStacks <= 0) self.regenPercent = e.regenPercent;
            self.regenerationStacks++;
        });
        string n = p.Run();
        if (n != null) BattleLog.Passive(self, $"<color=#80CBC4>[Catalyst] {self.DisplayName} steals 1 turn of {e.DisplayName}'s {n}</color>");
    }
}
