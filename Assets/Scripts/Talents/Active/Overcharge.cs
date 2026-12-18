using UnityEngine;

[CreateAssetMenu(menuName = "Talents/Active/Overcharge")]
public class Overcharge : ActiveTalent
{
    [Tooltip("Skill damage, in % of your ATK (0.10 = 10%).")]
    public float atkPercent = 0.10f;
    [Tooltip("Extra skill damage per Mana drained above the cost, in % of your ATK (0.0015 = 0.15%).")]
    public float perExtraMana = 0.0015f;
    [Tooltip("Mana spent per bonus step.")]
    [BalancerFixed] [LowerIsBetter] public int manaPerStep = 5;
    [Tooltip("ATK and SPD bonus per step (% of base).")]
    [BalancerFixed] public int bonusPerStep = 1;
    [Tooltip("Most ATK / SPD bonus one cast can give (%).")]
    public int maxBonus = 60;
    [Tooltip("Turns the ATK / SPD bonus lasts.")]
    [BalancerFixed] public int turns = 3;

    string SpdKey => "OverchargeSpd" + GetInstanceID();
    string TurnKey => "OverchargeTurns" + GetInstanceID();
    string LastKey => "OverchargeLast" + GetInstanceID();

    public override string DefaultName => "Overcharge";
    public override string DefaultDescription =>
        "Drain ALLIES' remaining Mana. Every " + manaPerStep + $" Mana spent (cost included) gives THIS CARD +{bonusPerStep}% ATK and SPD for {N(turns, "turn")} (max +{maxBonus}%), " +
        $"then deal {PctF(atkPercent)} of YOUR ATK +{P(perExtraMana)} per extra Mana as skill damage. A Spell Echo copy is free and gives its share of the last bonus.";

    public override void Activate(CardRuntime self, CardRuntime enemy)
    {
        var engine = BattleLog.Current;
        int extra = 0, spent = 0, bonus;
        if (engine != null && engine.Echoing)
        {
            // Spell Echo (Dec 2026): the copy is free - no cost counted, no Mana drained; it gives its share (40%) of the last cast's bonus
            bonus = Mathf.Clamp(Mathf.RoundToInt(self.GetTalentState(LastKey, 0) * self.powerMultiplier), 0, maxBonus);
        }
        else
        {
            int paid = self.IsTeam ? BaseCost : GetManaCost(self);
            extra = Mathf.Max(0, self.mana);
            self.mana = 0;
            spent = paid + extra;
            bonus = Mathf.Clamp(Mathf.RoundToInt(spent / Mathf.Max(1, manaPerStep) * bonusPerStep * self.powerMultiplier), 0, maxBonus);
            self.SetTalentState(LastKey, bonus);
        }
        if (bonus > 0)
        {
            self.AddTimedBuff(bonus, 0, turns, self.Holder(this)); // 3v3: THIS CARD's share
            int spd = self.SelfBaseSpeed(this) * bonus / 100;
            if (spd > 0)
            {
                spd = self.AddSelfSpeed(this, spd); // 3v3: THIS CARD's own SPD
                self.SetTalentState(SpdKey, self.GetTalentState(SpdKey, 0) + spd);
                self.SetTalentState(TurnKey, self.BuffTurns(turns)); // Time Dilation
            }
        }
        BattleLog.Info(spent > 0 ? $"<color=#FFD740>[Overcharge] {self.ActorName} burns {spent} Mana: +{bonus}% ATK and SPD for {turns} turns</color>"
                                 : $"<color=#FFD740>[Overcharge] The echo adds +{bonus}% ATK and SPD for {turns} turns (no Mana spent)</color>");
        int dmg = DamageCalculator.WithElement(DamageCalculator.FromStat(self.SumAttack, Scaled(atkPercent, self) + perExtraMana * extra), self, enemy);
        enemy.TakeDamage(dmg, DamageKind.Skill);
    }

    public override void OnTurnStart(CardRuntime self, CardRuntime enemy)
    {
        int t = self.GetTalentState(TurnKey, 0);
        if (t <= 0) return;
        if (--t > 0) { self.SetTalentState(TurnKey, t); return; }
        self.SetTalentState(TurnKey, 0);
        int spd = self.GetTalentState(SpdKey, 0);
        self.SetTalentState(SpdKey, 0);
        if (spd == 0) return;
        self.RemoveSelfSpeed(this, spd);
        BattleLog.Passive(self, $"{self.DisplayName}'s Overcharge SPD wears off");
    }
}
