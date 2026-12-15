using UnityEngine;

/// <summary>Moon Priestess (Lunar Phase series, Dec 2026): NEW MOON heals ALLIES; during FULL MOON ALLIES take less damage.</summary>
[CreateAssetMenu(menuName = "Talents/Passive/MoonPriestess")]
public class MoonPriestess : PassiveTalent
{
    [Tooltip("When NEW MOON comes, ALLIES heal this part of their max HP (0.08 = 8%).")]
    public float newMoonHeal = 0.08f;
    [Tooltip("During FULL MOON, ALLIES take this much less damage (0.05 = 5%).")]
    public float fullMoonGuard = 0.05f;

    public override TalentSeries Series => TalentSeries.LunarPhase;
    public override string DefaultName => "Moon Priestess";
    public override string DefaultDescription =>
        $"When NEW MOON comes (even on another card's turn), ALLIES heal {PctF(newMoonHeal)} of their max HP. During FULL MOON, ALLIES take {PctF(fullMoonGuard)} less damage.";

    public override void OnBattleStart(CardRuntime self, CardRuntime enemy)
    {
        LunarCycle.MakeDark(self, this);
        self.moonGuard = Mathf.Max(self.moonGuard, Mathf.Clamp01(Scaled(fullMoonGuard, self)));
    }

    public override void OnMoonPhase(CardRuntime self, CardRuntime enemy, MoonPhase phase)
    {
        if (phase != MoonPhase.NewMoon || !self.IsAlive) return;
        int h = Mathf.Max(1, Mathf.RoundToInt(self.maxHealth * Scaled(newMoonHeal, self)));
        BattleLog.Passive(self, $"<color=#CE93D8>[Moon Priestess] NEW MOON blesses {self.DisplayName}</color>");
        self.Heal(h);
    }
}
