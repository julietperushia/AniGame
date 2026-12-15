using UnityEngine;

[CreateAssetMenu(menuName = "Talents/Active/BloodPact")]
public class BloodPact : ActiveTalent
{
    [Tooltip("HP sacrificed, in % of your CURRENT HP (0.15 = 15%). Never below 1 HP; barriers don't block it.")]
    public float hpCost = 0.15f;
    [Tooltip("ATK bonus (% of base ATK).")]
    public int atkBonus = 25;
    [Tooltip("Lifesteal bonus (% points). 3v3: the casting card's attacks only.")]
    public int lifestealBonus = 30;
    [Tooltip("Turns the bonus lasts.")]
    public int turns = 3;

    public override string DefaultName => "Blood Pact";
    public override string DefaultDescription =>
        $"Sacrifice {P(hpCost)} of ALLIES' current HP: THIS CARD gains +{Pct(atkBonus)} ATK and +{Pct(lifestealBonus)} Lifesteal for {N(turns, "turn")}.";

    public override void Activate(CardRuntime self, CardRuntime enemy)
    {
        int lost = self.PayHealth(Mathf.RoundToInt(self.health * hpCost * DamageCalculator.SkillScale(self))); // 3v3 team vs team: cut like the team's talents
        int atk = Scaled(atkBonus, self), ls = Scaled(lifestealBonus, self);
        self.AddTimedBuff(atk, 0, turns, self.Holder(this));     // 3v3: THIS CARD's share
        self.AddTimedLifesteal(ls, turns, self.Holder(this));    // 3v3: THIS CARD's attacks
        BattleLog.Info($"<color=#C62828>[Blood Pact] {self.ActorName} pays {lost} HP: +{atk}% ATK and +{ls}% Lifesteal for {turns} turns</color>");
    }
}
