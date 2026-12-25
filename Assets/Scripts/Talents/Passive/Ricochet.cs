using UnityEngine;

/// <summary>Ricochet (Dec 2026): ANY missed attack, either side's, lets THIS CARD follow up for part of its damage.</summary>
[CreateAssetMenu(menuName = "Talents/Passive/Ricochet")]
public class Ricochet : PassiveTalent
{
    [Tooltip("The follow-up attack deals this share of a normal attack (0.3 = 30%).")]
    public float damage = 0.3f;

    public override string DefaultName => "Ricochet";
    public override string DefaultDescription =>
        $"Whenever ANY attack misses (ALLIES' or the ENEMIES'), THIS CARD makes a follow-up attack for {PctF(damage)} of its damage. The follow-up can't ricochet again.";

    public override void OnBattleStart(CardRuntime self, CardRuntime enemy)
    {
        self.ricochetMul = Mathf.Max(self.ricochetMul, Scaled(damage, self));
        self.ricochetOwner = self.Holder(this);
    }
}
