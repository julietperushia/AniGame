using UnityEngine;

/// <summary>Moonblade (Lunar Phase series, Dec 2026): during CRESCENT MOON the enemy can't evade ALLIES' attacks and THIS CARD crits more.
/// Works in BattleEngine.NormalAttack.</summary>
[CreateAssetMenu(menuName = "Talents/Passive/Moonblade")]
public class Moonblade : PassiveTalent
{
    [Tooltip("THIS CARD's extra crit rate (%) during CRESCENT MOON.")]
    public int crescentCrit = 15;

    public override TalentSeries Series => TalentSeries.LunarPhase;
    public override string DefaultName => "Moonblade";
    public override string DefaultDescription =>
        $"During CRESCENT MOON, ENEMIES can't evade ALLIES' attacks and THIS CARD gains +{Pct(crescentCrit)} crit rate.";

    public override void OnBattleStart(CardRuntime self, CardRuntime enemy)
    {
        LunarCycle.MakeDark(self, this);
        self.moonbladeSight = true;
        self.moonbladeCrit = Mathf.Max(self.moonbladeCrit, Scaled(crescentCrit, self));
        self.moonbladeOwner = self.Holder(this);
    }

}
