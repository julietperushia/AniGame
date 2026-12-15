using UnityEngine;

/// <summary>
/// Backfire (Dec 2026): every debuff the enemy gives this team lands on the enemy instead (StatusEffects.Aim; stat drops in
/// BattleEngine.ApplyStatRules). It only sends debuffs back: the enemy keeps its own buffs. Two Backfire sides cancel out.
/// </summary>
[CreateAssetMenu(menuName = "Talents/Passive/Backfire")]
public class Backfire : PassiveTalent
{
    public override string DefaultName => "Backfire";
    public override string DefaultDescription =>
        "Every debuff the enemy gives ALLIES (stat drops too) lands on the enemy instead.";

    public override void OnBattleStart(CardRuntime self, CardRuntime enemy) => self.backfire = true;

    /// <summary>Called by BattleEngine.Begin before any battle-start talent, so the first debuffs already bounce.</summary>
    public static void Prepare(CardRuntime c)
    {
        if (c != null && c.HasTalent<Backfire>()) c.backfire = true;
    }
}
