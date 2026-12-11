using UnityEngine;

[CreateAssetMenu(menuName = "Talents/Passive/Opportunist")]
public class Opportunist : PassiveTalent
{
    [Tooltip("Damage of the free strike, as a part of a normal attack (0.5 = 50%).")]
    public float strikePercent = 0.5f;
    [Tooltip("Mana gained with every free strike.")]
    public int manaGain = 10;

    public override string DefaultName => "Opportunist";
    public override string DefaultDescription =>
        $"Whenever the enemy skips a turn (Stun, Freeze, Sleep), misses, or has an attack evaded, strike at once for {PctF(strikePercent)} of a normal attack and gain {manaGain} Mana. " +
        "The free strike can't be countered and doesn't trigger another free strike.";

    public override void OnEnemyWhiff(CardRuntime self, CardRuntime enemy)
    {
        var engine = BattleLog.Current;
        if (engine == null || self == null || enemy == null || !self.IsAlive || !enemy.IsAlive) return;
        var prev = self.currentMember;
        if (self.IsTeam) self.currentMember = self.OwnerOf(this) ?? prev ?? self.members[0];
        BattleLog.Passive(self, $"<color=#FFD54F>[Opportunist] {self.ActorName} seizes the opening!</color>");
        engine.PerformAttack(self, enemy, new BattleEngine.AttackOptions { bonus = true, multiplier = Scaled(strikePercent, self) });
        if (self.IsAlive && manaGain > 0) self.GainMana(manaGain);
        self.currentMember = prev;
    }
}
