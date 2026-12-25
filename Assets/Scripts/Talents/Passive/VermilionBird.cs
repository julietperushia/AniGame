using UnityEngine;

/// <summary>Vermilion Bird (Four Symbols series, Dec 2026): THIS CARD is FIRE. Awakens the first time YOUR HP drops under 30%: heals and gives
/// THIS CARD ATK; then every attack it makes while under 30% HP gives a barrier from the damage dealt.</summary>
[CreateAssetMenu(menuName = "Talents/Passive/VermilionBird")]
public class VermilionBird : PassiveTalent
{
    [Tooltip("The Bird awakens the first time HP drops under this part of max HP (0.3 = 30%); its barrier works under it too.")]
    [BalancerFixed] [TradeOff] public float hpThreshold = 0.3f;
    [Tooltip("Awakening: heal this part of max HP (0.3 = 30%).")]
    public float healPercent = 0.3f;
    [Tooltip("Awakening: THIS CARD gains this part of its base ATK for good (0.1 = 10%).")]
    public float atkBonus = 0.1f;
    [Tooltip("Awake: every attack THIS CARD makes under the threshold gives a barrier of this part of the damage dealt (0.3 = 30%).")]
    public float shieldShare = 0.3f;

    public override TalentSeries Series => TalentSeries.FourSymbols;
    public override string DefaultName => "Vermilion Bird";
    public override string DefaultDescription =>
        $"THIS CARD always counts as a FIRE card, and element weaknesses can't hurt it. Awakens the first time YOUR HP drops under {P(hpThreshold)}: " +
        $"YOU heal {PctF(healPercent)} of max HP and gain {PctF(atkBonus)} ATK. After that, every attack YOU make while YOUR HP is under {P(hpThreshold)} " +
        $"gives YOU a barrier of {PctF(shieldShare)} of the damage dealt.";

    const string Key = "VermilionBird.awake";
    public bool IsAwake(CardRuntime rt) => rt.GetTalentState(Key, false);

    public override void OnBattleStart(CardRuntime self, CardRuntime enemy) => SeriesElement.Lock(self, this, CardElement.Fire);

    /// <summary>After any HP loss (<see cref="FourSymbols.AfterHpLoss"/>): the first drop under the threshold awakens the Bird.</summary>
    public void Check(CardRuntime self)
    {
        if (IsAwake(self) || !self.IsAlive || self.health >= self.maxHealth * Mathf.Clamp01(hpThreshold)) return;
        self.SetTalentState(Key, true);
        float pw = self.PowerOf(this); // called from the damage step, not from this talent's own call
        BattleLog.From(this, () =>
        {
            FourSymbols.Awakens(self, this, $"{self.DisplayName} rises from the flames");
            int heal = Mathf.Max(1, Mathf.RoundToInt(self.maxHealth * healPercent * pw));
            bool was = self.fullScale;
            self.fullScale = true; // a passive: no 3v3 talent scale on the heal
            self.Heal(heal);
            self.fullScale = was;
            int gain = Mathf.Max(1, Mathf.RoundToInt(self.SelfBaseAttack(this) * atkBonus * pw));
            var e = BattleLog.Current;
            if (e != null) e.ApplyStatChange(self, this, () => self.attack += gain);
            else self.attack += gain;
            BattleLog.Passive(self, $"<color=#{FourSymbols.Color}>[Vermilion Bird] {self.ActorName} +{gain} ATK</color>");
        });
    }

    public override void OnAfterAttack(CardRuntime self, CardRuntime enemy)
    {
        if (!IsAwake(self) || !self.IsAlive || !self.lastAttackLanded || self.lastDamageDealt <= 0) return;
        if (self.health >= self.maxHealth * Mathf.Clamp01(hpThreshold)) return;
        int b = Mathf.Max(1, Mathf.RoundToInt(self.lastDamageDealt * Scaled(shieldShare, self)));
        self.shield += b;
        BattleLog.Passive(self, $"<color=#{FourSymbols.Color}>[Vermilion Bird] Flames shield {self.ActorName}: +{b} barrier</color>");
    }
}
