using UnityEngine;

/// <summary>
/// Mecha Suit (Dec 2026): max HP is split into parts (3: lines at 2/3 and 1/3). The first time a hit crosses a line, the HP
/// stops on it and the rest of that hit is lost; that line is then gone for the battle (CardRuntime.ApplyHpDamage).
/// </summary>
[CreateAssetMenu(menuName = "Talents/Passive/MechaSuit")]
public class MechaSuit : PassiveTalent
{
    [Tooltip("Parts the HP is split into (3 = lines at 2/3 and 1/3 of max HP).")]
    [BalancerFixed] public int parts = 3;

    public override string DefaultName => "Mecha Suit";
    public override string DefaultDescription =>
        $"YOUR TEAM's HP is split into {Mathf.Max(2, parts)} parts. The first time a hit breaks into a lower part, the HP stops at the line " +
        "and the rest of the damage is lost. Each line works once per battle.";

    public override void OnBattleStart(CardRuntime self, CardRuntime enemy)
    {
        self.mechaParts = Mathf.Max(self.mechaParts, Mathf.Max(2, parts));
        BattleLog.Passive(self, $"<color=#90CAF9>[Mecha Suit] {self.DisplayName} suits up: HP in {self.mechaParts} parts</color>");
    }
}
