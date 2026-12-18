using UnityEngine;

/// <summary>Sun's Grace (Yin &amp; Yang series, Dec 2026): THIS CARD is LIGHT. Every round ALLIES heal, much more while the Balance leans to YANG.</summary>
[CreateAssetMenu(menuName = "Talents/Passive/SunsGrace")]
public class SunsGrace : PassiveTalent
{
    [Tooltip("Start of every round: ALLIES heal this part of their max HP (0.01 = 1%).")]
    public float heal = 0.01f;
    [Tooltip("...or this much while the Balance is at YANG +threshold or more (0.05 = 5%).")]
    public float yangHeal = 0.05f;
    [Tooltip("YANG points needed for the bigger heal.")]
    [LowerIsBetter] public int yangThreshold = 3;

    public override TalentSeries Series => TalentSeries.YinYang;
    public override string DefaultName => "Sun's Grace";
    public override string DefaultDescription =>
        $"THIS CARD always counts as a LIGHT card. At the start of each round, ALLIES heal {PctF(heal)} of their max HP, " +
        $"{PctF(yangHeal)} if {YangWord} is +{yangThreshold} or more.";

    public override void OnBattleStart(CardRuntime self, CardRuntime enemy) => SeriesElement.Lock(self, this, CardElement.Light);

    /// <summary>Called by <see cref="YinYang.TickRound"/>.</summary>
    public void Tick(CardRuntime self, BattleEngine e)
    {
        bool yang = e.Balance >= yangThreshold;
        float p = (yang ? yangHeal : heal) * self.PowerOf(this);
        int h = Mathf.Max(1, Mathf.RoundToInt(self.maxHealth * p));
        BattleLog.Passive(self, $"<color=#FFF59D>[Sun's Grace] {(yang ? $"{YangWord} shines" : "The sun warms")} {self.DisplayName}</color>");
        self.Heal(h);
    }
}
