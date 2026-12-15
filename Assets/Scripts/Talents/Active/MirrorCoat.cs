using UnityEngine;

[CreateAssetMenu(menuName = "Talents/Active/MirrorCoat")]
public class MirrorCoat : ActiveTalent
{
    [Tooltip("Turns the coat lasts (counted at the start of your turns).")]
    public int turns = 2;
    [Tooltip("Skill and true damage taken cut (0.35 = 35%). Burn, Poison and Bleed don't count.")]
    public float damageCut = 0.35f;
    [Tooltip("Part of the blocked damage sent back as true damage (0.40 = 40%).")]
    public float reflectPercent = 0.40f;

    public override string DefaultName => "Mirror Coat";
    public override string DefaultDescription =>
        $"For {N(turns, "turn")}, skill and true damage ALLIES take (not Burn, Poison or Bleed) is cut by {PctF(damageCut, 0.9f)}, " +
        $"and {PctF(reflectPercent)} of the blocked damage is reflected as true damage.";

    public override void Activate(CardRuntime self, CardRuntime enemy)
    {
        self.mirrorCoatTurns = Mathf.Max(self.mirrorCoatTurns, self.BuffTurns(turns)); // Time Dilation
        self.mirrorCoatCut = Mathf.Min(0.9f, Scaled(damageCut, self));
        self.mirrorCoatReflect = Scaled(reflectPercent, self);
        BattleLog.Info($"<color=#80DEEA>[Mirror Coat] {self.DisplayName} shimmers: skill damage -{self.mirrorCoatCut * 100f:0}% for {turns} turns</color>");
    }
}
