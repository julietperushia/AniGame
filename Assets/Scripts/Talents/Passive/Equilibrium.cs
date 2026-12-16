using UnityEngine;

/// <summary>Equilibrium (Yin &amp; Yang series, Dec 2026): THIS CARD is NEUTRAL. While the Balance stays near 0, ALLIES take less and deal more
/// (CardRuntime.DamageMultiplier).</summary>
[CreateAssetMenu(menuName = "Talents/Passive/Equilibrium")]
public class Equilibrium : PassiveTalent
{
    [Tooltip("While the Balance is within -range..+range, ALLIES take this much less damage (0.15 = 15%)...")]
    public float damageCut = 0.15f;
    [Tooltip("...and deal this much more (0.1 = 10%).")]
    public float damageBoost = 0.1f;
    [Tooltip("Balance range that counts as balanced (1 = from -1 to +1).")]
    public int range = 1;

    public override TalentSeries Series => TalentSeries.YinYang;
    public override string DefaultName => "Equilibrium";
    public override string DefaultDescription =>
        $"THIS CARD always counts as a NEUTRAL card. While the meter is between -{range} and +{range}, ALLIES take {PctF(damageCut)} less damage and deal {PctF(damageBoost)} more damage.";

    public override void OnBattleStart(CardRuntime self, CardRuntime enemy)
    {
        SeriesElement.Lock(self, this, CardElement.Neutral);
        self.equilibriumGuard = Mathf.Max(self.equilibriumGuard, Mathf.Clamp01(Scaled(damageCut, self)));
        self.equilibriumBoost = Mathf.Max(self.equilibriumBoost, Scaled(damageBoost, self));
        self.equilibriumRange = Mathf.Max(0, range);
    }
}
