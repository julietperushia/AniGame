using UnityEngine;

[CreateAssetMenu(menuName = "Talents/Passive/OverloadDEF")]
public class OverloadDEF : PassiveTalent
{
    [Tooltip("DEF bonus when the battle starts, in % of base DEF.")]
    public int startBonus = 60;
    [Tooltip("DEF lost at the start of each of your turns, in % of base DEF. It keeps dropping below base.")]
    [LowerIsBetter] public int decayPerTurn = 8;
    [Tooltip("Lowest the decay can take your DEF, in % of base DEF (0 = it can drop all the way to 0).")]
    public int floorPercent = 0;

    public override string DefaultName => "Overload DEF";
    public override string DefaultDescription =>
        $"ALLIES start with +{Pct(startBonus)} of base DEF. It drops by {decayPerTurn}% of base DEF each turn " +
        (floorPercent > 0 ? $"until it reaches {floorPercent}% of base DEF." : "and keeps falling below base.");

    public override void OnBattleStart(CardRuntime self, CardRuntime enemy)
    {
        int bonus = self.baseDefense * Scaled(startBonus, self) / 100;
        self.defense += bonus;
        BattleLog.Passive(self, $"<color=#FFB23D>[Overload DEF] +{bonus} DEF</color>");
    }

    public override void OnTurnStart(CardRuntime self, CardRuntime enemy)
    {
        int floor = Mathf.Max(0, self.baseDefense * floorPercent / 100);
        if (self.defense <= floor) return;
        int decay = Mathf.Max(1, self.baseDefense * decayPerTurn / 100);
        self.defense = Mathf.Max(floor, self.defense - decay);
    }
}
