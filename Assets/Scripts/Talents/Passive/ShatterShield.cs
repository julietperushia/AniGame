using UnityEngine;

[CreateAssetMenu(menuName = "Talents/Passive/ShatterShield")]
public class ShatterShield : PassiveTalent
{
    [Tooltip("Extra damage your normal attacks and skills deal to barriers (1.0 = +100%).")]
    public float barrierBonus = 1.0f;
    [Tooltip("Heal this part of every damage that gets blocked: by the enemy's barrier or Endurance, Mirror Coat, and the Endurance reflect / Thorns you ignore (1 = 100%).")]
    public float blockedHeal = 1.0f;

    public override string DefaultName => "Shatter Shield";
    public override string DefaultDescription =>
        $"Your normal attacks and skills deal +{PctF(barrierBonus)} damage to barriers, and the enemy's Endurance reflect and Thorns can't hurt you. " +
        $"You heal {P(blockedHeal)} of every damage that gets blocked: what the enemy's barrier, Endurance or Mirror Coat stops of your hits, and the reflect and Thorns you ignore.";

    public override void OnBattleStart(CardRuntime self, CardRuntime enemy)
    {
        self.shatterBonus = Mathf.Max(self.shatterBonus, Scaled(barrierBonus, self));
        self.suppressReflect = true;
        self.shatterHeal = Mathf.Max(self.shatterHeal, blockedHeal);
    }
}
