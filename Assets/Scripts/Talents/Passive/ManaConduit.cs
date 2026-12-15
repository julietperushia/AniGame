using UnityEngine;

[CreateAssetMenu(menuName = "Talents/Passive/ManaConduit")]
public class ManaConduit : PassiveTalent
{
    [Tooltip("Heal per 20 Mana you gain, in % of your max HP (0.01 = 1%).")]
    public float healPer20 = 0.01f;
    [Tooltip("Barrier when you cast an active talent, in % of your max HP (0.04 = 4%).")]
    public float barrierPercent = 0.04f;
    [Tooltip("Turns the barrier lasts (counted at the start of your turns).")]
    public int barrierTurns = 1;

    public override string DefaultName => "Mana Conduit";
    public override string DefaultDescription =>
        $"Every 20 Mana ALLIES gain heals them {PctF(healPer20)} of max HP, and every active talent they cast gives a barrier of {P(barrierPercent)} of max HP for {N(barrierTurns, "turn")}.";

    public override void OnBattleStart(CardRuntime self, CardRuntime enemy) =>
        self.manaConduitHeal = Mathf.Max(self.manaConduitHeal, Scaled(healPer20, self));

    public override void OnOwnSkill(CardRuntime self, CardRuntime enemy, ActiveTalent skill)
    {
        if (barrierPercent <= 0f || !self.IsAlive) return;
        int b = Mathf.Max(1, Mathf.RoundToInt(self.maxHealth * barrierPercent * DamageCalculator.SkillScale(self)));
        self.shield += b;
        self.shieldTurns = Mathf.Max(self.shieldTurns, self.BuffTurns(barrierTurns)); // Time Dilation
        BattleLog.Passive(self, $"<color=#4FC3F7>[Mana Conduit] {self.DisplayName} gains a {b} barrier</color>");
    }
}
