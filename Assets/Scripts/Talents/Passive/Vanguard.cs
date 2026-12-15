using UnityEngine;

[CreateAssetMenu(menuName = "Talents/Passive/Vanguard")]
public class Vanguard : PassiveTalent
{
    [Tooltip("Bonus damage per 5 SPD the enemy has above you (0.015 = +1.5%).")]
    public float damagePer5 = 0.015f;
    [Tooltip("Damage reduction per 5 SPD the enemy has above you (0.01 = 1%).")]
    public float reductionPer5 = 0.01f;
    [Tooltip("Most bonus damage (0.45 = +45%).")]
    public float maxDamage = 0.45f;
    [Tooltip("Most damage reduction (0.30 = 30%).")]
    public float maxReduction = 0.30f;

    public override string DefaultName => "Vanguard";
    public override string DefaultDescription =>
        $"For every 5 SPD the enemy has above THIS CARD, ALLIES deal +{PctF(damagePer5)} damage and take {P(reductionPer5)} less (max +{P(maxDamage)} / -{P(maxReduction)}).";

    public override void OnBattleStart(CardRuntime self, CardRuntime enemy)
    {
        self.vanguardPer5 = Mathf.Max(self.vanguardPer5, Scaled(damagePer5, self));
        self.vanguardCutPer5 = Mathf.Max(self.vanguardCutPer5, reductionPer5);
        self.vanguardMax = Mathf.Max(self.vanguardMax, maxDamage);
        self.vanguardCutMax = Mathf.Max(self.vanguardCutMax, maxReduction);
        self.vanguardOwner = self.Holder(this); // 3v3: THIS CARD's SPD is compared
    }
}
