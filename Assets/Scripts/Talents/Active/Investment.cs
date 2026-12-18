using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Investment (Dec 2026): ALLIES pay part of their current HP, ATK, DEF and SPD; after some of THIS CARD's turns they get
/// all of it back twice over (the HP as +max HP and a heal). Lost if the team falls first. Several investments run side by side.
/// </summary>
[CreateAssetMenu(menuName = "Talents/Active/Investment")]
public class Investment : ActiveTalent
{
    [Tooltip("Part of the current HP, ATK, DEF and SPD invested (0.15 = 15%). 3v3 team vs team: the HP part is cut like every team talent.")]
    [TradeOff] public float investPercent = 0.15f;
    [Tooltip("THIS CARD's turns until the payout.")]
    [BalancerFixed] [LowerIsBetter] public int turns = 3;
    [Tooltip("Payout, as a multiple of what was invested (2 = twice over).")]
    public float returnMultiplier = 2f;

    class Deal { public int turns, hp, atk, def, spd; }
    string Key => "Investment" + GetInstanceID();

    public override string DefaultName => "Investment";
    public override string DefaultDescription =>
        $"Invest {P(investPercent)} of ALLIES' current HP, ATK, DEF and SPD. After {N(turns, "turn")} ALLIES get it all back {Mul(returnMultiplier)} " +
        "(the HP as +max HP and a heal). If YOUR TEAM falls first, the investment is lost.";

    public override void Activate(CardRuntime self, CardRuntime enemy)
    {
        var deal = new Deal { turns = Mathf.Max(1, turns) };
        deal.hp = self.PayHealth(Mathf.RoundToInt(self.health * investPercent * DamageCalculator.SkillScale(self)));
        deal.atk = Mathf.Max(0, Mathf.RoundToInt(self.TotalAttack * investPercent));
        deal.def = Mathf.Max(0, Mathf.RoundToInt(self.TotalDefense * investPercent));
        deal.spd = Mathf.Max(0, Mathf.RoundToInt(self.TotalSpeed * investPercent));
        self.attack -= deal.atk;
        self.defense -= deal.def;
        self.speed -= deal.spd;
        var deals = self.GetTalentState<List<Deal>>(Key, null);
        if (deals == null) { deals = new List<Deal>(); self.SetTalentState(Key, deals); }
        deals.Add(deal);
        BattleLog.Info($"<color=#FFD54F>[Investment] {self.ActorName} invests {deal.hp} HP, {deal.atk} ATK, {deal.def} DEF and {deal.spd} SPD for {deal.turns} turns</color>");
    }

    public override void OnTurnStart(CardRuntime self, CardRuntime enemy)
    {
        var deals = self.GetTalentState<List<Deal>>(Key, null);
        if (deals == null || deals.Count == 0) return;
        for (int i = deals.Count - 1; i >= 0; i--)
        {
            var d = deals[i];
            if (--d.turns > 0) continue;
            deals.RemoveAt(i);
            float m = Mathf.Max(0f, Scaled(returnMultiplier, self));
            int hp = Mathf.RoundToInt(d.hp * m), atk = Mathf.RoundToInt(d.atk * m), def = Mathf.RoundToInt(d.def * m), spd = Mathf.RoundToInt(d.spd * m);
            self.attack += atk;
            self.defense += def;
            self.speed += spd;
            self.maxHealth += hp;
            BattleLog.Passive(self, $"<color=#FFD54F>[Investment] The investment pays off: +{hp} max HP, +{atk} ATK, +{def} DEF, +{spd} SPD</color>");
            bool was = self.fullScale;
            self.fullScale = true; // already in proportion
            self.Heal(hp);
            self.fullScale = was;
        }
    }
}
