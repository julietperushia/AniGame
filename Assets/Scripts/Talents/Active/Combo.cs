using UnityEngine;

/// <summary>
/// Combo (Dec 2026, no series): an active with a hidden passive. THIS CARD's normal attacks that land put 1-3 Combo Marks on the
/// enemy (random); the cast deals damage from ATK, more for every Combo Mark, and removes them. The passive part is only shown
/// when the underlined "Combo Mark" is hovered (<see cref="KeywordText"/>).
/// </summary>
[CreateAssetMenu(menuName = "Talents/Active/Combo")]
public class Combo : ActiveTalent
{
    [Tooltip("Base damage in % of ATK (0.05 = 5%).")]
    public float atkPercent = 0.05f;
    [Tooltip("Extra % of ATK for every Combo Mark on the enemy (0.03 = +3%).")]
    public float perMark = 0.03f;
    [Tooltip("Hidden passive: fewest Combo Marks a landed normal attack of THIS CARD adds.")]
    public int minMarks = 1;
    [Tooltip("Hidden passive: most Combo Marks a landed normal attack of THIS CARD adds.")]
    public int maxMarks = 3;

    public override string DefaultName => "Combo";
    public override string DefaultDescription =>
        $"Deal damage equal to {PctF(atkPercent)} of ATK, +{P(perMark)} for each {KeywordTag("Combo Mark")} the ENEMIES have, then remove them.";

    /// <summary>The hidden rule, shown when "Combo Mark" is hovered (numbers from the Combo asset).</summary>
    public static string KeywordText()
    {
        var c = ChessBoard.Piece<Combo>();
        int lo = Mathf.Max(0, c.minMarks), hi = Mathf.Max(lo, c.maxMarks);
        return $"<b><color=#{KeywordColor}>Combo Mark</color></b>\nCombo's hidden passive: every normal attack of THIS CARD that lands puts " +
               $"{(lo == hi ? $"{hi}" : $"{lo}-{hi}")} Combo Mark{(hi == 1 ? "" : "s")} on the enemy (random). Combo's cast consumes them all.";
    }

    public override void OnAfterAttack(CardRuntime self, CardRuntime enemy)
    {
        var e = BattleLog.Current;
        if (!self.lastAttackLanded || enemy == null || !enemy.IsAlive || (e != null && e.CurrentAttack != null && e.CurrentAttack.skillHit)) return;
        int lo = Mathf.Max(0, minMarks), hi = Mathf.Max(lo, maxMarks);
        int n = BattleRandom.Range(lo, hi + 1);
        if (n <= 0) return;
        enemy.comboMarks += n;
        BattleLog.Status(enemy, $"<color=#FFB74E>[Combo] {self.ActorName} adds {n} Combo Mark{(n == 1 ? "" : "s")} to {enemy.DisplayName} ({enemy.comboMarks})</color>");
    }

    public override void Activate(CardRuntime self, CardRuntime enemy)
    {
        int marks = Mathf.Max(0, enemy.comboMarks);
        float p = Scaled(atkPercent, self) + marks * Mathf.Max(0f, perMark);
        int dmg = DamageCalculator.WithElement(DamageCalculator.FromStat(self.SumAttack, p), self, enemy);
        enemy.comboMarks = 0;
        BattleLog.Info($"<color=#FFB74E>[Combo] {self.ActorName} finishes the combo: {marks} Combo Mark{(marks == 1 ? "" : "s")}, {p * 100f:0.#}% of ATK</color>");
        self.lastDamageDealt = enemy.TakeDamage(dmg, DamageKind.Skill);
    }
}
