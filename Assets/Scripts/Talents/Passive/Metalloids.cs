using UnityEngine;

/// <summary>Metalloids (Alchemy series, Dec 2026): skill hits and critical hits on ALLIES give Metalloids; its potion is a barrier.</summary>
[CreateAssetMenu(menuName = "Talents/Passive/Metalloids")]
public class Metalloids : PassiveTalent
{
    [Tooltip("Metalloids Potion brewed from 1 Metalloids (a 2 + 1 brew's odd one): barrier, % of max HP (0.03 = 3%).")]
    public float shield1 = 0.03f;
    [Tooltip("Metalloids Potion brewed from 2 Metalloids: barrier, % of max HP.")]
    public float shield2 = 0.06f;
    [Tooltip("Metalloids Potion brewed from 3 Metalloids: barrier, % of max HP.")]
    public float shield3 = 0.12f;
    [Tooltip("Elixir (3 different ingredients): heal, % of max HP. Every Alchemy talent shares this number.")]
    [SeriesShared] [BalancerFixed] public float elixirHeal = 0.15f;

    public override TalentSeries Series => TalentSeries.Alchemy;
    public override string DefaultName => "Metalloids";
    public override string DefaultDescription =>
        "Each time ALLIES are hit by a skill or a critical hit, YOUR TEAM gets 1 Metalloids. " +
        $"Metalloids Potion: ALLIES get a barrier of {PctF(shield1)} / {PctF(shield2)} / {PctF(shield3)} of max HP (brewed from 1 / 2 / 3 Metalloids).";

    public float ShieldFor(int n) => n >= 3 ? shield3 : n == 2 ? shield2 : shield1;

    public override void OnBattleStart(CardRuntime self, CardRuntime enemy) => Alchemy.Open(self);
}
