using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "Talents/Active/LuckyCoin")]
public class LuckyCoin : ActiveTalent
{
    [Tooltip("Sides of the dice (rolls 1 to this).")]
    [BalancerFixed] [TradeOff] public int diceSides = 20;
    [Tooltip("Stat gained per point rolled, in % of that stat's base value (0.012 = 1.2%).")]
    public float percentPerRoll = 0.012f;
    [Tooltip("Rolls from this up are a Jackpot: two different stats rise.")]
    [BalancerFixed] [LowerIsBetter] public int jackpotFrom = 18;
    [Tooltip("Rolls up to this refund Mana.")]
    [BalancerFixed] public int refundUpTo = 3;
    [Tooltip("Mana refunded on a low roll.")]
    public int refundMana = 50;

    public override string DefaultName => "Lucky Coin";
    public override string DefaultDescription =>
        $"Roll a {diceSides}-sided dice: a random stat of THIS CARD (ATK, DEF, SPD or max HP) rises by the roll x {PctF(percentPerRoll)} of its base. " +
        $"{jackpotFrom}+: two stats rise. {refundUpTo} or less: ALLIES get +{refundMana} Mana.";

    public override void Activate(CardRuntime self, CardRuntime enemy)
    {
        int roll = BattleRandom.Range(1, Mathf.Max(1, diceSides) + 1);
        float pct = roll * Scaled(percentPerRoll, self);
        var stats = CoinStats.Pick(roll >= jackpotFrom ? 2 : 1);
        var parts = new List<string>();
        foreach (int s in stats) parts.Add(CoinStats.Change(self, s, pct, +1, this)); // 3v3: THIS CARD's share
        BattleLog.Info($"<color=#7CFC6A>[Lucky Coin] Rolled {roll}!{(stats.Count > 1 ? " JACKPOT!" : "")} {string.Join(", ", parts)}</color>");
        if (roll <= refundUpTo && refundMana > 0)
        {
            BattleLog.Info($"<color=#7CFC6A>[Lucky Coin] Low roll: +{refundMana} Mana back</color>");
            self.GainMana(refundMana);
        }
    }
}

/// <summary>Lucky / Unlucky Coin (Dec 2026): stat changes in % of base stats, so they scale the same in 1v1 and 3v3.</summary>
public static class CoinStats
{
    /// <summary>count different stats out of ATK (0), DEF (1), SPD (2), max HP (3).</summary>
    public static List<int> Pick(int count)
    {
        var all = new List<int> { 0, 1, 2, 3 };
        var picked = new List<int>();
        for (int i = 0; i < count && all.Count > 0; i++)
        {
            int k = BattleRandom.Range(0, all.Count);
            picked.Add(all[k]);
            all.RemoveAt(k);
        }
        return picked;
    }

    /// <summary>Raises (sign +1) or lowers (-1) one stat by pct of its base value. Returns the log text.
    /// holder (3v3, Lucky Coin): the gain is in % of THIS CARD's own share, and SPD goes to that card only.</summary>
    public static string Change(CardRuntime c, int stat, float pct, int sign, Talent holder = null)
    {
        bool own = holder != null && sign > 0 && c.IsTeam;
        string s = sign > 0 ? "+" : "-";
        switch (stat)
        {
            case 0:
            {
                int v = Mathf.Max(1, Mathf.RoundToInt((own ? c.SelfBaseAttack(holder) : c.baseAttack) * pct));
                c.attack += sign * v;
                return $"{s}{v} ATK";
            }
            case 1:
            {
                int v = Mathf.Max(1, Mathf.RoundToInt((own ? c.SelfBaseDefense(holder) : c.baseDefense) * pct));
                c.defense += sign * v;
                return $"{s}{v} DEF";
            }
            case 2:
            {
                int v = Mathf.Max(1, Mathf.RoundToInt((own ? c.SelfBaseSpeed(holder) : c.baseSpeed) * pct));
                if (own) v = c.AddSelfSpeed(holder, v);
                else c.speed += sign * v;
                return $"{s}{v} SPD";
            }
            default:
            {
                int v = Mathf.Max(1, Mathf.RoundToInt((own ? c.SelfBaseHealth(holder) : c.baseMaxHealth) * pct));
                if (sign > 0)
                {
                    c.maxHealth += v;
                    c.Heal(v);
                }
                else
                {
                    c.maxHealth = Mathf.Max(1, c.maxHealth - v);
                    c.health = Mathf.Min(c.health, c.maxHealth);
                }
                return $"{s}{v} max HP";
            }
        }
    }
}
