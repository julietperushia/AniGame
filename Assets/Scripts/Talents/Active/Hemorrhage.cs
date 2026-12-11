using UnityEngine;

[CreateAssetMenu(menuName = "Talents/Active/Hemorrhage")]
public class Hemorrhage : ActiveTalent
{
    [Tooltip("Bleed stacks given per cast.")]
    [BalancerFixed] public int stacks = 4;
    [Tooltip("True damage per opened stack, in % of the bleeding card's max HP (0.03 = 3%).")]
    public float bleedPercent = 0.03f;
    [Tooltip("Most Bleed stacks the enemy can have.")]
    public int maxStacks = 8;

    public override string DefaultName => "Hemorrhage";
    public override string DefaultDescription =>
        $"Give the enemy {stacks} Bleed stacks (max {maxStacks}). Every time it makes a normal attack, one stack opens: " +
        $"it takes true damage equal to {PctF(bleedPercent)} of its max HP.";

    public override void Activate(CardRuntime self, CardRuntime enemy) =>
        StatusEffects.ApplyBleed(enemy, stacks, Scaled(bleedPercent, self), maxStacks);
}
