using UnityEngine;

/// <summary>
/// Final Countdown (Dec 2026): less damage taken; while it is in battle the battle's own damage boost (enrage) is off for
/// everyone, and a draw (time up, or both falling together) counts as a win for its side (BattleEngine.Finish).
/// </summary>
[CreateAssetMenu(menuName = "Talents/Passive/FinalCountdown")]
public class FinalCountdown : PassiveTalent
{
    [Tooltip("Less damage taken, in % (5 = 5%).")]
    public int damageTakenReductionPercent = 5;

    public override string DefaultName => "Final Countdown";
    public override string DefaultDescription =>
        $"ALLIES take {Pct(damageTakenReductionPercent)} less damage. While it is in battle there is no enrage (no late-round ATK boost for anyone), " +
        "and YOUR TEAM can only lose by being defeated: a draw counts as a win.";

    public override void OnBattleStart(CardRuntime self, CardRuntime enemy)
    {
        self.damageTakenReduction += Scaled(damageTakenReductionPercent, self) / 100f;
        self.finalCountdown = true;
        BattleLog.Passive(self, $"<color=#FF8A80>[Final Countdown] {self.DisplayName}: no enrage, and a draw counts as a win</color>");
    }
}
