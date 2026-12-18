using UnityEngine;

/// <summary>
/// Blood Pact (Lunar Phase series since 15 Dec 2026): pay HP for a timed ATK and Lifesteal buff. FULL MOON: no HP to pay.
/// CRESCENT MOON: the buff lasts 1 turn longer. While the buff is on, Mana Regeneration is cut and it can't be cast again.
/// </summary>
[CreateAssetMenu(menuName = "Talents/Active/BloodPact")]
public class BloodPact : ActiveTalent
{
    [Tooltip("HP sacrificed, in % of your CURRENT HP (0.15 = 15%). Never below 1 HP; barriers don't block it.")]
    [LowerIsBetter] public float hpCost = 0.15f;
    [Tooltip("ATK bonus (% of base ATK).")]
    public int atkBonus = 25;
    [Tooltip("Lifesteal bonus (% points). 3v3: the casting card's attacks only.")]
    public int lifestealBonus = 30;
    [Tooltip("Turns the bonus lasts.")]
    public int turns = 3;
    [Tooltip("CRESCENT MOON: extra turns the bonus lasts when cast then.")]
    public int crescentExtraTurns = 1;
    [Tooltip("ALLIES' Mana Regeneration cut while the buff is on (0.8 = -80%). It can't be cast again until the buff ends.")]
    [LowerIsBetter] public float manaRegenCut = 0.8f;

    public override TalentSeries Series => TalentSeries.LunarPhase;
    public override string DefaultName => "Blood Pact";
    public override string DefaultDescription =>
        $"Sacrifice {P(hpCost)} of ALLIES' current HP: THIS CARD gains +{Pct(atkBonus)} ATK and +{Pct(lifestealBonus)} Lifesteal for {N(turns, "turn")}. " +
        $"FULL MOON: no HP is sacrificed. CRESCENT MOON: the buff lasts {N(crescentExtraTurns, "more turn")}. " +
        $"While the buff is on, ALLIES' Mana Regeneration is cut by {P(manaRegenCut)} and Blood Pact can't be cast.";

    public override void OnBattleStart(CardRuntime self, CardRuntime enemy) => LunarCycle.MakeDark(self, this);

    public override bool CanActivate(CardRuntime self, CardRuntime enemy) => self.bloodPactTurns <= 0;

    public override void Activate(CardRuntime self, CardRuntime enemy)
    {
        var moon = LunarCycle.Current;
        bool full = moon == MoonPhase.FullMoon && LunarCycle.InBattle(BattleLog.Current);
        bool crescent = moon == MoonPhase.Crescent;
        int lost = full ? 0 : self.PayHealth(Mathf.RoundToInt(self.health * hpCost * DamageCalculator.SkillScale(self))); // 3v3 team vs team: cut like the team's talents
        int atk = Scaled(atkBonus, self), ls = Scaled(lifestealBonus, self);
        int t = turns + (crescent ? Mathf.Max(0, crescentExtraTurns) : 0);
        self.AddTimedBuff(atk, 0, t, self.Holder(this));     // 3v3: THIS CARD's share
        self.AddTimedLifesteal(ls, t, self.Holder(this));    // 3v3: THIS CARD's attacks
        self.bloodPactTurns = Mathf.Max(self.bloodPactTurns, self.BuffTurns(t));
        self.bloodPactRegenCut = Mathf.Clamp01(manaRegenCut);
        BattleLog.Info($"<color=#C62828>[Blood Pact] {self.ActorName} " + (full ? "drinks the FULL MOON's blood (no HP paid)" : $"pays {lost} HP") +
                       $": +{atk}% ATK and +{ls}% Lifesteal for {t} turns{(crescent ? $" (CRESCENT MOON: +{crescentExtraTurns})" : "")}</color>");
    }
}
