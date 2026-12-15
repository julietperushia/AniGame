using UnityEngine;

/// <summary>Time Dilation (Dec 2026): ALLIES' timed buffs last twice as long, the enemy's half as long (CardRuntime.BuffTurns).</summary>
[CreateAssetMenu(menuName = "Talents/Passive/TimeDilation")]
public class TimeDilation : PassiveTalent
{
    public override string DefaultName => "Time Dilation";
    public override string DefaultDescription =>
        "ALLIES' timed buffs last twice as long, and the enemy's last half as long (timed ATK / DEF, lifesteal, barriers, Endurance, immunity, Mirror Coat, Death's Elegy).";

    public override void OnBattleStart(CardRuntime self, CardRuntime enemy) => self.timeDilation = true;

    /// <summary>Called by BattleEngine.Begin before any battle-start talent, so buffs given at the start already follow it.</summary>
    public static void Prepare(CardRuntime c)
    {
        if (c != null && c.HasTalent<TimeDilation>()) c.timeDilation = true;
    }
}
