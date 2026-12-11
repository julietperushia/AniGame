using UnityEngine;

[CreateAssetMenu(menuName = "Talents/Active/FinalGambit")]
public class FinalGambit : ActiveTalent
{
    [Tooltip("Part of your CURRENT HP you sacrifice (0.25 = 25%). 3v3 team vs team: x the team talent scale.")]
    public float hpPercent = 0.25f;
    [Tooltip("True damage = the HP you lost x this.")]
    public float multiplier = 2f;
    [Tooltip("3v3 team vs team: the multiplier instead (the HP price is cut by the team talent scale there, so each point paid hits harder).")]
    public float teamMultiplier = 2.4f;

    public override string DefaultName => "Final Gambit";
    public override string DefaultDescription =>
        $"Sacrifice {P(hpPercent)} of your current HP (it never drops you below 1 HP and goes past your barrier), then deal true damage equal to {Mul(multiplier)} the HP you lost. " +
        $"3v3 against a team: the price is cut like every team talent, and the damage is {Mul(teamMultiplier)} the HP lost.";

    public override void Activate(CardRuntime self, CardRuntime enemy)
    {
        // 3v3 team vs team (Dec 2026): the HP price is cut like the team's talent damage; the hit uses its own multiplier
        float scale = DamageCalculator.SkillScale(self);
        int lose = Mathf.Max(1, Mathf.RoundToInt(self.health * hpPercent * scale));
        if (lose >= self.health) lose = self.health - 1;
        if (lose <= 0) return;
        int lost = self.PayHealth(lose); // like Blood Pact: the price doesn't break your own barrier
        if (lost <= 0) return;
        float mul = scale < 0.999f ? teamMultiplier : multiplier;
        bool was = self.fullScale;
        self.fullScale = true; // in proportion to the HP paid (already scaled)
        enemy.TakeTrueDamage(Mathf.RoundToInt(lost * Scaled(mul, self)), DamageKind.True);
        self.fullScale = was;
    }
}
