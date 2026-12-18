using UnityEngine;

[CreateAssetMenu(menuName = "Talents/Passive/ShatterShield")]
public class ShatterShield : PassiveTalent
{
    [Tooltip("Extra damage your normal attacks and skills deal to barriers (1.0 = +100%).")]
    public float barrierBonus = 1.0f;
    [Tooltip("Heal this part of every damage that gets blocked: by the enemy's barrier or Endurance, Mirror Coat, and the Endurance reflect / Thorns you ignore (1 = 100%).")]
    public float blockedHeal = 1.0f;
    [Tooltip("3v3: the other cards' hits get this share of the barrier bonus (0.5 = half).")]
    [BalancerFixed] public float allyShare = 0.5f;

    public override string DefaultName => "Shatter Shield";
    public override string DefaultDescription =>
        $"THIS CARD's normal attacks and skills deal +{PctF(barrierBonus)} damage to barriers ({(Mathf.Approximately(allyShare, 0.5f) ? "halved" : P(allyShare))} for its TEAMMATES), " +
        $"and the enemy's Endurance reflect and Thorns can't hurt ALLIES. ALLIES heal {P(blockedHeal)} of every damage that gets blocked.";

    public override void OnBattleStart(CardRuntime self, CardRuntime enemy)
    {
        self.shatterBonus = Mathf.Max(self.shatterBonus, Scaled(barrierBonus, self));
        self.suppressReflect = true;
        self.shatterHeal = Mathf.Max(self.shatterHeal, blockedHeal);
        self.shatterSource = this;
        self.shatterOwner = self.Holder(this);
        self.shatterAllyShare = Mathf.Clamp01(allyShare);
    }
}
