using UnityEngine;

/// <summary>Pigments (Alchemy series, Dec 2026): ALLIES' attacks may give Pigments; its potion makes extra attacks at once.</summary>
[CreateAssetMenu(menuName = "Talents/Passive/Pigments")]
public class Pigments : PassiveTalent
{
    [Tooltip("Chance that a normal attack of ALLIES gives 1 Pigments (0.3 = 30%).")]
    public float gainChance = 0.3f;
    [Tooltip("THIS CARD's own attacks: the chance is multiplied by this (2 = double).")]
    [BalancerFixed] public float ownAttackMultiplier = 2f;
    [Tooltip("Pigments Potion: attacks made at once, brewed from 1 / 2 / 3 Pigments.")]
    [BalancerFixed] public int attacks1 = 1;
    [BalancerFixed] public int attacks2 = 2;
    [BalancerFixed] public int attacks3 = 4;
    [Tooltip("Each potion attack is a normal attack for this share of its damage (0.3 = 30%).")]
    public float attackDamage = 0.3f;
    [Tooltip("Chance that a potion attack gives 1 Pigments (0.15 = 15%).")]
    [LowerIsBetter] public float potionAttackChance = 0.15f;
    [Tooltip("Elixir (3 different ingredients): heal, % of max HP. Every Alchemy talent shares this number.")]
    [SeriesShared] [BalancerFixed] public float elixirHeal = 0.15f;

    public override TalentSeries Series => TalentSeries.Alchemy;
    public override string DefaultName => "Pigments";
    public override string DefaultDescription =>
        $"Each normal attack of ALLIES has a {PctF(gainChance)} chance to give YOUR TEAM 1 Pigments ({ownAttackMultiplier:0.#}x the chance for THIS CARD's own attacks). " +
        $"Pigments Potion: ALLIES attack {attacks1} / {attacks2} / {attacks3} times at once (brewed from 1 / 2 / 3 Pigments), each a normal attack for " +
        $"{PctF(attackDamage)} of its damage with every on-hit effect; these attacks give Pigments only {PctF(potionAttackChance)} of the time.";

    public int AttacksFor(int n) => Mathf.Max(0, n >= 3 ? attacks3 : n == 2 ? attacks2 : attacks1);

    public override void OnBattleStart(CardRuntime self, CardRuntime enemy) => Alchemy.Open(self);
}
