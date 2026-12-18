using UnityEngine;

[CreateAssetMenu(menuName = "Talents/Active/BurstBarrier")]
public class BurstBarrier : ActiveTalent
{
    [Tooltip("Barrier size in % of your max HP (0.15 = 15%).")]
    public float shieldPercent = 0.15f;
    [Tooltip("Turns the barrier lasts (counted on your turns).")]
    public int turns = 3;
    [Tooltip("True damage of the explosion when the barrier breaks, in % of your ATK (0.5 = 50%).")]
    public float burstAtkPercent = 0.5f;
    [Tooltip("Mana Regeneration lost while the barrier is up (0.5 = -50%), so it can't be raised again right away.")]
    [LowerIsBetter] public float manaRegenCut = 0.5f;

    public override string DefaultName => "Burst Barrier";
    public override string DefaultDescription =>
        $"ALLIES raise a barrier of {PctF(shieldPercent)} of max HP for {N(turns, "turn")}. If it breaks, it explodes for true damage equal to {PctF(burstAtkPercent)} of YOUR ATK. " +
        (manaRegenCut > 0f ? $"While it is up, ALLIES' Mana Regeneration is cut by {P(manaRegenCut)}. " : "") +
        "Recasting refreshes it and keeps the bigger barrier.";

    public override void Activate(CardRuntime self, CardRuntime enemy)
    {
        self.shield = Mathf.Max(self.shield, Mathf.RoundToInt(self.maxHealth * Scaled(shieldPercent, self)));
        self.shieldTurns = self.BuffTurns(turns); // Time Dilation
        self.shieldBurst = DamageCalculator.FromStat(self.SumAttack, Scaled(burstAtkPercent, self));
        self.shieldBurstSource = this;
        self.shieldManaRegen = 1f - Mathf.Clamp01(manaRegenCut);
        BattleLog.Info($"<color=#6FD3FF>[Burst Barrier] {self.DisplayName} raises a {self.shield} HP barrier</color>");
    }
}
