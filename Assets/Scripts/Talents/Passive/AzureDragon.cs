using UnityEngine;

/// <summary>Azure Dragon (Four Symbols series, Dec 2026): THIS CARD is TREE. Awakens after ALLIES' 3rd normal attack: ALLIES gain SPD,
/// and their first attack each round can't miss and cuts the ENEMIES' SPD for good.</summary>
[CreateAssetMenu(menuName = "Talents/Passive/AzureDragon")]
public class AzureDragon : PassiveTalent
{
    [Tooltip("ALLIES' normal attacks (missed ones too, not skill hits) before the Dragon awakens.")]
    [BalancerFixed] [LowerIsBetter] public int attacksToAwaken = 3;
    [Tooltip("Awake: ALLIES gain this part of their base SPD (0.15 = 15%).")]
    public float speedBonus = 0.15f;
    [Tooltip("Awake: ALLIES' first attack each round can't miss and cuts the ENEMIES' SPD by this part of their base SPD for good (0.04 = 4%).")]
    public float slowPerRound = 0.04f;

    public override TalentSeries Series => TalentSeries.FourSymbols;
    public override string DefaultName => "Azure Dragon";
    public override string DefaultDescription =>
        $"THIS CARD always counts as a TREE card, and element weaknesses can't hurt it. Awakens after ALLIES make {N(attacksToAwaken, "normal attack")}: " +
        $"ALLIES gain {PctF(speedBonus)} SPD, and their first attack each round can't miss and cuts the ENEMIES' SPD by {PctF(slowPerRound)} for good.";

    const string Key = "AzureDragon.attacks";
    /// <summary>ALLIES' normal attacks counted so far (the battle chip).</summary>
    public int Attacks(CardRuntime rt) => rt.GetTalentState(Key, 0);

    public override void OnBattleStart(CardRuntime self, CardRuntime enemy) => SeriesElement.Lock(self, this, CardElement.Tree);

    public override void OnAnyAttack(CardRuntime self, CardRuntime enemy, CardRuntime attacker)
    {
        if (attacker != self || self.dragonAwake || !self.IsAlive) return;
        var e = BattleLog.Current;
        if (e != null && e.CurrentAttack != null && e.CurrentAttack.skillHit) return; // skill hits (Flurry...) don't count
        int n = Attacks(self) + 1;
        self.SetTalentState(Key, n);
        if (n < Mathf.Max(1, attacksToAwaken)) return;
        self.dragonAwake = true;
        self.dragonSlow = Scaled(slowPerRound, self);
        self.dragonSource = this;
        int gain = Mathf.Max(1, Mathf.RoundToInt(self.baseSpeed * Scaled(speedBonus, self)));
        self.speed += gain;
        FourSymbols.Awakens(self, this, $"{self.DisplayName} +{gain} SPD, and the first attack each round can't miss");
    }
}
