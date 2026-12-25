using UnityEngine;

/// <summary>Overflow (Dec 2026): healing above max HP becomes a barrier; ALLIES' lifesteal is higher.</summary>
[CreateAssetMenu(menuName = "Talents/Passive/Overflow")]
public class Overflow : PassiveTalent
{
    [Tooltip("Share of the healing above max HP that becomes a barrier (0.8 = 80%).")]
    public float share = 0.8f;
    [Tooltip("The barrier it makes can't go above this much of max HP (0.2 = 20%).")]
    public float shieldCap = 0.2f;
    [Tooltip("Lifesteal ALLIES gain (10 = +10% of normal-attack damage healed).")]
    public int lifesteal = 10;

    public override string DefaultName => "Overflow";
    public override string DefaultDescription =>
        $"Healing above ALLIES' max HP becomes a barrier: {PctF(share, 1f)} of the extra healing, up to a barrier of {PctF(shieldCap)} of max HP. " +
        $"ALLIES' lifesteal +{Pct(lifesteal)}.";

    public override void OnBattleStart(CardRuntime self, CardRuntime enemy)
    {
        self.overflowShare = Mathf.Max(self.overflowShare, Mathf.Min(1f, Scaled(share, self)));
        self.overflowCap = Mathf.Max(self.overflowCap, Scaled(shieldCap, self));
        self.lifesteal += Scaled(lifesteal, self);
    }

    /// <summary>Healing that went over max HP: part of it becomes a barrier (up to the cap).</summary>
    public static void Spill(CardRuntime card, int extra)
    {
        if (card == null || extra <= 0 || card.overflowShare <= 0f || !card.IsAlive) return;
        int cap = Mathf.Max(1, Mathf.RoundToInt(card.maxHealth * card.overflowCap));
        int gain = Mathf.Min(Mathf.RoundToInt(extra * card.overflowShare), Mathf.Max(0, cap - card.shield));
        if (gain <= 0) return;
        card.shield += gain;
        BattleLog.Status(card, $"<color=#4FC3F7>[Overflow] The extra healing becomes a {gain} barrier ({card.shield} in all)</color>");
    }
}
