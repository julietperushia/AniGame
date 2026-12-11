using UnityEngine;

[CreateAssetMenu(menuName = "Talents/Passive/Chaotic")]
public class Chaotic : PassiveTalent
{
    [Tooltip("HP healed per stat point reversed (ATK / DEF / SPD points count x HP multiplier, like the HP stat; max HP 1:1).")]
    public float healShare = 1f;
    [Tooltip("Most one reversed change can heal, in % of your max HP (0.15 = 15%).")]
    public float maxHealPerChange = 0.15f;

    public override string DefaultName => "Chaotic";
    public override string DefaultDescription =>
        "While this card is in battle, stat changes are reversed for both sides: anything that would raise ATK, DEF, SPD or max HP lowers it instead, " +
        "and anything that would lower it raises it. Every time a change is reversed, you heal the amount that was reversed " +
        $"(ATK, DEF and SPD points count like HP stat points; at most {P(maxHealPerChange)} of your max HP per change).";

    public override void OnBattleStart(CardRuntime self, CardRuntime enemy) =>
        BattleLog.Passive(self, "<color=#FF4081>[Chaotic] All stat changes are reversed!</color>");

    /// <summary>Called by the stat rules with the change about to be reversed: every Chaotic card queues its heal.</summary>
    public static void QueueHeal(CardRuntime a, CardRuntime b, int dAtk, int dBonusAtk, int dDef, int dBonusDef, int dSpd, int dHp)
    {
        var engine = BattleLog.Current;
        if (engine != null && engine.ChaoticHealing) return;
        int points = Mathf.Abs(dAtk) + Mathf.Abs(dBonusAtk) + Mathf.Abs(dDef) + Mathf.Abs(dBonusDef) + Mathf.Abs(dSpd);
        int raw = points * GameRules.HpMultiplier + Mathf.Abs(dHp);
        if (raw <= 0) return;
        foreach (var c in new[] { a, b })
        {
            if (c == null || !c.IsAlive) continue;
            foreach (var t in c.talents)
                if (t is Chaotic ch)
                {
                    int heal = Mathf.RoundToInt(raw * Mathf.Max(0f, ch.healShare));
                    if (ch.maxHealPerChange > 0f) heal = Mathf.Min(heal, Mathf.RoundToInt(c.maxHealth * ch.maxHealPerChange));
                    c.pendingChaoticHeal += Mathf.Max(0, heal);
                    break;
                }
        }
    }
}
