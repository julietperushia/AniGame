using UnityEngine;

[CreateAssetMenu(menuName = "Talents/Active/SoulLink")]
public class SoulLink : ActiveTalent
{
    [Tooltip("Turns the link lasts (counted at the start of your turns).")]
    public int turns = 2;
    [Tooltip("Part of the healing you receive that also hits the enemy as true damage (0.5 = 50%).")]
    public float healToDamage = 0.5f;
    [Tooltip("Part of the damage you take from the enemy's attacks and skills that it takes instead (0.25 = 25%).")]
    public float damageShare = 0.25f;

    public override string DefaultName => "Soul Link";
    public override string DefaultDescription =>
        $"Link souls with the enemy for {N(turns, "turn")}: {PctF(healToDamage)} of all healing you receive also hits the enemy as true damage, " +
        $"and {P(damageShare)} of the damage you take from its attacks and skills is passed on to it instead. If the enemy heals, the link breaks.";

    public override void Activate(CardRuntime self, CardRuntime enemy)
    {
        self.soulLinkTurns = Mathf.Max(self.soulLinkTurns, turns);
        self.soulLinkHeal = Scaled(healToDamage, self);
        self.soulLinkShare = damageShare;
        BattleLog.Info($"<color=#F48FB1>[Soul Link] {self.DisplayName} binds its soul to {enemy.DisplayName} for {turns} turns</color>");
    }
}
