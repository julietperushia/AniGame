using UnityEngine;

/// <summary>Tax Collector (Dec 2026): the enemy's actives cost more Mana and the extra goes to this side (BattleEngine.CostWithTax).</summary>
[CreateAssetMenu(menuName = "Talents/Passive/TaxCollector")]
public class TaxCollector : PassiveTalent
{
    [Tooltip("Extra Mana the enemy's active talents cost (0.3 = +30%).")]
    public float tax = 0.3f;

    public override string DefaultName => "Tax Collector";
    public override string DefaultDescription => $"The enemy's active talents cost {PctF(tax)} more Mana, and ALLIES gain the extra Mana it pays.";

    public override void OnBattleStart(CardRuntime self, CardRuntime enemy)
    {
        if (enemy == null) return;
        enemy.manaTax = Mathf.Max(enemy.manaTax, Scaled(tax, self));
        enemy.taxCollector = self;
        BattleLog.Passive(self, $"<color=#FFD54F>[Tax Collector] {enemy.DisplayName}'s talents cost +{enemy.manaTax * 100f:0}% Mana</color>");
    }
}
