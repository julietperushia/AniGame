using UnityEngine;

[CreateAssetMenu(menuName = "Talents/Active/Precision")]
public class Precision : ActiveTalent
{
    [Tooltip("Crit rate gained per cast (% points).")]
    public int critRateBonus = 16;
    [Tooltip("Crit damage gained per cast (% points).")]
    public int critDamageBonus = 25;
    [Tooltip("Crit rate can't go above this (%).")]
    public int maxCritRate = 100;

    public override string DefaultName => "Precision";
    public override string DefaultDescription =>
        $"Gain +{Pct(critRateBonus)} crit rate (max {maxCritRate}%) and +{Pct(critDamageBonus)} crit damage. Every cast stacks. From the first cast on, your critical hits can't be evaded. " +
        "3v3: only the card that casts it gets the crit (it only matters for that card's own attacks).";

    public override void Activate(CardRuntime self, CardRuntime enemy)
    {
        var m = self.IsTeam ? self.currentMember : null;
        if (m != null) // 3v3 (Dec 2026): an attack-only buff from an active stays on the caster
        {
            int cap = Mathf.Max(0, maxCritRate - m.critRate - (self.critRate - self.baseCrit));
            m.bonusCrit = Mathf.Min(cap, m.bonusCrit + Scaled(critRateBonus, self));
            m.bonusCritDamage += Scaled(critDamageBonus, self);
            m.critIgnoresEvasion = true;
            BattleLog.Info($"<color=#6FD3FF>[Precision] {m.name}: crit {self.ActingCritRate}% / crit DMG {self.ActingCritDamage}% - its crits can't be evaded</color>");
            return;
        }
        self.critRate = Mathf.Min(maxCritRate, self.critRate + Scaled(critRateBonus, self));
        self.critDamage += Scaled(critDamageBonus, self);
        self.critIgnoresEvasion = true;
        BattleLog.Info($"<color=#6FD3FF>[Precision] Crit {self.critRate}% / Crit DMG {self.critDamage}% - crits can't be evaded</color>");
    }
}
