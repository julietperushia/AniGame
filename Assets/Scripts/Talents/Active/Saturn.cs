using UnityEngine;

/// <summary>Saturn (Solar System series, Dec 2026): a 6-round orbit. ALLIES get rings that each take part of one normal attack; a fading
/// ring may speed Saturn's orbit up.</summary>
[CreateAssetMenu(menuName = "Talents/Active/Saturn")]
public class Saturn : ActiveTalent, IOrbitTalent
{
    [Tooltip("Rounds one orbit takes. On an orbit Saturn is cast for free.")]
    [BalancerFixed] [LowerIsBetter] public int orbit = 6;
    [Tooltip("Rings each cast creates (they add up).")]
    [BalancerFixed] public int rings = 2;
    [Tooltip("Each ring takes this part of one normal attack, then fades (0.6 = 60%, max 95%).")]
    public float absorb = 0.6f;
    [Tooltip("Chance a fading ring speeds Saturn's orbit up by 1 round (0.3 = 30%).")]
    public float accelChance = 0.3f;

    public override TalentSeries Series => TalentSeries.SolarSystem;
    public override string DefaultName => "Saturn";
    public override string DefaultDescription =>
        $"Orbit: {N(orbit, "round")}. ALLIES get {N(rings, "ring")}: each takes {PctF(absorb, 0.95f)} of one normal attack, then fades. " +
        $"Each fading ring has a {P(accelChance)} chance to speed Saturn's orbit up by 1 round.";

    public int OrbitRounds => orbit;
    public void OnOrbit(CardRuntime self, CardRuntime enemy) { }

    public override void OnBattleStart(CardRuntime self, CardRuntime enemy) => SolarSystem.Register(self, this, orbit);

    public override void Activate(CardRuntime self, CardRuntime enemy)
    {
        int n = Mathf.Max(1, rings);
        self.saturnRings += n;
        self.saturnAbsorb = Mathf.Min(0.95f, Scaled(absorb, self));
        self.saturnAccel = Mathf.Clamp01(accelChance);
        self.saturnSource = this;
        BattleLog.Info($"<color=#FFA726>[Saturn] {self.DisplayName} gets {n} rings ({self.saturnRings}, each takes {self.saturnAbsorb * 100f:0}% of a normal attack)</color>");
    }
}
