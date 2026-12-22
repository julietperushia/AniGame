using UnityEngine;

/// <summary>Mercury (Solar System series, Dec 2026): a 1-round orbit. Every orbit ALLIES gain SPD (up to 10 stacks); at max stacks
/// ALLIES deal more damage.</summary>
[CreateAssetMenu(menuName = "Talents/Passive/Mercury")]
public class Mercury : PassiveTalent, IOrbitTalent
{
    [Tooltip("Rounds one orbit takes (1 = every round).")]
    [BalancerFixed] [LowerIsBetter] public int orbit = 1;
    [Tooltip("Every orbit, ALLIES gain this part of their base SPD (0.02 = 2%).")]
    public float speedPerStack = 0.02f;
    [Tooltip("SPD stacks Mercury can give.")]
    [BalancerFixed] public int maxStacks = 10;
    [Tooltip("At max stacks, ALLIES deal this much more damage (0.05 = 5%).")]
    public float maxStackDamage = 0.05f;

    public override TalentSeries Series => TalentSeries.SolarSystem;
    public override string DefaultName => "Mercury";
    public override string DefaultDescription =>
        $"Orbit: {N(orbit, "round")}. Each orbit, ALLIES gain {PctF(speedPerStack)} SPD (max {maxStacks} stacks). At max stacks, ALLIES deal {PctF(maxStackDamage)} more damage.";

    public int OrbitRounds => orbit;

    public override void OnBattleStart(CardRuntime self, CardRuntime enemy) => SolarSystem.Register(self, this, orbit);

    public void OnOrbit(CardRuntime self, CardRuntime enemy)
    {
        int max = Mathf.Max(1, maxStacks);
        if (self.mercuryStacks >= max) return;
        int gain = Mathf.Max(1, Mathf.RoundToInt(self.baseSpeed * Scaled(speedPerStack, self)));
        self.speed += gain;
        self.mercuryStacks++;
        BattleLog.Passive(self, $"<color=#FFA726>[Mercury] {self.DisplayName} +{gain} SPD (stack {self.mercuryStacks}/{max})</color>");
        if (self.mercuryStacks < max) return;
        self.mercuryBoost = Mathf.Max(self.mercuryBoost, SolarSystem.RarityOnly(self, maxStackDamage));
        BattleLog.Passive(self, $"<color=#FFA726>[Mercury] Max stacks: {self.DisplayName} deals +{self.mercuryBoost * 100f:0.#}% damage</color>");
    }
}
