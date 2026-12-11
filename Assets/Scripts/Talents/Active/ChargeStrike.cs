using UnityEngine;

[CreateAssetMenu(menuName = "Talents/Active/ChargeStrike")]
public class ChargeStrike : ActiveTalent
{
    [Tooltip("Damage multiplier of the charged attack (3 = triple damage).")]
    public float damageMultiplier = 3f;
    [Tooltip("The charged attack can't be evaded.")]
    public bool unevadable = true;
    [Tooltip("Damage taken cut from the cast until the charged attack lands (0.2 = 20%).")]
    public float damageTakenCut = 0.2f;

    public override string DefaultName => "Charge Strike";
    public override string DefaultDescription =>
        $"Skip your attack this turn to charge up. Your next normal attack deals {damageMultiplier:0.##}x damage{(unevadable ? " and can't be evaded" : "")}, " +
        $"and until it lands you take {P(damageTakenCut)} less damage. 3v3: the charged attack is the casting card's own next attack.";

    public override void Activate(CardRuntime self, CardRuntime enemy)
    {
        self.skipAttackThisTurn = true;
        self.chargeStrikeReady = true;
        self.chargeStrikeMultiplier = damageMultiplier;
        self.chargeStrikeUnevadable = unevadable;
        self.chargeGuard = damageTakenCut;
        self.chargeOwner = self.IsTeam ? self.currentMember : null;
        BattleLog.Info($"<color=#FFB300>[Charge Strike] {self.ActorName} gathers power...</color>");
    }
}
