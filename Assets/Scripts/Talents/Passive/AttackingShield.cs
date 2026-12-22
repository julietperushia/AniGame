using UnityEngine;

/// <summary>Attacking Shield (Dec 2026): ALLIES' ATK becomes DEF (ATK shows 0). Their attacks and ATK-based talents use DEF instead, a bit weaker.</summary>
[CreateAssetMenu(menuName = "Talents/Passive/AttackingShield")]
public class AttackingShield : PassiveTalent
{
    [Tooltip("ALLIES' attacks and ATK-based talents deal this much less damage while they use DEF (0.15 = 15%).")]
    [LowerIsBetter] public float damageCut = 0.15f;

    public override string DefaultName => "Attacking Shield";
    public override string DefaultDescription =>
        "ALLIES' ATK is converted into DEF: ATK is always 0, and every ATK they gain becomes DEF. " +
        $"ALLIES' attacks and talents that scale with ATK use DEF instead, but deal {P(damageCut)} less damage.";

    public override void OnBattleStart(CardRuntime self, CardRuntime enemy)
    {
        self.atkToDef = true;
        self.atkToDefCut = Mathf.Clamp01(damageCut);
        BattleLog.Passive(self, $"<color=#90CAF9>[Attacking Shield] {self.DisplayName} turns its ATK into DEF: DEF {self.TotalDefense}</color>");
    }
}
