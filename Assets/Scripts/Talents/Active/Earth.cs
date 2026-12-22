using UnityEngine;

/// <summary>Earth (Solar System series, Dec 2026): a 3-round orbit. Heals, and THIS CARD gains DEF for the rest of the battle.</summary>
[CreateAssetMenu(menuName = "Talents/Active/Earth")]
public class Earth : ActiveTalent, IOrbitTalent
{
    [Tooltip("Rounds one orbit takes. On an orbit Earth is cast for free.")]
    [BalancerFixed] [LowerIsBetter] public int orbit = 3;
    [Tooltip("Heal in % of max HP (0.06 = 6%).")]
    public float healPercent = 0.06f;
    [Tooltip("DEF THIS CARD gains for the rest of the battle, in % of its base DEF (0.04 = 4%).")]
    public float defPercent = 0.04f;

    public override TalentSeries Series => TalentSeries.SolarSystem;
    public override string DefaultName => "Earth";
    public override string DefaultDescription =>
        $"Orbit: {N(orbit, "round")}. Heal {PctF(healPercent)} of max HP, and THIS CARD gains {PctF(defPercent)} DEF for the rest of the battle.";

    public int OrbitRounds => orbit;
    public void OnOrbit(CardRuntime self, CardRuntime enemy) { }

    public override void OnBattleStart(CardRuntime self, CardRuntime enemy) => SolarSystem.Register(self, this, orbit);

    public override void Activate(CardRuntime self, CardRuntime enemy)
    {
        self.Heal(Mathf.Max(1, Mathf.RoundToInt(self.maxHealth * Scaled(healPercent, self))));
        int gain = Mathf.Max(1, Mathf.RoundToInt(self.SelfBaseDefense(this) * Scaled(defPercent, self)));
        self.defense += gain;
        BattleLog.Info($"<color=#FFA726>[Earth] {self.ActorName} takes root: +{gain} DEF for good</color>");
    }
}
