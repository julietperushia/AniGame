using UnityEngine;

/// <summary>Joker (Poker Hand series, Dec 2026): a wild card that always stays in YOUR TEAM's hand.</summary>
[CreateAssetMenu(menuName = "Talents/Passive/Joker")]
public class Joker : PassiveTalent
{
    [Tooltip("Damage bonus of the next hit per point of the hand's Score (0.5 = +50% per point). Every Poker Hand talent shares this number.")]
    [SeriesShared] [BalancerFixed] public float bonusPerScore = 0.5f;

    public override TalentSeries Series => TalentSeries.PokerHand;
    public override string DefaultName => "Joker";
    public override string DefaultDescription =>
        "YOUR TEAM's hand always holds a Joker: a wild card that counts as any card, so only 4 cards are drawn and FIVE OF A KIND (Score 15) is possible.";

    public override void OnBattleStart(CardRuntime self, CardRuntime enemy)
    {
        PokerHand.Open(self);
        self.pokerJoker = true;
    }
}
