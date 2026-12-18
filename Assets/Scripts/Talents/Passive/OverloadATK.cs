using UnityEngine;

[CreateAssetMenu(menuName = "Talents/Passive/OverloadATK")]
public class OverloadATK : PassiveTalent
{
    [Tooltip("ATK bonus when the battle starts, in % of base ATK.")]
    public int startBonus = 60;
    [Tooltip("ATK lost at the start of each of your turns, in % of base ATK. It keeps dropping below base.")]
    [LowerIsBetter] public int decayPerTurn = 8;
    [Tooltip("Lowest the decay can take your ATK, in % of base ATK (0 = it can drop all the way to 0).")]
    public int floorPercent = 0;

    public override string DefaultName => "Overload ATK";
    public override string DefaultDescription =>
        $"ALLIES start with +{Pct(startBonus)} of base ATK. It drops by {decayPerTurn}% of base ATK each turn " +
        (floorPercent > 0 ? $"until it reaches {floorPercent}% of base ATK." : "and keeps falling below base.");

    public override void OnBattleStart(CardRuntime self, CardRuntime enemy)
    {
        int bonus = self.baseAttack * Scaled(startBonus, self) / 100;
        self.attack += bonus;
        BattleLog.Passive(self, $"<color=#FFB23D>[Overload ATK] +{bonus} ATK</color>");
    }

    public override void OnTurnStart(CardRuntime self, CardRuntime enemy)
    {
        int floor = Mathf.Max(0, self.baseAttack * floorPercent / 100);
        if (self.attack <= floor) return;
        int decay = Mathf.Max(1, self.baseAttack * decayPerTurn / 100);
        self.attack = Mathf.Max(floor, self.attack - decay);
    }
}
