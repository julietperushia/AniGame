using UnityEngine;

[CreateAssetMenu(menuName = "Talents/Active/Poison")]
public class Poison : ActiveTalent
{
    [Tooltip("Poison stacks added per cast.")]
    public int stacksPerCast = 1;
    [Tooltip("True damage per turn per stack, in % of the target's max HP (0.05 = 5%).")]
    public float percentPerStack = 0.05f;
    [Tooltip("Flat true damage added to every tick.")]
    public int flatDamage = 5;
    [Tooltip("Chance (%) a Poison tick misses with one stack. A miss cures it: every stack is removed.")]
    [LowerIsBetter] public int missBase = 15;
    [Tooltip("Miss chance (%) added for every stack after the first.")]
    [LowerIsBetter] public int missPerStack = 5;

    public override string DefaultName => "Poison";
    public override string DefaultDescription =>
        $"Inflict {(stacksPerCast == 1 ? "a Poison stack" : $"{stacksPerCast} Poison stacks")}: each turn the enemy takes {flatDamage} + {PctF(percentPerStack)} of its max HP as true damage per stack. " +
        $"Each tick can miss ({missBase}%, +{missPerStack}% per extra stack); a miss removes every stack.";

    public override void Activate(CardRuntime self, CardRuntime enemy)
    {
        StatusEffects.ApplyPoison(enemy, stacksPerCast, Scaled(percentPerStack, self), flatDamage, missBase, missPerStack);
    }
}
