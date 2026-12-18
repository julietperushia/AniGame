using UnityEngine;

/// <summary>Shadow's Grip (Yin &amp; Yang series, Dec 2026): THIS CARD is DARK. Every round ENEMIES lose part of their current DEF,
/// much more while the Balance leans to YIN.</summary>
[CreateAssetMenu(menuName = "Talents/Passive/ShadowsGrip")]
public class ShadowsGrip : PassiveTalent
{
    [Tooltip("Start of every round: ENEMIES lose this part of their current DEF (0.02 = 2%).")]
    public float defLoss = 0.02f;
    [Tooltip("...or this much while the Balance is at YIN -threshold or less (0.05 = 5%).")]
    public float yinDefLoss = 0.05f;
    [Tooltip("YIN points needed for the bigger loss.")]
    [LowerIsBetter] public int yinThreshold = 3;

    public override TalentSeries Series => TalentSeries.YinYang;
    public override string DefaultName => "Shadow's Grip";
    public override string DefaultDescription =>
        $"THIS CARD always counts as a DARK card. At the start of each round, ENEMIES lose {PctF(defLoss)} of their current DEF, " +
        $"{PctF(yinDefLoss)} if {YinWord} is -{yinThreshold} or less.";

    public override void OnBattleStart(CardRuntime self, CardRuntime enemy) => SeriesElement.Lock(self, this, CardElement.Dark);

    /// <summary>Called by <see cref="YinYang.TickRound"/>.</summary>
    public void Tick(CardRuntime self, BattleEngine e)
    {
        var foe = self.opponent;
        if (foe == null || !foe.IsAlive) return;
        bool yin = e.Balance <= -yinThreshold;
        float p = Mathf.Clamp01((yin ? yinDefLoss : defLoss) * self.PowerOf(this));
        int loss = Mathf.Max(1, Mathf.RoundToInt(foe.TotalDefense * p));
        BattleLog.Passive(self, $"<color=#9A9AB8>[Shadow's Grip] {(yin ? $"{YinWord} tightens its grip" : "Shadows grip")} on {foe.DisplayName}: -{loss} DEF</color>");
        e.ApplyStatChange(self, this, () => foe.defense -= loss); // the stat rules apply (Purify, Backfire...)
    }
}
