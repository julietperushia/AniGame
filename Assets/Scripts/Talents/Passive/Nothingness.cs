using UnityEngine;

[CreateAssetMenu(menuName = "Talents/Passive/Nothingness")]
public class Nothingness : PassiveTalent
{
    [Tooltip("True damage a card takes when it gets Nothingness from another talent (Mimic, Gamble...), in % of its max HP (0.3 = 30%).")]
    public float copyPenalty = 0.3f;
    [Tooltip("Mimic on the Nothingness card's own side copies it instead: the enemy takes this share of the penalty (0.5 = half), in % of ITS max HP.")]
    public float allyCopyShare = 0.5f;

    public override string DefaultName => "Nothingness";
    public override string DefaultDescription =>
        $"Does nothing by itself... but any card that gets it from another talent (copied by Mimic, drawn by Gamble, or any other way) " +
        $"instantly takes true damage equal to {P(copyPenalty)} of its max HP. Mimic can't keep it: every Mimic cast copies it again and pays again. " +
        $"A Mimic on your own side copies this talent instead of an enemy's, and the price is paid by the enemy: {PctF(copyPenalty * allyCopyShare)} of its max HP as true damage per copy.";

    /// <summary>Every way of getting Nothingness in battle (Mimic, Gamble...) goes through BattleEngine.InitTalent, which calls this.</summary>
    public override void OnLearnedInBattle(CardRuntime self, CardRuntime enemy)
    {
        if (self == null || !self.IsAlive || copyPenalty <= 0f) return;
        BattleLog.Info($"<color=#9E9E9E>[Nothingness] {self.DisplayName} took nothing... and it has a price: {copyPenalty * 100f:0}% max HP!</color>");
        self.TakeSelfDamage(Mathf.Max(1, Mathf.RoundToInt(self.maxHealth * copyPenalty)), DamageKind.True, true);
    }

    /// <summary>Mimic copied its own side's Nothingness (Dec 2026): the enemy pays a share of the price. power = the Mimic's talent power.</summary>
    public void AllyCopy(CardRuntime mimic, CardRuntime enemy, float power)
    {
        if (enemy == null || !enemy.IsAlive || copyPenalty <= 0f || allyCopyShare <= 0f) return;
        float pct = copyPenalty * allyCopyShare * Mathf.Max(0.1f, power);
        BattleLog.Info($"<color=#9E9E9E>[Nothingness] {mimic.DisplayName}'s Mimic copies its own Nothingness: {enemy.DisplayName} pays {pct * 100f:0.#}% max HP!</color>");
        enemy.TakeTrueDamage(Mathf.Max(1, Mathf.RoundToInt(enemy.maxHealth * pct)), DamageKind.True);
    }
}
