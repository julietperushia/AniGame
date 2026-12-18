using UnityEngine;

/// <summary>
/// Knight (Chess Piece series; called Thief until 15 Dec 2026): THIS CARD's normal attacks ignore barriers and damage reduction
/// (Endurance, Protector, Silence...) and steal the enemy's barrier; its TEAMMATES' normal attacks give the enemy a small barrier (bait).
/// Works in BattleEngine.NormalAttack. The King can hold it too.
/// </summary>
[CreateAssetMenu(menuName = "Talents/Passive/Knight")]
public class Knight : PassiveTalent
{
    [Tooltip("3v3: barrier the enemy gets from each TEAMMATE's normal attack, in % of the damage dealt (0.1 = 10%).")]
    [BalancerFixed] [LowerIsBetter] public float baitShield = 0.1f;

    public override TalentSeries Series => TalentSeries.ChessPiece;
    public override string DefaultName => "Knight";
    public override string DefaultDescription => ByMode(
        $"TEAMMATES' normal attacks give the enemy a barrier of {P(baitShield)} of the damage dealt. " +
        "THIS CARD's normal attacks ignore barriers and damage reduction, and steal the enemy's barrier for ALLIES.",
        "THIS CARD's normal attacks ignore barriers and damage reduction, and steal the enemy's barrier.");

    public override void OnBattleStart(CardRuntime self, CardRuntime enemy)
    {
        self.thief = true;
        self.thiefOwner = self.Holder(this);
        self.thiefShieldShare = Mathf.Max(0f, baitShield);
    }
}
