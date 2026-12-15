using UnityEngine;

[CreateAssetMenu(menuName = "Talents/Passive/Haste")]
public class Haste : PassiveTalent
{
    [Tooltip("SPD bonus, in % of base SPD.")]
    public int spdBonus = 15;
    [Tooltip("Chance each turn to attack a second time while you are faster (0.2 = 20%).")]
    public float doubleChance = 0.20f;

    public override string DefaultName => "Haste";
    public override string DefaultDescription =>
        $"THIS CARD gains +{Pct(spdBonus)} SPD. While it is faster than the enemy, each of its turns has a {PctF(doubleChance)} chance to attack again.";

    public override void OnBattleStart(CardRuntime self, CardRuntime enemy)
    {
        // Dec 2026: THIS CARD only (3v3: its own SPD and its own turns)
        self.AddSelfSpeed(this, Mathf.Max(1, self.SelfBaseSpeed(this) * Scaled(spdBonus, self) / 100));
        var m = self.Holder(this);
        if (m != null) m.hasteChance = Mathf.Max(m.hasteChance, Scaled(doubleChance, self));
        else self.hasteChance = Scaled(doubleChance, self);
    }
}
