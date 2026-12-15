using UnityEngine;

[CreateAssetMenu(menuName = "Talents/Passive/Guts")]
public class Guts : PassiveTalent
{
    [Tooltip("HP left after surviving the knockout hit.")]
    public int surviveHp = 1;
    [Tooltip("ATK bonus after surviving (% of base ATK).")]
    public int atkBonus = 40;
    [Tooltip("Lifesteal gained after surviving (% points).")]
    public int lifestealBonus = 40;
    [Tooltip("Turns the ATK and lifesteal bonus last.")]
    public int turns = 3;
    [Tooltip("With no Burn or Poison to remove: barrier of this part of your max HP for 1 turn (0.12 = 12%).")]
    public float barrierPercent = 0.12f;

    public override string DefaultName => "Guts";
    public override string DefaultDescription =>
        $"Once per battle, ALLIES survive a knockout hit with {surviveHp} HP. Then their Burn and Poison are removed (with neither, they gain a barrier of {P(barrierPercent)} of max HP for 1 turn), " +
        $"and THIS CARD gains +{Pct(atkBonus)} ATK and +{lifestealBonus}% Lifesteal for {N(turns, "turn")}.";

    public override void OnBattleStart(CardRuntime self, CardRuntime enemy)
    {
        self.gutsReady = true;
        self.gutsHp = Mathf.Max(1, surviveHp);
        self.gutsAtkBonus = Scaled(atkBonus, self);
        self.gutsLifesteal = lifestealBonus;
        self.gutsTurns = turns;
        self.gutsBarrier = barrierPercent;
        self.gutsOwner = self.Holder(this); // 3v3: the ATK and lifesteal go to THIS CARD
    }
}
