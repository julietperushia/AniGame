using UnityEngine;

[CreateAssetMenu(menuName = "Talents/Active/Paralysis")]
public class Paralysis : ActiveTalent
{
    [Tooltip("Chance (%) to Stun the enemy each cast.")]
    public int stunChance = 40;
    [Tooltip("DEF the stunned enemy loses for good, in % of its base DEF.")]
    public int defLossPercent = 10;
    [Tooltip("Stun chance (%) of the next cast after a failed one.")]
    public int boostedChance = 75;
    [Tooltip("DEF the enemy loses when the stun fails, in % of its base DEF.")]
    public int missDefLoss = 5;

    string Key => "ParalysisBoost" + GetInstanceID();

    public override string DefaultName => "Paralysis";
    public override string DefaultDescription =>
        $"{Pct(stunChance)} chance to Stun the enemy: it skips its next turn and permanently loses {defLossPercent}% of its base DEF. " +
        $"If the stun fails, the enemy still loses {missDefLoss}% of its base DEF and your next cast has a {boostedChance}% chance to stun.";

    public override void Activate(CardRuntime self, CardRuntime enemy)
    {
        bool boosted = self.GetTalentState(Key, false);
        int chance = Scaled(stunChance, self);
        if (boosted) chance = Mathf.Max(chance, boostedChance);
        if (BattleRandom.Chance(chance))
        {
            self.SetTalentState(Key, false);
            StatusEffects.ApplyStun(enemy, defLossPercent);
            return;
        }
        self.SetTalentState(Key, true);
        int loss = enemy.baseDefense * Mathf.Max(0, missDefLoss) / 100;
        enemy.defense -= loss;
        BattleLog.Info($"<color=#FFE14D>[Paralysis] The stun failed ({chance}% chance): {enemy.DisplayName} DEF -{loss}, the next try has {boostedChance}%</color>");
    }
}
