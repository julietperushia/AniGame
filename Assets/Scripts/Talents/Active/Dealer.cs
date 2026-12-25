using UnityEngine;

/// <summary>Dealer (Poker Hand series, Dec 2026): draws 2 cards; over 5 cards, the best hand stays.</summary>
[CreateAssetMenu(menuName = "Talents/Active/Dealer")]
public class Dealer : ActiveTalent
{
    [Tooltip("Cards drawn per cast.")]
    [BalancerFixed] public int cards = 2;
    [Tooltip("Damage bonus of the next hit per point of the hand's Score (0.5 = +50% per point). Every Poker Hand talent shares this number.")]
    [SeriesShared] [BalancerFixed] public float bonusPerScore = 0.5f;

    public override TalentSeries Series => TalentSeries.PokerHand;
    public override string DefaultName => "Dealer";
    public override string DefaultDescription =>
        $"Draw {N(cards, "card")} into YOUR TEAM's hand. With more than 5 cards, the 5 that make the best hand stay and the others are thrown away.";

    public override void OnBattleStart(CardRuntime self, CardRuntime enemy) => PokerHand.Open(self);

    public override void Activate(CardRuntime self, CardRuntime enemy)
    {
        PokerHand.Open(self);
        PokerHand.Deal(self, Mathf.Max(1, cards), "Dealer", true);
    }
}
