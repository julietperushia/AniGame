using UnityEngine;

/// <summary>Minerals (Alchemy series, Dec 2026): normal attacks on ALLIES may give Minerals; its potion powers the next attack and burns.</summary>
[CreateAssetMenu(menuName = "Talents/Passive/Minerals")]
public class Minerals : PassiveTalent
{
    [Tooltip("Chance that a normal attack hitting ALLIES gives 1 Minerals (0.3 = 30%).")]
    public float gainChance = 0.3f;
    [Tooltip("Minerals Potion brewed from 1 Minerals: the next normal attack of ALLIES deals this much more (0.1 = +10%).")]
    public float boost1 = 0.1f;
    [Tooltip("Minerals Potion brewed from 2 Minerals: damage bonus of the next normal attack.")]
    public float boost2 = 0.2f;
    [Tooltip("Minerals Potion brewed from 3 Minerals: damage bonus of the next normal attack.")]
    public float boost3 = 0.4f;
    [Tooltip("Burn stacks (Blaze's Burn) that attack inflicts: brewed from 1 / 2 / 3 Minerals.")]
    [BalancerFixed] public int burn1 = 0;
    [BalancerFixed] public int burn2 = 1;
    [BalancerFixed] public int burn3 = 2;
    [Tooltip("Elixir (3 different ingredients): heal, % of max HP. Every Alchemy talent shares this number.")]
    [SeriesShared] [BalancerFixed] public float elixirHeal = 0.15f;

    public override TalentSeries Series => TalentSeries.Alchemy;
    public override string DefaultName => "Minerals";
    public override string DefaultDescription =>
        $"Each time ALLIES are hit by a normal attack, YOUR TEAM has a {PctF(gainChance)} chance to get 1 Minerals. " +
        $"Minerals Potion: the next normal attack of ALLIES that lands deals {PctF(boost1)} / {PctF(boost2)} / {PctF(boost3)} more damage " +
        $"and inflicts {burn1} / {burn2} / {burn3} Burn stacks like Blaze (brewed from 1 / 2 / 3 Minerals).";

    public float BoostFor(int n) => n >= 3 ? boost3 : n == 2 ? boost2 : boost1;
    public int BurnFor(int n) => Mathf.Max(0, n >= 3 ? burn3 : n == 2 ? burn2 : burn1);

    public override void OnBattleStart(CardRuntime self, CardRuntime enemy) => Alchemy.Open(self);
}
