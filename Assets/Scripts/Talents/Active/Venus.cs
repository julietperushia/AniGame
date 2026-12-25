using UnityEngine;

/// <summary>Venus (Solar System series, Dec 2026): a 2-round orbit. ALLIES get a Cloud barrier; when it breaks, the ENEMIES burn.</summary>
[CreateAssetMenu(menuName = "Talents/Active/Venus")]
public class Venus : ActiveTalent, IOrbitTalent
{
    [Tooltip("Rounds one orbit takes. On an orbit Venus is cast for free.")]
    [BalancerFixed] [LowerIsBetter] public int orbit = 2;
    [Tooltip("Cloud barrier in % of max HP (0.08 = 8%).")]
    public float cloudPercent = 0.08f;
    [Tooltip("Burn stacks the ENEMIES get when the barrier breaks...")]
    [BalancerFixed] public int burnStacks = 1;
    [Tooltip("...with this chance (0.4 = 40%; user change 25 Dec 2026: was always).")]
    public float burnChance = 0.4f;

    public override TalentSeries Series => TalentSeries.SolarSystem;
    public override string DefaultName => "Venus";
    public override string DefaultDescription =>
        $"Orbit: {N(orbit, "round")}. ALLIES get a Cloud barrier of {PctF(cloudPercent)} of max HP. When the barrier breaks, {PctF(burnChance, 1f)} chance that the ENEMIES get {N(burnStacks, "Burn stack")}. " +
        "Recasting refreshes it and keeps the bigger barrier.";

    public int OrbitRounds => orbit;
    public void OnOrbit(CardRuntime self, CardRuntime enemy) { }

    public override void OnBattleStart(CardRuntime self, CardRuntime enemy) => SolarSystem.Register(self, this, orbit);

    public override void Activate(CardRuntime self, CardRuntime enemy)
    {
        int b = Mathf.Max(1, Mathf.RoundToInt(self.maxHealth * Scaled(cloudPercent, self)));
        self.shield = Mathf.Max(self.shield, b); // like Burst Barrier: a new cloud doesn't stack on the old barrier
        self.cloudBurn = Mathf.Max(self.cloudBurn, Mathf.Max(1, burnStacks));
        self.cloudBurnChance = Mathf.Clamp01(Scaled(burnChance, self));
        self.cloudSource = this;
        BattleLog.Info($"<color=#FFA726>[Venus] Clouds wrap {self.DisplayName}: a {self.shield} barrier</color>");
    }
}
