using UnityEngine;

/// <summary>Passive: every time the enemy uses its active talent, its Mana Regeneration stops for a while, and while it
/// is silenced like that you take less damage (Dec 2026).</summary>
[CreateAssetMenu(menuName = "Talents/Passive/Silence")]
public class SilenceTalent : PassiveTalent
{
    [Tooltip("Turns after the cast with no Mana Regeneration (the casting turn's Mana is lost too). 3v3: rounds.")]
    public int regenBlockTurns = 2;
    [Tooltip("Less damage taken (true damage excluded) while the enemy has no Mana Regeneration (0.25 = 25%).")]
    public float incomingCut = 0.25f;

    public override string DefaultName => "Silence";
    public override string DefaultDescription =>
        $"Whenever the enemy uses its active talent, it gets no Mana Regeneration for that turn and its next {N(regenBlockTurns, "turn")}." +
        (incomingCut > 0f ? $" Meanwhile ALLIES take {PctF(incomingCut, 0.9f)} less damage (not true damage)." : "");

    public override void OnBattleStart(CardRuntime self, CardRuntime enemy) => Arm(self);
    public override void OnLearnedInBattle(CardRuntime self, CardRuntime enemy) => Arm(self);

    void Arm(CardRuntime self)
    {
        if (self != null && incomingCut > 0f) self.silenceGuard = Mathf.Max(self.silenceGuard, Mathf.Min(0.9f, Scaled(incomingCut, self)));
    }

    public override void OnEnemySkill(CardRuntime self, CardRuntime enemy)
    {
        if (enemy == null || !enemy.IsAlive || regenBlockTurns <= 0) return;
        var t = StatusEffects.Aim(enemy); // Backfire: the block lands on this card
        if (t.ResistsDebuff()) return;
        t.manaBlockTurns = Mathf.Max(t.manaBlockTurns, regenBlockTurns + 1); // +1: the casting turn itself
        if (t == self) return;
        BattleLog.Passive(self, $"<color=#C78BFF>[Silence] {enemy.DisplayName}'s Mana Regeneration stops for {regenBlockTurns} turns" +
                                (self.silenceGuard > 0f ? $" ({self.DisplayName} takes {self.silenceGuard * 100f:0}% less damage meanwhile)" : "") + "</color>");
    }
}
