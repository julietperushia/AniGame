using UnityEngine;

[CreateAssetMenu(menuName = "Talents/Passive/Dominance")]
public class Dominance : PassiveTalent
{
    [Tooltip("ATK bonus while dominant, in % of base ATK.")]
    public int atkBonus = 17;
    [Tooltip("DEF bonus while your HP% is lower than the enemy's, in % of base DEF (Dec 2026).")]
    public int defBonus = 12;

    const string Key = "DominanceBonus";
    const string DefKey = "DominanceDefBonus";

    public override string DefaultName => "Dominance";
    public override string DefaultDescription =>
        $"While YOUR TEAM's HP% is at least the enemy's, ALLIES' ATK is raised by {Pct(atkBonus)} of base ATK. " +
        (defBonus > 0 ? $"While lower, their DEF is raised by {Pct(defBonus)} instead. " : "") +
        "Checked each turn.";

    public override void OnTurnStart(CardRuntime self, CardRuntime enemy)
    {
        int applied = self.GetTalentState(Key, 0);
        bool dominant = self.healthPercent >= enemy.healthPercent;
        if (dominant && applied == 0)
        {
            int bonus = Mathf.Max(1, self.baseAttack * Scaled(atkBonus, self) / 100);
            self.attack += bonus;
            self.SetTalentState(Key, bonus);
            BattleLog.Passive(self, $"<color=#FFB23D>[Dominance] {self.DisplayName} dominates! +{bonus} ATK</color>");
        }
        else if (!dominant && applied > 0)
        {
            self.attack -= applied;
            self.SetTalentState(Key, 0);
            BattleLog.Passive(self, $"[Dominance] {self.DisplayName} lost dominance (-{applied} ATK)");
        }

        // Behind on HP%: hold on with more DEF
        int defApplied = self.GetTalentState(DefKey, 0);
        if (!dominant && defApplied == 0 && defBonus > 0)
        {
            int bonus = Mathf.Max(1, self.baseDefense * Scaled(defBonus, self) / 100);
            self.defense += bonus;
            self.SetTalentState(DefKey, bonus);
            BattleLog.Passive(self, $"<color=#FFB23D>[Dominance] {self.DisplayName} holds on! +{bonus} DEF</color>");
        }
        else if (dominant && defApplied > 0)
        {
            self.defense -= defApplied;
            self.SetTalentState(DefKey, 0);
        }
    }
}
