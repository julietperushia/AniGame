using UnityEngine;

[CreateAssetMenu(menuName = "Talents/Active/Flurry")]
public class Flurry : ActiveTalent
{
    [Tooltip("Number of hits.")]
    [BalancerFixed] public int hits = 3;
    [Tooltip("Damage of each hit, as a multiple of a normal attack (0.45 = 45%).")]
    public float atkPercent = 0.45f;
    [Tooltip("Break: DEF the enemy loses for good per landed hit, in % of its base DEF (0.03 = 3%).")]
    public float defBreak = 0.03f;
    [Tooltip("Armor Rend: bonus true damage per landed hit, in % of the enemy's max HP (0.02 = 2%).")]
    public float rendPercent = 0.02f;
    [Tooltip("Healing Sprout: heal per landed hit, in % of your max HP (0.03 = 3%).")]
    public float sproutHeal = 0.03f;
    [Tooltip("Chance that a landed hit also does one of Break / Armor Rend / Healing Sprout (0.4 = 40%; was always).")]
    public float effectChance = 0.4f;
    [Tooltip("Mana for this turn per hit, as a part of a no-skill turn's Mana (0.35 = 35% each).")]
    [BalancerFixed] public float manaPerHit = 0.35f;

    public override string DefaultName => "Flurry";
    public override string DefaultDescription =>
        $"THIS CARD strikes {N(hits, "time")} for {PctF(atkPercent)} of a normal attack each. Every hit can crit or be evaded, and a hit that lands has {PctF(effectChance, 1f)} chance to also do one at random: " +
        $"Break (the enemy loses {P(defBreak)} of its base DEF for good), Armor Rend (+{P(rendPercent)} of its max HP as true damage) or Healing Sprout (ALLIES heal {P(sproutHeal)} of max HP). " +
        $"Each hit gives ALLIES {P(manaPerHit)} of a normal turn's Mana.";

    public override void Activate(CardRuntime self, CardRuntime enemy)
    {
        var engine = BattleLog.Current;
        if (engine == null) return;
        int made = 0;
        for (int i = 0; i < hits && self.IsAlive && enemy.IsAlive; i++)
        {
            engine.PerformAttack(self, enemy, new BattleEngine.AttackOptions { skillHit = true, multiplier = Scaled(atkPercent, self) });
            made++;
            if (self.lastAttackLanded && self.IsAlive && enemy.IsAlive) Bonus(self, enemy);
        }
        if (manaPerHit > 0f) self.turnManaShare = Mathf.Max(self.turnManaShare, made * manaPerHit);
    }

    void Bonus(CardRuntime self, CardRuntime enemy)
    {
        if (BattleRandom.Value >= Mathf.Clamp01(Scaled(effectChance, self))) return; // 25 Dec 2026: was every landed hit
        switch (BattleRandom.Range(0, 3))
        {
            case 0:
                int loss = Mathf.RoundToInt(enemy.baseDefense * defBreak);
                if (loss <= 0) return;
                enemy.defense -= loss;
                BattleLog.Info($"<color=#F4511E>[Flurry] Break: {enemy.DisplayName} DEF -{loss}</color>");
                break;
            case 1:
                int rend = Mathf.Max(1, Mathf.RoundToInt(enemy.maxHealth * rendPercent));
                BattleLog.Info("<color=#F4511E>[Flurry] Armor Rend!</color>");
                enemy.TakeTrueDamage(rend, DamageKind.True);
                break;
            default:
                int heal = Mathf.Max(1, Mathf.RoundToInt(self.maxHealth * sproutHeal));
                BattleLog.Info("<color=#7CFC6A>[Flurry] Healing Sprout!</color>");
                self.Heal(heal);
                break;
        }
    }
}
