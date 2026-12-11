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
    [Tooltip("Mana for this turn per hit, as a part of a no-skill turn's Mana (0.35 = 35% each).")]
    [BalancerFixed] public float manaPerHit = 0.35f;

    public override string DefaultName => "Flurry";
    public override string DefaultDescription =>
        $"Strike {N(hits, "time")} for {PctF(atkPercent)} of a normal attack each ({PctF(atkPercent * hits)} in total). Every hit can crit and be evaded on its own, " +
        "and counts as a normal attack (lifesteal and on-hit effects apply). Every hit that lands also does one of these at random: " +
        $"Break (the enemy loses {P(defBreak)} of its base DEF for good), Armor Rend (+{P(rendPercent)} of its max HP as true damage) or Healing Sprout (you heal {P(sproutHeal)} of your max HP). " +
        $"Each hit counts as an attack for Mana: this turn gives {P(manaPerHit)} of a normal turn's Mana per hit instead of the usual 10 after a skill.";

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
