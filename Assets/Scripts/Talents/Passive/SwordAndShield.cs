using UnityEngine;

/// <summary>
/// Sword &amp; Shield (Dec 2026): the team fights in one of two forms, chosen at random when the battle starts, and switches every
/// time THIS CARD makes a normal attack. Attacking: damage dealt and taken +50% (a hit taken may switch to Defending first).
/// Defending: damage dealt and taken -50% (the team's attacks and skills may switch to Attacking first).
/// The forms and switches live on CardRuntime (stance) so they work in the damage code.
/// </summary>
[CreateAssetMenu(menuName = "Talents/Passive/SwordAndShield")]
public class SwordAndShield : PassiveTalent
{
    [Tooltip("Attacking: +this damage dealt and taken; Defending: -this (0.5 = 50%).")]
    [BalancerFixed] [TradeOff] public float formBoost = 0.5f;
    [Tooltip("Chance a hit switches the form first (taken while Attacking, dealt while Defending) (0.2 = 20%).")]
    [TradeOff] public float switchChance = 0.2f;

    public override string DefaultName => "Sword & Shield";
    public override string DefaultDescription =>
        "ALLIES fight in a random form that switches every time THIS CARD makes a normal attack. " +
        $"ATTACKING: damage ALLIES deal and take +{P(formBoost)}; when hit, {PctF(switchChance)} chance to switch to DEFENDING first. " +
        $"DEFENDING: damage ALLIES deal and take -{P(formBoost)}; their attacks and skills have a {PctF(switchChance)} chance to switch to ATTACKING first.";

    public override void OnBattleStart(CardRuntime self, CardRuntime enemy)
    {
        self.stanceBoost = Mathf.Clamp01(formBoost);
        self.stanceFlip = Mathf.Clamp01(Scaled(switchChance, self));
        self.stanceOwner = self.Holder(this);
        self.stance = BattleRandom.Range(1, 3);
        BattleLog.Passive(self, $"<color=#9FA8DA>[Sword & Shield] {self.DisplayName} starts in {(self.stance == 1 ? "ATTACKING" : "DEFENDING")} form</color>");
    }

    // THIS CARD's normal attacks switch the form (hit or miss); hits made by an active talent (Flurry, Assassinate) don't
    public override void OnAfterAttack(CardRuntime self, CardRuntime enemy) => Switch(self);
    public override void OnAttackMissed(CardRuntime self, CardRuntime enemy) => Switch(self);

    static void Switch(CardRuntime self)
    {
        if (self.stance == 0) return;
        var engine = BattleLog.Current;
        if (engine != null && engine.ActiveCaster == self) return;
        if (self.IsTeam && self.stanceOwner != null && self.currentMember != self.stanceOwner) return;
        self.SetStance(self.stance == 1 ? 2 : 1, "switches");
    }
}
