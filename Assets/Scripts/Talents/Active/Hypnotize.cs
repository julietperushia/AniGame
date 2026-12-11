using UnityEngine;

[CreateAssetMenu(menuName = "Talents/Active/Hypnotize")]
public class Hypnotize : ActiveTalent
{
    [Tooltip("Hypnotize stacks added per cast.")]
    [BalancerFixed] public int stacksPerCast = 1;
    [Tooltip("Chance (%) per stack that the enemy attacks itself instead.")]
    public int chancePerStack = 25;
    [Tooltip("Damage of the self-hit, as a part of its normal attack (0.65 = 65%). 3v3: without the team attack scale.")]
    public float selfDamage = 0.65f;
    [Tooltip("Turns the enemy can't be hypnotized after it hit itself.")]
    public int immuneTurns = 1;
    [Tooltip("Mana the enemy loses on every cast.")]
    public int manaDrain = 15;

    public override string DefaultName => "Hypnotize";
    public override string DefaultDescription =>
        $"Drain {manaDrain} of the enemy's Mana and add {(stacksPerCast == 1 ? "a Hypnotize stack" : $"{stacksPerCast} Hypnotize stacks")} to it. Each stack gives it a {Pct(chancePerStack)} chance to attack itself " +
        $"instead of you (that hit deals {P(selfDamage)} of its normal damage; in 3v3 at the card's full strength, so it hurts the whole pool). " +
        $"When it hits itself it loses one stack and can't be hypnotized for {N(immuneTurns, "turn")}.";

    public override void Activate(CardRuntime self, CardRuntime enemy)
    {
        int drained = Mathf.Min(Mathf.Max(0, enemy.mana), manaDrain);
        if (drained > 0)
        {
            enemy.mana -= drained;
            BattleLog.Info($"<color=#BA68C8>[Hypnotize] {enemy.DisplayName} loses {drained} Mana</color>");
        }
        StatusEffects.ApplyHypnotize(enemy, stacksPerCast, Scaled(chancePerStack, self), selfDamage, immuneTurns);
    }
}
