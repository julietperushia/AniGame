using UnityEngine;

/// <summary>Jupiter (Solar System series, Dec 2026): a 5-round orbit. Heals part of the missing HP, and its gravity slows the ENEMIES for good.</summary>
[CreateAssetMenu(menuName = "Talents/Active/Jupiter")]
public class Jupiter : ActiveTalent, IOrbitTalent
{
    [Tooltip("Rounds one orbit takes. On an orbit Jupiter is cast for free.")]
    [BalancerFixed] [LowerIsBetter] public int orbit = 5;
    [Tooltip("Heal in % of missing HP (0.2 = 20%).")]
    public float missingHeal = 0.2f;
    [Tooltip("The ENEMIES lose this part of their base SPD for the rest of the battle (0.05 = 5%).")]
    public float slowPercent = 0.05f;

    public override TalentSeries Series => TalentSeries.SolarSystem;
    public override string DefaultName => "Jupiter";
    public override string DefaultDescription =>
        $"Orbit: {N(orbit, "round")}. Heal {PctF(missingHeal)} of missing HP, and Jupiter's gravity cuts the ENEMIES' SPD by {PctF(slowPercent)} for the rest of the battle.";

    public int OrbitRounds => orbit;
    public void OnOrbit(CardRuntime self, CardRuntime enemy) { }

    public override void OnBattleStart(CardRuntime self, CardRuntime enemy) => SolarSystem.Register(self, this, orbit);

    public override void Activate(CardRuntime self, CardRuntime enemy)
    {
        int missing = self.maxHealth - self.health;
        if (missing > 0) self.Heal(Mathf.Max(1, Mathf.RoundToInt(missing * Scaled(missingHeal, self))));
        int cut = Mathf.Max(1, Mathf.RoundToInt(enemy.baseSpeed * Scaled(slowPercent, self)));
        enemy.speed = Mathf.Max(1, enemy.speed - cut);
        BattleLog.Info($"<color=#FFA726>[Jupiter] Gravity pulls on {enemy.DisplayName}: -{cut} SPD for good</color>");
    }
}
