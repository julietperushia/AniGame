using UnityEngine;

/// <summary>White Tiger (Four Symbols series, Dec 2026): THIS CARD is LIGHTNING. Awakens after ALLIES' first critical hit: ALLIES gain
/// crit rate and crit damage, and every later critical hit gives them ATK for good.</summary>
[CreateAssetMenu(menuName = "Talents/Passive/WhiteTiger")]
public class WhiteTiger : PassiveTalent
{
    [Tooltip("Critical hits ALLIES must land before the Tiger awakens.")]
    [BalancerFixed] [LowerIsBetter] public int critsToAwaken = 1;
    [Tooltip("Awake: ALLIES' crit rate (+15 = +15%).")]
    public int critRateBonus = 15;
    [Tooltip("Awake: ALLIES' crit damage (+20 = +20%).")]
    public int critDamageBonus = 20;
    [Tooltip("Awake: every critical hit ALLIES land gives them this part of their base ATK for good (0.04 = 4%).")]
    public float atkPerCrit = 0.04f;

    public override TalentSeries Series => TalentSeries.FourSymbols;
    public override string DefaultName => "White Tiger";
    public override string DefaultDescription =>
        $"THIS CARD always counts as a LIGHTNING card, and element weaknesses can't hurt it. Awakens after ALLIES land {N(critsToAwaken, "critical hit")}: " +
        $"ALLIES gain {Pct(critRateBonus)} crit rate and {Pct(critDamageBonus)} crit damage, and {PctF(atkPerCrit)} ATK for good every time they land a critical hit after that.";

    const string Key = "WhiteTiger.crits";
    const string AwakeKey = "WhiteTiger.awake";
    public int Crits(CardRuntime rt) => rt.GetTalentState(Key, 0);
    public bool IsAwake(CardRuntime rt) => rt.GetTalentState(AwakeKey, false);

    public override void OnBattleStart(CardRuntime self, CardRuntime enemy) => SeriesElement.Lock(self, this, CardElement.Lightning);

    public override void OnAnyAttack(CardRuntime self, CardRuntime enemy, CardRuntime attacker)
    {
        if (attacker != self || !self.IsAlive || !self.lastAttackLanded || !self.lastAttackWasCrit) return;
        if (IsAwake(self))
        {
            int gain = Mathf.Max(1, Mathf.RoundToInt(self.baseAttack * Scaled(atkPerCrit, self)));
            self.attack += gain;
            BattleLog.Passive(self, $"<color=#{FourSymbols.Color}>[White Tiger] The critical hit feeds the Tiger: {self.DisplayName} +{gain} ATK</color>");
            return;
        }
        int n = Crits(self) + 1;
        self.SetTalentState(Key, n);
        if (n < Mathf.Max(1, critsToAwaken)) return;
        self.SetTalentState(AwakeKey, true);
        int cr = Scaled(critRateBonus, self), cd = Scaled(critDamageBonus, self);
        self.critRate += cr;
        self.critDamage += cd;
        FourSymbols.Awakens(self, this, $"{self.DisplayName} +{cr}% crit rate and +{cd}% crit damage");
    }
}
