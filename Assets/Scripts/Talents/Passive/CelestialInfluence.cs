using UnityEngine;

[CreateAssetMenu(menuName = "Talents/Passive/CelestialInfluence")]
public class CelestialInfluence : PassiveTalent
{
    [Tooltip("Your Mana Regeneration bonus (% points).")]
    public int regenBonusPercent = 40;
    [Tooltip("The enemy's Mana Regeneration loss (% points).")]
    public int penaltyPercent = 40;
    [Tooltip("Every time you or the enemy gain Mana, the enemy takes true damage equal to this part of the Mana gained (1.2 = 120%; x HP multiplier / 10).")]
    public float manaDamage = 1.2f;

    public override string DefaultName => "Celestial Influence";
    public override string DefaultDescription =>
        $"ALLIES start with +{Pct(regenBonusPercent)} Mana Regeneration and the enemy's is cut by {Pct(penaltyPercent)}. " +
        $"Whenever either side gains Mana, the enemy takes true damage equal to {P(manaDamage)} of it.";

    public override void OnBattleStart(CardRuntime self, CardRuntime enemy)
    {
        self.manaRegen += Scaled(regenBonusPercent, self);
        var t = StatusEffects.Aim(enemy); // Backfire: the penalty lands on this card
        t.manaRegen = Mathf.Max(0, t.manaRegen - Scaled(penaltyPercent, self));
        self.celestialManaDamage += manaDamage;
        BattleLog.Passive(self, $"<color=#C78BFF>[Celestial Influence] Mana Regen {self.manaRegen}% vs {enemy.manaRegen}%</color>");
    }
}
