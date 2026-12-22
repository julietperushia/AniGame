using UnityEngine;

/// <summary>Sun Core (Solar System series, Dec 2026): the center. YOUR planets orbit 1 round faster (min 1), and Planetary Alignment
/// gives more than the series' 5%. The Sun has no orbit: it never counts toward an Alignment.</summary>
[CreateAssetMenu(menuName = "Talents/Passive/SunCore")]
public class SunCore : PassiveTalent
{
    [Tooltip("Planetary Alignment gives ALLIES this much to all stats for the round, instead of the series' 5% (0.08 = 8%).")]
    public float alignBonus = 0.08f;

    public override TalentSeries Series => TalentSeries.SolarSystem;
    public override string DefaultName => "Sun Core";
    public override string DefaultDescription =>
        $"All YOUR planets orbit 1 round faster (min 1), and Planetary Alignment gives ALLIES +{PctF(alignBonus)} to all stats instead of +{P(SolarSystem.SeriesAlign)}. " +
        "The Sun has no orbit: it doesn't count toward an Alignment.";

    public override void OnBattleStart(CardRuntime self, CardRuntime enemy)
    {
        self.sunCore = true;
        self.sunAlign = Mathf.Max(self.sunAlign, Scaled(alignBonus, self));
    }
}
