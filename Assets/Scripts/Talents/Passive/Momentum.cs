using UnityEngine;

[CreateAssetMenu(menuName = "Talents/Passive/Momentum")]
public class Momentum : PassiveTalent
{
    [Tooltip("Attack damage bonus per stack (0.06 = +6%).")]
    public float atkPerStack = 0.06f;
    [Tooltip("Most stacks.")]
    public int maxStacks = 5;
    [Tooltip("At max stacks, normal attacks heal this share of the damage they deal (0.2 = 20%, Dec 2026).")]
    public float healAtMax = 0.2f;

    public override string DefaultName => "Momentum";
    public override string DefaultDescription =>
        $"Every normal attack that deals damage gives a stack of +{PctF(atkPerStack)} attack damage, up to {maxStacks} stacks (+{PctF(atkPerStack * maxStacks)}). " +
        "Missing or getting evaded resets all stacks." +
        (healAtMax > 0f ? $" While at max stacks, your normal attacks also heal you {PctF(healAtMax)} of the damage they deal." : "");

    public override void OnBattleStart(CardRuntime self, CardRuntime enemy)
    {
        self.momentumPerStack = Scaled(atkPerStack, self);
        self.momentumMax = maxStacks;
    }

    public override void OnAfterAttack(CardRuntime self, CardRuntime enemy)
    {
        if (self.lastDamageDealt <= 0) return;
        if (self.momentumStacks >= self.momentumMax && self.momentumMax > 0 && healAtMax > 0f) // this hit had the full bonus
        {
            int heal = Mathf.Max(1, Mathf.RoundToInt(self.lastDamageDealt * Scaled(healAtMax, self)));
            BattleLog.Passive(self, $"<color=#7CFC6A>[Momentum] Full momentum: {self.DisplayName} heals {heal}</color>");
            self.Heal(heal);
        }
        if (self.momentumStacks < self.momentumMax) self.momentumStacks++;
    }

    public override void OnAttackMissed(CardRuntime self, CardRuntime enemy)
    {
        if (self.momentumStacks > 0) BattleLog.Passive(self, $"[Momentum] {self.DisplayName} loses momentum");
        self.momentumStacks = 0;
    }
}
