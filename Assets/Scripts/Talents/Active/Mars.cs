using UnityEngine;

/// <summary>Mars (Solar System series, Dec 2026): a 4-round orbit. THIS CARD gains ATK and crit rate for 1 round; its critical hits speed
/// Mars's orbit up.</summary>
[CreateAssetMenu(menuName = "Talents/Active/Mars")]
public class Mars : ActiveTalent, IOrbitTalent
{
    [Tooltip("Rounds one orbit takes. On an orbit Mars is cast for free.")]
    [BalancerFixed] [LowerIsBetter] public int orbit = 4;
    [Tooltip("ATK THIS CARD gains for 1 round, in % of its base ATK (30 = +30%).")]
    public int atkBonus = 30;
    [Tooltip("Crit rate THIS CARD gains for 1 round (30 = +30%).")]
    public int critBonus = 30;
    [Tooltip("Every critical hit THIS CARD lands speeds Mars's orbit up by this many rounds.")]
    [BalancerFixed] public int roundsPerCrit = 1;

    public override TalentSeries Series => TalentSeries.SolarSystem;
    public override string DefaultName => "Mars";
    public override string DefaultDescription =>
        $"Orbit: {N(orbit, "round")}. THIS CARD gains {Pct(atkBonus)} ATK and {Pct(critBonus)} crit rate for 1 round. " +
        $"Every time THIS CARD lands a critical hit, Mars's orbit speeds up by {N(roundsPerCrit, "round")}.";

    public int OrbitRounds => orbit;
    public void OnOrbit(CardRuntime self, CardRuntime enemy) { }

    public override void OnBattleStart(CardRuntime self, CardRuntime enemy) => SolarSystem.Register(self, this, orbit);

    public override void Activate(CardRuntime self, CardRuntime enemy)
    {
        var holder = self.Holder(this);
        int atk = Scaled(atkBonus, self), crit = Scaled(critBonus, self);
        self.AddTimedBuff(atk, 0, 1, holder);
        self.marsCrit = crit;
        self.marsRound = BattleLog.Current != null ? BattleLog.Current.Round : 0;
        self.marsOwner = holder;
        BattleLog.Info($"<color=#FFA726>[Mars] War! {self.ActorName} +{atk}% ATK and +{crit}% crit rate this round</color>");
    }

    public override void OnAfterAttack(CardRuntime self, CardRuntime enemy)
    {
        if (self.lastAttackLanded && self.lastAttackWasCrit) SolarSystem.Accelerate(self, this, Mathf.Max(1, roundsPerCrit), "a critical hit");
    }
}
