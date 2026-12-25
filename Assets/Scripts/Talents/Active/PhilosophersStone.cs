using UnityEngine;

/// <summary>Philosopher's Stone (Alchemy series, Dec 2026): adds the ingredients that complete a brew.</summary>
[CreateAssetMenu(menuName = "Talents/Active/PhilosophersStone")]
public class PhilosophersStone : ActiveTalent
{
    [Tooltip("Elixir (3 different ingredients): heal, % of max HP. Every Alchemy talent shares this number.")]
    [SeriesShared] [BalancerFixed] public float elixirHeal = 0.15f;

    public override TalentSeries Series => TalentSeries.Alchemy;
    public override string DefaultName => "Philosopher's Stone";
    public override string DefaultDescription =>
        "Acts on YOUR TEAM's ingredients: with 1 or none, add 2 of the same random ingredient; with 2 of the same, add a third one of it; " +
        "with 2 different ones, add the missing kind (an Elixir).";

    public override void OnBattleStart(CardRuntime self, CardRuntime enemy) => Alchemy.Open(self);

    public override void Activate(CardRuntime self, CardRuntime enemy)
    {
        Alchemy.Open(self);
        var p = self.pouch;
        if (p.Count <= 1)
        {
            var ing = (Ingredient)BattleRandom.Range(0, 3);
            Alchemy.Gain(self, ing, "Philosopher's Stone", 2);
        }
        else if (p[0] == p[1]) Alchemy.Gain(self, (Ingredient)p[0], "Philosopher's Stone");
        else Alchemy.Gain(self, (Ingredient)(3 - p[0] - p[1]), "Philosopher's Stone");
    }
}
