using UnityEngine;

/// <summary>Echo of Pain (Dec 2026): true damage from the HP ALLIES lost this round and the round before (CardRuntime.DamageTakenRecent).</summary>
[CreateAssetMenu(menuName = "Talents/Active/EchoOfPain")]
public class EchoOfPain : ActiveTalent
{
    [Tooltip("True damage, in % of the HP ALLIES lost over the last 2 rounds (0.5 = 50%).")]
    public float percent = 0.5f;

    public override string DefaultName => "Echo of Pain";
    public override string DefaultDescription => $"Deal true damage equal to {PctF(percent)} of all the damage ALLIES took over the last 2 rounds.";

    public override void Activate(CardRuntime self, CardRuntime enemy)
    {
        int taken = self.DamageTakenRecent();
        int dmg = Mathf.RoundToInt(taken * Scaled(percent, self));
        BattleLog.Info($"<color=#EF9A9A>[Echo of Pain] {self.ActorName} returns the pain of {taken} damage</color>");
        if (dmg <= 0 || !enemy.IsAlive) return;
        bool was = self.fullScale;
        self.fullScale = true; // in proportion to what the team took
        enemy.TakeTrueDamage(dmg, DamageKind.True);
        self.fullScale = was;
    }
}
