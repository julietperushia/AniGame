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
        $"Once per battle, survive a hit that would knock you out with {surviveHp} HP left. Then remove your Burn and Poison " +
        $"(with neither on you, gain a barrier of {P(barrierPercent)} of your max HP for 1 turn instead), and gain +{Pct(atkBonus)} ATK and +{lifestealBonus}% Lifesteal for {N(turns, "turn")}.";

    public override void OnBattleStart(CardRuntime self, CardRuntime enemy)
    {
        self.gutsReady = true;
        self.gutsHp = Mathf.Max(1, surviveHp);
        self.gutsAtkBonus = Scaled(atkBonus, self);
        self.gutsLifesteal = lifestealBonus;
        self.gutsTurns = turns;
        self.gutsBarrier = barrierPercent;
    }
}
