using UnityEngine;

/// <summary>Black Tortoise (Four Symbols series, Dec 2026): THIS CARD is WATER. Awakens after 3 normal attacks hit YOU: ALLIES' DEF is higher
/// for good (now and after every change), and the ENEMIES can't increase their DEF.</summary>
[CreateAssetMenu(menuName = "Talents/Passive/BlackTortoise")]
public class BlackTortoise : PassiveTalent
{
    [Tooltip("Normal attacks that must hit YOU (YOUR TEAM in 3v3) before the Tortoise awakens.")]
    [BalancerFixed] [LowerIsBetter] public int hitsToAwaken = 3;
    [Tooltip("Awake: ALLIES' DEF is this much higher for the rest of the battle, now and after every change (0.14 = 14%).")]
    public float defBonus = 0.14f;

    public override TalentSeries Series => TalentSeries.FourSymbols;
    public override string DefaultName => "Black Tortoise";
    public override string DefaultDescription =>
        $"THIS CARD always counts as a WATER card, and element weaknesses can't hurt it. Awakens after YOU are hit by {N(hitsToAwaken, "normal attack")}: " +
        $"ALLIES' DEF is {PctF(defBonus)} higher for the rest of the battle (now and after every change), and the ENEMIES can't increase their DEF.";

    const string Key = "BlackTortoise.hits";
    const string AwakeKey = "BlackTortoise.awake";
    public int Hits(CardRuntime rt) => rt.GetTalentState(Key, 0);
    public bool IsAwake(CardRuntime rt) => rt.GetTalentState(AwakeKey, false);

    public override void OnBattleStart(CardRuntime self, CardRuntime enemy) => SeriesElement.Lock(self, this, CardElement.Water);

    public override void OnHitTaken(CardRuntime self, CardRuntime attacker, int damage, bool crit)
    {
        if (IsAwake(self) || !self.IsAlive) return;
        var e = BattleLog.Current;
        if (e != null && e.CurrentAttack != null && e.CurrentAttack.skillHit) return; // skill hits (Flurry...) don't count
        int n = Hits(self) + 1;
        self.SetTalentState(Key, n);
        if (n < Mathf.Max(1, hitsToAwaken)) return;
        self.SetTalentState(AwakeKey, true);
        int before = self.TotalDefense;
        self.tortoiseDef = Mathf.Max(self.tortoiseDef, Scaled(defBonus, self));
        var foe = attacker ?? self.opponent;
        if (foe != null) foe.defLocked = true;
        FourSymbols.Awakens(self, this, $"{self.DisplayName} DEF {before} → {self.TotalDefense}; {(foe != null ? foe.DisplayName : "the enemy")} can't raise its DEF any more");
    }
}
