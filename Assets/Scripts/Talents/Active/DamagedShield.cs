using UnityEngine;

/// <summary>
/// Damaged Shield (Dec 2026): without a barrier, trade HP for a bigger barrier; with one, cash the barrier in: heal that much
/// and hurt the enemy with a share of it. A barrier under 100 points is cashed in for 1 Mana per point.
/// </summary>
[CreateAssetMenu(menuName = "Talents/Active/DamagedShield")]
public class DamagedShield : ActiveTalent
{
    [Tooltip("No barrier: HP sacrificed, in % of the CURRENT HP (0.25 = 25%). Never below 1 HP.")]
    [LowerIsBetter] public float hpCost = 0.25f;
    [Tooltip("Barrier gained, in % of the HP sacrificed (1.3 = 130%).")]
    public float shieldPercent = 1.3f;
    [Tooltip("With a barrier: heal this part of the barrier removed (1 = 100%).")]
    [BalancerFixed] public float healPercent = 1f;
    [Tooltip("With a barrier: true damage to the enemy, in % of the barrier removed (0.3 = 30%).")]
    public float damagePercent = 0.3f;
    [Tooltip("A barrier smaller than this costs 1 Mana per barrier point instead of the full cost.")]
    [BalancerFixed] [TradeOff] public int cheapBelow = 100;

    public override string DefaultName => "Damaged Shield";
    public override bool ShowManaCost => true;
    public override string ManaCostText => $"Mana cost: {BaseCost} (1 per barrier point when the barrier is under {cheapBelow}).";

    int Cheap(CardRuntime c, int normal) => c != null && c.shield > 0 && c.shield < cheapBelow ? Mathf.Max(1, Mathf.Min(normal, c.shield)) : normal;
    public override int GetManaCost(CardRuntime self) => Cheap(self, base.GetManaCost(self));
    public override int TeamCost(CardRuntime team) => Cheap(team, BaseCost);

    public override string DefaultDescription =>
        $"Without a barrier: sacrifice {P(hpCost)} of ALLIES' current HP and gain a barrier of {PctF(shieldPercent)} of it. " +
        $"With a barrier: remove it, heal ALLIES {P(healPercent)} of it and deal {PctF(damagePercent)} of it to the enemy as true damage.";

    public override void Activate(CardRuntime self, CardRuntime enemy)
    {
        bool was = self.fullScale;
        if (self.shield <= 0)
        {
            int lost = self.PayHealth(Mathf.RoundToInt(self.health * hpCost * DamageCalculator.SkillScale(self))); // 3v3 team vs team: cut like the team's talents
            int barrier = Mathf.Max(0, Mathf.RoundToInt(lost * Scaled(shieldPercent, self)));
            if (barrier <= 0) return;
            self.shield += barrier;
            self.shieldTurns = 0;      // lasts until it breaks
            self.shieldBurst = 0;
            self.shieldManaRegen = 1f;
            BattleLog.Info($"<color=#90A4AE>[Damaged Shield] {self.ActorName} pays {lost} HP for a {barrier} barrier</color>");
            return;
        }
        int s = self.shield;
        self.shield = 0;
        self.shieldTurns = 0;
        self.shieldBurst = 0;
        if (self.cloudBurn > 0) SolarSystem.CloudBreaks(self); // Venus: a cloud in the barrier burns the ENEMIES
        BattleLog.Info($"<color=#90A4AE>[Damaged Shield] {self.ActorName} breaks its own {s} barrier!</color>");
        self.fullScale = true; // the barrier is already in proportion: no 3v3 talent scale on the heal or the hit
        try
        {
            self.Heal(Mathf.Max(1, Mathf.RoundToInt(s * healPercent)));
            int dmg = Mathf.RoundToInt(s * Scaled(damagePercent, self));
            if (dmg > 0 && enemy.IsAlive) enemy.TakeTrueDamage(dmg, DamageKind.True);
        }
        finally { self.fullScale = was; }
    }
}
