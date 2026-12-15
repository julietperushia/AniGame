using UnityEngine;

/// <summary>Ironclad (Dec 2026): no single hit takes more than a part of the team's max HP (CardRuntime.ApplyHpDamage).</summary>
[CreateAssetMenu(menuName = "Talents/Passive/Ironclad")]
public class Ironclad : PassiveTalent
{
    [Tooltip("Most HP one hit can take, in % of max HP (0.15 = 15%).")]
    public float maxPerHit = 0.15f;

    public override string DefaultName => "Ironclad";
    public override string DefaultDescription => $"ALLIES can't lose more than {P(maxPerHit)} of max HP to a single hit.";

    public override void OnBattleStart(CardRuntime self, CardRuntime enemy)
    {
        float cap = Mathf.Clamp(maxPerHit, 0.01f, 1f);
        self.hitCap = self.hitCap > 0f ? Mathf.Min(self.hitCap, cap) : cap;
    }
}
