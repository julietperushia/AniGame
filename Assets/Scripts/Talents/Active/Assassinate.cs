using UnityEngine;

[CreateAssetMenu(menuName = "Talents/Active/Assassinate")]
public class Assassinate : ActiveTalent
{
    [Tooltip("Damage of the hit, as a multiple of a normal attack (1.0 = 100%).")]
    public float atkPercent = 1.0f;
    [Tooltip("Finisher: bonus true damage equal to this part of the enemy's missing HP (0.08 = 8%). Not cut by the 3v3 team scale.")]
    public float missingHpPercent = 0.08f;
    [Tooltip("The finisher can't deal more than this part of your max HP (0.25 = 25%).")]
    public float finisherCap = 0.25f;

    public override string DefaultName => "Assassinate";
    public override string DefaultDescription =>
        $"Strike once for {PctF(atkPercent)} of a normal attack. The hit is always a critical hit (your crit damage applies) and can't be evaded. " +
        $"Then finish: bonus true damage equal to {P(missingHpPercent)} of the enemy's missing HP (at most {P(finisherCap)} of your max HP). " +
        "It is your normal attack for this turn (you don't attack again), so lifesteal and on-hit effects work.";

    public override void Activate(CardRuntime self, CardRuntime enemy)
    {
        BattleLog.Current?.PerformAttack(self, enemy, new BattleEngine.AttackOptions { skillHit = true, forceCrit = true, unevadable = true, multiplier = Scaled(atkPercent, self) });
        self.skipAttackThisTurn = true; // the strike was this turn's attack
        self.skipAttackText = "already struck with Assassinate this turn";
        if (!enemy.IsAlive || !self.IsAlive || missingHpPercent <= 0f) return;
        int missing = Mathf.Max(0, enemy.maxHealth - enemy.health);
        int bonus = Mathf.RoundToInt(missing * missingHpPercent);
        if (finisherCap > 0f) bonus = Mathf.Min(bonus, Mathf.RoundToInt(self.maxHealth * finisherCap));
        if (bonus <= 0) return;
        BattleLog.Info($"<color=#B0BEC5>[Assassinate] Finisher: {bonus} true damage from {enemy.DisplayName}'s wounds</color>");
        bool was = self.fullScale;
        self.fullScale = true; // not cut by the 3v3 talent scale (Dec 2026 spec), capped by your max HP instead
        enemy.TakeTrueDamage(bonus, DamageKind.True);
        self.fullScale = was;
    }
}
