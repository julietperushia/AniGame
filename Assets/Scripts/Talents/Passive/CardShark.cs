using UnityEngine;

/// <summary>Card Shark (Poker Hand series, Dec 2026): more cards when ALLIES attack or are attacked; strong hands drain Mana.</summary>
[CreateAssetMenu(menuName = "Talents/Passive/CardShark")]
public class CardShark : PassiveTalent
{
    [Tooltip("Chance to draw 1 card when ALLIES attack or are attacked (0.3 = 30%).")]
    public float drawChance = 0.3f;
    [Tooltip("Mana the ENEMIES lose when YOUR TEAM plays Three of a Kind or better.")]
    public int manaDrain = 30;
    [Tooltip("Damage bonus of the next hit per point of the hand's Score (0.5 = +50% per point). Every Poker Hand talent shares this number.")]
    [SeriesShared] [BalancerFixed] public float bonusPerScore = 0.5f;

    public override TalentSeries Series => TalentSeries.PokerHand;
    public override string DefaultName => "Card Shark";
    public override string DefaultDescription =>
        $"When ALLIES attack or are attacked, {PctF(drawChance)} chance to draw 1 card. When YOUR TEAM plays THREE OF A KIND or better, the ENEMIES lose {Num(manaDrain)} Mana.";

    public override void OnBattleStart(CardRuntime self, CardRuntime enemy) => PokerHand.Open(self);
}
