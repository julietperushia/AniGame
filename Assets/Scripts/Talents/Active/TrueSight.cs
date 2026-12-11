using UnityEngine;

[CreateAssetMenu(menuName = "Talents/Active/TrueSight")]
public class TrueSight : ActiveTalent
{
    [Tooltip("Part of the enemy's evasion rating removed (0.40 = 40%).")]
    public float stealPercent = 0.40f;
    [Tooltip("Part of the removed rating you gain (0.70 = 70%).")]
    public float gainPercent = 0.70f;
    [Tooltip("Most of the enemy's rating one cast can remove, even with rarity bonus (0.95 = 95%).")]
    public float maxSteal = 0.95f;
    [Tooltip("Turns the enemy stays marked (counted on its own turns).")]
    public int markTurns = 2;
    [Tooltip("Crit rate (% points) your normal attacks gain against the marked enemy (3v3: the casting card's attacks).")]
    public int markCrit = 25;

    public override string DefaultName => "True Sight";
    public override string DefaultDescription =>
        $"The enemy loses {PctF(stealPercent, maxSteal)} of its evasion rating, and you gain {P(gainPercent)} of the rating it lost. " +
        $"It is also marked for {N(markTurns, "turn")}: none of your attacks or skills can be evaded, and your normal attacks get +{Pct(markCrit)} crit rate against it " +
        "(3v3: the crit bonus is for the casting card's attacks).";

    public override void Activate(CardRuntime self, CardRuntime enemy)
    {
        int lost = Mathf.RoundToInt(enemy.evasion * Mathf.Min(maxSteal, Scaled(stealPercent, self)));
        enemy.evasion = Mathf.Max(0, enemy.evasion - lost);
        int gain = Mathf.RoundToInt(lost * gainPercent);
        self.evasion += gain;
        BattleLog.Info($"<color=#64FFDA>[True Sight] {enemy.DisplayName} evasion -{lost}, {self.DisplayName} +{gain} ({GameRules.EvasionLabel(self.evasion)})</color>");
        StatusEffects.ApplyMark(enemy, markTurns, Scaled(markCrit, self), self.IsTeam ? self.currentMember : null);
    }
}
