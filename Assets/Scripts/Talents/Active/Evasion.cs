using UnityEngine;

[CreateAssetMenu(menuName = "Talents/Active/Evasion")]
public class Evasion : ActiveTalent
{
    [Tooltip("Evasion rating gained per cast (no limit; the real chance has diminishing returns).")]
    public int evasionBonus = 17;

    public override string DefaultName => "Evasion";
    public override string DefaultDescription =>
        $"YOU gain +{Num(evasionBonus)} evasion rating. Stacks. Evade chance: rating 25 = {GameRules.EvadeChance(25):0.#}%, 50 = {GameRules.EvadeChance(50):0.#}%, " +
        $"100 = {GameRules.EvadeChance(100):0.#}% (max {GameRules.EvasionCap:0}%).";

    public override void Activate(CardRuntime self, CardRuntime enemy)
    {
        self.evasion += self.SelfEvasion(Scaled(evasionBonus, self)); // 3v3: one card's gain in the team's average rating
        BattleLog.Info($"<color=#6FD3FF>[Evasion] {self.DisplayName} evasion rating {GameRules.EvasionLabel(self.evasion)}</color>");
    }
}
