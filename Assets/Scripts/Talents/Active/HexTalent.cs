using UnityEngine;

[CreateAssetMenu(menuName = "Talents/Active/Hex")]
public class HexTalent : ActiveTalent
{
    [Tooltip("After the swap you permanently gain this % of the gap between the enemy's ATK and DEF " +
             "(as ATK if its ATK is higher, as DEF if its DEF is higher). 100 = the whole gap.")]
    public int gapGainPercent = 100;

    public override string DefaultName => "Hex";
    public override string DefaultDescription =>
        "Swap the enemy's ATK and DEF for good (only another Hex swaps them back). " +
        (gapGainPercent > 0 ? $"THIS CARD then gains {(gapGainPercent == 100 ? "the difference" : $"{gapGainPercent}% of the difference")} for good: as ATK if the enemy's ATK is higher, otherwise as DEF." : "");

    public override void Activate(CardRuntime self, CardRuntime enemy)
    {
        var t = StatusEffects.Aim(enemy); // Backfire: the caster hexes itself (and gains nothing)
        if (!StatusEffects.ApplyHex(t) || gapGainPercent <= 0 || t == self) return; // resisted: no swap, no gain
        int gap = t.TotalAttack - t.TotalDefense;               // after the swap
        // 3v3: THIS CARD's share of the team's ATK / DEF
        float share = !self.IsTeam ? 1f : gap > 0 ? self.SelfBaseAttack(this) / (float)Mathf.Max(1, self.baseAttack) : self.SelfBaseDefense(this) / (float)Mathf.Max(1, self.baseDefense);
        int gain = Mathf.RoundToInt(Mathf.Abs(gap) * gapGainPercent / 100f * share);
        if (gain <= 0) return;
        if (gap > 0) self.attack += gain; else self.defense += gain;
        BattleLog.Info($"<color=#CE93D8>[Hex] {self.ActorName} takes the gap: +{gain} {(gap > 0 ? "ATK" : "DEF")}</color>");
    }
}
