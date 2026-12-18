using UnityEngine;

[CreateAssetMenu(menuName = "Talents/Passive/ChargeAttack")]
public class ChargeAttack : PassiveTalent
{
    [Tooltip("You store attacks while your HP is above this (0.3 = 30%).")]
    [TradeOff] public float hpThreshold = 0.3f;
    [Tooltip("Most attacks stored before they are released (keeps two charging cards from stalling forever).")]
    [TradeOff] public int maxStored = 4;
    [Tooltip("The release adds this much of the stored damage (1.3 = 130%).")]
    public float releaseMultiplier = 1.3f;

    public override string DefaultName => "Charge Attack";
    public override string DefaultDescription =>
        $"While YOUR TEAM's HP is above {P(hpThreshold)}, ALLIES' normal attacks are stored instead of hitting (up to {maxStored}). " +
        $"At {maxStored} stored, or at {P(hpThreshold)} HP or lower, the next attack releases them: +{P(releaseMultiplier)} of all stored damage.";

    public override void OnBattleStart(CardRuntime self, CardRuntime enemy)
    {
        self.chargeAttackPassive = true;
        self.chargeAttackThreshold = hpThreshold;
        self.chargeAttackMax = Mathf.Max(1, maxStored);
        self.chargeAttackRelease = releaseMultiplier;
    }
}
