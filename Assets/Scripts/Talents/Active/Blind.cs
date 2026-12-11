using UnityEngine;

[CreateAssetMenu(menuName = "Talents/Active/Blind")]
public class Blind : ActiveTalent
{
    [Tooltip("Turns the enemy stays blinded.")]
    public int turns = 2;
    [Tooltip("Chance (%) that each of the blinded enemy's normal attacks misses.")]
    public int missChance = 50;
    [Tooltip("Mana the blinded enemy loses every time it misses or is evaded.")]
    public int missManaLoss = 15;
    [Tooltip("Mana you gain every time the blinded enemy misses or is evaded.")]
    public int missManaGain = 10;
    [Tooltip("True damage the blinded enemy takes on every miss, in % of your ATK (0.06 = 6%).")]
    public float missAtkDamage = 0.06f;
    [Tooltip("Chance (%) each skill hit of the blinded enemy deals less damage.")]
    public int skillCutChance = 25;
    [Tooltip("Damage those skill hits lose (0.5 = -50%).")]
    public float skillCut = 0.5f;

    public override string DefaultName => "Blind";
    public override string DefaultDescription =>
        $"Blind the enemy for {N(turns, "turn")}: each of its normal attacks has a {missChance}% chance to miss, and each of its skill hits a {skillCutChance}% chance to deal {P(skillCut)} less damage. " +
        $"Every time it misses or is evaded while blinded, it loses {missManaLoss} Mana, you gain {missManaGain}, and it takes true damage equal to {P(missAtkDamage)} of your ATK.";

    public override void Activate(CardRuntime self, CardRuntime enemy)
    {
        if (!StatusEffects.ApplyBlind(enemy, turns, missChance)) return; // resisted
        enemy.blindManaLoss = missManaLoss;
        enemy.blindManaGain = missManaGain;
        enemy.blindMissDamage = missAtkDamage > 0f ? DamageCalculator.FromStat(self.TotalAttack, missAtkDamage) : 0;
        enemy.blindSkillCutChance = skillCutChance;
        enemy.blindSkillCut = skillCut;
    }
}
