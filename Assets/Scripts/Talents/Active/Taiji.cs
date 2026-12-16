using UnityEngine;

/// <summary>Taiji (Yin &amp; Yang series, Dec 2026): THIS CARD is NEUTRAL. Flips the Balance meter to the other side, then deals damage from ATK,
/// more for every point converted (YIN 3 to YANG 3 = 6 points).</summary>
[CreateAssetMenu(menuName = "Talents/Active/Taiji")]
public class Taiji : ActiveTalent
{
    [Tooltip("Base damage in % of ATK (0.1 = 10%).")]
    public float atkPercent = 0.1f;
    [Tooltip("Extra % of ATK for every point the flip converts (0.02 = +2%).")]
    public float perPoint = 0.02f;

    public override TalentSeries Series => TalentSeries.YinYang;
    public override string DefaultName => "Taiji";
    public override string DefaultDescription =>
        $"THIS CARD always counts as a NEUTRAL card. Flip the meter to the other side ({YinWord} ↔ {YangWord}), then deal damage equal to {PctF(atkPercent)} of ATK, " +
        $"+{P(perPoint)} for each point converted (-3 to +3 = 6 points).";

    public override void OnBattleStart(CardRuntime self, CardRuntime enemy) => SeriesElement.Lock(self, this, CardElement.Neutral);

    public override void Activate(CardRuntime self, CardRuntime enemy)
    {
        var e = BattleLog.Current;
        int was = e != null && e.BalanceOn ? e.Balance : 0;
        int points = Mathf.Abs(was) * 2;
        if (e != null) e.SetBalance(-was);
        float p = Scaled(atkPercent, self) + points * Mathf.Max(0f, perPoint);
        int dmg = DamageCalculator.WithElement(DamageCalculator.FromStat(self.SumAttack, p), self, enemy);
        BattleLog.Info($"<color=#E0E0E0>[Taiji] {self.ActorName} turns the wheel: {YinYang.Describe(was)} → {YinYang.Describe(-was)} ({points} points, {p * 100f:0.#}% of ATK)</color>");
        self.lastDamageDealt = enemy.TakeDamage(dmg, DamageKind.Skill);
    }
}
