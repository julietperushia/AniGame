using System.Linq;
using UnityEngine;

[CreateAssetMenu(menuName = "Talents/Passive/Harmony")]
public class Harmony : PassiveTalent
{
    [Tooltip("3v3: ATK, DEF and SPD bonus when every card of the team has a different element (0.10 = +10% of base).")]
    public float teamBonus = 0.10f;
    [Tooltip("1v1: bonus to your lowest base stat (0.12 = +12% of base).")]
    public float soloBonus = 0.12f;
    [Tooltip("1v1: extra element advantage when your element is effective (0.15 = +15% damage on top of the +25%).")]
    public float elementBonus = 0.15f;

    public override string DefaultName => "Harmony";
    public override string DefaultDescription =>
        $"3v3: if every card on your team has a different element, the team gains +{PctF(teamBonus)} ATK, DEF and SPD. " +
        $"1v1: your lowest base stat gains +{PctF(soloBonus)}, and when your element is effective it deals +{P(elementBonus)} more damage.";

    public override void OnBattleStart(CardRuntime self, CardRuntime enemy)
    {
        if (self.IsTeam)
        {
            bool distinct = self.members.Select(m => m.element).Distinct().Count() == self.members.Count;
            if (!distinct || self.members.Count < 2)
            {
                BattleLog.Passive(self, "<color=#AED581>[Harmony] The team's elements aren't all different: no bonus</color>");
                return;
            }
            float p = Scaled(teamBonus, self);
            int atk = Mathf.RoundToInt(self.baseAttack * p), def = Mathf.RoundToInt(self.baseDefense * p), spd = Mathf.RoundToInt(self.baseSpeed * p);
            self.attack += atk;
            self.defense += def;
            self.speed += spd;
            BattleLog.Passive(self, $"<color=#AED581>[Harmony] Every element different: +{atk} ATK, +{def} DEF, +{spd} SPD</color>");
            return;
        }
        float s = Scaled(soloBonus, self);
        int hpStat = self.baseMaxHealth / Mathf.Max(1, GameRules.HpMultiplier);
        int low = Mathf.Min(Mathf.Min(self.baseAttack, self.baseDefense), Mathf.Min(self.baseSpeed, hpStat));
        string what;
        if (low == self.baseAttack) { int v = Mathf.RoundToInt(self.baseAttack * s); self.attack += v; what = $"+{v} ATK"; }
        else if (low == self.baseDefense) { int v = Mathf.RoundToInt(self.baseDefense * s); self.defense += v; what = $"+{v} DEF"; }
        else if (low == self.baseSpeed) { int v = Mathf.RoundToInt(self.baseSpeed * s); self.speed += v; what = $"+{v} SPD"; }
        else { int v = Mathf.RoundToInt(self.baseMaxHealth * s); self.maxHealth += v; self.health += v; what = $"+{v} max HP"; }
        self.harmonyElementBonus = Mathf.Max(self.harmonyElementBonus, elementBonus);
        BattleLog.Passive(self, $"<color=#AED581>[Harmony] {what}, element advantage +{elementBonus * 100f:0}%</color>");
    }
}
