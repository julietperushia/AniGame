using System.Linq;
using UnityEngine;

[CreateAssetMenu(menuName = "Talents/Passive/Harmony")]
public class Harmony : PassiveTalent
{
    [Tooltip("3v3: ATK, DEF and SPD bonus for EACH different element in the team (0.04 = +4% of base per element: 3 elements = +12%).")]
    public float perElementBonus = 0.04f;
    [Tooltip("1v1: bonus to your lowest base stat (0.12 = +12% of base).")]
    public float soloBonus = 0.12f;
    [Tooltip("1v1: extra element advantage when your element is effective (0.15 = +15% damage on top of the +25%).")]
    public float elementBonus = 0.15f;
    [Tooltip("1v1: the effective-hit bonus grows this much per Note in the Song (0.01 = +1%). The Notes aren't used up.")]
    public float perNote = 0.01f;
    [Tooltip("3v3: Notes added to the Song whenever ALLIES gain a stat.")]
    public int teamNotesPerGain = 1;
    [Tooltip("1v1: Notes added to the Song whenever any card gains or loses a stat.")]
    public int soloNotesPerChange = 2;

    public override TalentSeries Series => TalentSeries.SongAndChorus;
    public override string DefaultName => "Harmony";
    public override string DefaultDescription => ByMode(
        $"ALLIES gain +{PctF(perElementBonus)} ATK, DEF and SPD for each different element in YOUR TEAM. " +
        $"When ALLIES gain any stat, add {N(teamNotesPerGain, "Note")} to the Song.",
        $"THIS CARD's lowest base stat gains +{PctF(soloBonus)}, and its effective hits deal +{P(elementBonus)} more damage, +{P(perNote)} for each Note in the Song. " +
        $"When any card gains or loses a stat, add {N(soloNotesPerChange, "Note")} to the Song.");

    public override void OnBattleStart(CardRuntime self, CardRuntime enemy)
    {
        if (self.IsTeam)
        {
            // Dec 2026: the bonus counts every different element of the team (no longer "all different or nothing")
            int distinct = self.members.Select(m => m.element).Distinct().Count();
            float p = Scaled(perElementBonus, self) * distinct;
            int atk = Mathf.RoundToInt(self.baseAttack * p), def = Mathf.RoundToInt(self.baseDefense * p), spd = Mathf.RoundToInt(self.baseSpeed * p);
            self.attack += atk;
            self.defense += def;
            self.speed += spd;
            BattleLog.Passive(self, $"<color=#AED581>[Harmony] {distinct} different element{(distinct == 1 ? "" : "s")}: +{atk} ATK, +{def} DEF, +{spd} SPD</color>");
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
        self.harmonyPerNote = Mathf.Max(self.harmonyPerNote, perNote);
        BattleLog.Passive(self, $"<color=#AED581>[Harmony] {what}, element advantage +{elementBonus * 100f:0}%</color>");
    }
}
