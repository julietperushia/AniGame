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
        $"The enemy card with the highest evasion loses {PctF(stealPercent, maxSteal)} of its evasion rating, and YOU gain {P(gainPercent)} of it. " +
        $"All enemies are marked for {N(markTurns, "turn")}: THIS CARD's attacks and skills can't be evaded by them, and its normal attacks get +{Pct(markCrit)} crit rate against them.";

    public override void Activate(CardRuntime self, CardRuntime enemy)
    {
        float steal = Mathf.Min(maxSteal, Scaled(stealPercent, self));
        string who = enemy.DisplayName;
        int lost, teamLoss;
        if (enemy.IsTeam && enemy.members.Count > 1)
        {
            // 3v3 (Dec 2026): the enemy card with the highest evasion loses part of ITS rating; the team's average falls by its share
            float avg = 0f;
            foreach (var m in enemy.members) avg += m.evasion;
            avg /= enemy.members.Count;
            float spread = enemy.evasion - avg; // team-wide changes (Evasion casts, Counter Stance...) count for every card
            TeamMember best = enemy.members[0];
            foreach (var m in enemy.members) if (m.evasion > best.evasion) best = m;
            lost = Mathf.RoundToInt(Mathf.Max(0f, best.evasion + spread) * steal);
            best.evasion = Mathf.Max(0, best.evasion - lost);
            teamLoss = Mathf.RoundToInt(lost / (float)enemy.members.Count);
            who = best.name;
        }
        else
        {
            lost = Mathf.RoundToInt(enemy.evasion * steal);
            teamLoss = lost;
        }
        enemy.evasion = Mathf.Max(0, enemy.evasion - teamLoss);
        int gain = self.SelfEvasion(Mathf.RoundToInt(lost * gainPercent)); // 3v3: THIS CARD's gain in the team's average
        self.evasion += gain;
        BattleLog.Info($"<color=#64FFDA>[True Sight] {who} evasion -{lost}, {self.ActorName} +{gain} ({GameRules.EvasionLabel(self.evasion)})</color>");
        StatusEffects.ApplyMark(enemy, markTurns, Scaled(markCrit, self), self.Holder(this)); // 3v3: only THIS CARD's attacks use the mark
    }
}
