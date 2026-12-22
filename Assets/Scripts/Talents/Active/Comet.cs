using UnityEngine;

/// <summary>Comet (Solar System series, Dec 2026): no orbit. A shockwave knocks the ENEMIES' planets back and deals damage, more for every
/// planet it hits.</summary>
[CreateAssetMenu(menuName = "Talents/Active/Comet")]
public class Comet : ActiveTalent
{
    [Tooltip("Damage in % of ATK (0.1 = 10%).")]
    public float atkPercent = 0.1f;
    [Tooltip("Extra % of ATK for every enemy planet the shockwave hits (0.05 = +5%).")]
    public float perPlanet = 0.05f;
    [Tooltip("Rounds every enemy planet is knocked back (its orbit takes longer).")]
    [BalancerFixed] public int knockBack = 1;

    public override TalentSeries Series => TalentSeries.SolarSystem;
    public override string DefaultName => "Comet";
    public override string DefaultDescription =>
        $"No orbit. A shockwave knocks every planet of the ENEMIES back by {N(knockBack, "round")}, dealing damage equal to {PctF(atkPercent)} of ATK, " +
        $"+{PctF(perPlanet)} for each planet it hits.";

    public override void Activate(CardRuntime self, CardRuntime enemy)
    {
        int n = SolarSystem.KnockBack(enemy, Mathf.Max(1, knockBack));
        float p = Scaled(atkPercent, self) + n * Scaled(perPlanet, self);
        int dmg = DamageCalculator.WithElement(DamageCalculator.FromStat(self.SumAttack, p), self, enemy);
        BattleLog.Info($"<color=#FFA726>[Comet] {self.ActorName}'s shockwave{(n > 0 ? $" knocks {n} planet{(n == 1 ? "" : "s")} of {enemy.DisplayName} back" : "")} ({p * 100f:0.#}% of ATK)</color>");
        self.lastDamageDealt = enemy.TakeDamage(dmg, DamageKind.Skill);
    }
}
