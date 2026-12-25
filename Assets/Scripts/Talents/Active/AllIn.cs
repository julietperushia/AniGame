using UnityEngine;

/// <summary>All In (Poker Hand series, Dec 2026): plays the hand now; it counts as at least One Pair.</summary>
[CreateAssetMenu(menuName = "Talents/Active/AllIn")]
public class AllIn : ActiveTalent
{
    [Tooltip("Damage bonus of the next hit per point of the hand's Score (0.5 = +50% per point). Every Poker Hand talent shares this number.")]
    [SeriesShared] [BalancerFixed] public float bonusPerScore = 0.5f;

    public override TalentSeries Series => TalentSeries.PokerHand;
    public override string DefaultName => "All In";
    public override string DefaultDescription => "Play YOUR TEAM's hand now, even with fewer than 5 cards. It counts as at least ONE PAIR.";

    public override void OnBattleStart(CardRuntime self, CardRuntime enemy) => PokerHand.Open(self);

    public override void Activate(CardRuntime self, CardRuntime enemy)
    {
        PokerHand.Open(self);
        PokerHand.Play(self, true);
    }
}
