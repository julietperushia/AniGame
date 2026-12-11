using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "Talents/Active/UnluckyCoin")]
public class UnluckyCoin : ActiveTalent
{
    [Tooltip("Sides of the dice (rolls 1 to this).")]
    [BalancerFixed] public int diceSides = 20;
    [Tooltip("Enemy stat lost per point rolled, in % of that stat's base value (0.012 = 1.2%).")]
    public float percentPerRoll = 0.012f;
    [Tooltip("Rolls from this up are a Jackpot: two different enemy stats drop.")]
    [BalancerFixed] public int jackpotFrom = 18;
    [Tooltip("Rolls up to this refund Mana.")]
    [BalancerFixed] public int refundUpTo = 3;
    [Tooltip("Mana refunded on a low roll.")]
    public int refundMana = 50;

    public override string DefaultName => "Unlucky Coin";
    public override string DefaultDescription =>
        $"Roll a {diceSides}-sided dice: one random enemy stat (ATK, DEF, SPD or max HP) drops by the roll x {PctF(percentPerRoll)} of its base value " +
        $"({PctF(percentPerRoll)} to {PctF(percentPerRoll * diceSides)}). Jackpot on {jackpotFrom}+: two different stats drop. " +
        $"A roll of {refundUpTo} or less refunds {refundMana} Mana.";

    public override void Activate(CardRuntime self, CardRuntime enemy)
    {
        int roll = BattleRandom.Range(1, Mathf.Max(1, diceSides) + 1);
        float pct = roll * Scaled(percentPerRoll, self);
        var stats = CoinStats.Pick(roll >= jackpotFrom ? 2 : 1);
        var parts = new List<string>();
        foreach (int s in stats) parts.Add(CoinStats.Change(enemy, s, pct, -1));
        BattleLog.Info($"<color=#FF6B6B>[Unlucky Coin] Rolled {roll}!{(stats.Count > 1 ? " JACKPOT!" : "")} Enemy {string.Join(", ", parts)}</color>");
        if (roll <= refundUpTo && refundMana > 0)
        {
            BattleLog.Info($"<color=#FF6B6B>[Unlucky Coin] Low roll: +{refundMana} Mana back</color>");
            self.GainMana(refundMana);
        }
    }
}
