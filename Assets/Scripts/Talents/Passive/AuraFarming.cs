using UnityEngine;

/// <summary>
/// Aura Farming (Dec 2026): does nothing in battle. A won battle pays +rewardBonus (x2) of its rewards, half of that in 3v3
/// (PlayerProfile.AuraRewardMultiplier); campaign LOC battles have a small chance to be won at once (BattleEngine.CampaignFloor).
/// Reroll only: never from packs, the first card, enemies or random draws (<see cref="RerollOnly"/>).
/// </summary>
[CreateAssetMenu(menuName = "Talents/Passive/AuraFarming")]
public class AuraFarming : PassiveTalent
{
    [Tooltip("Extra rewards after a won battle (1 = +100%, the rewards are doubled).")]
    [BalancerFixed] public float rewardBonus = 1f;
    [Tooltip("3v3: share of the extra rewards (0.5 = half: +50%).")]
    [BalancerFixed] public float teamShare = 0.5f;
    [Tooltip("Campaign LOC battles: chance to win at once when the battle starts (0.01 = 1%).")]
    [BalancerFixed] public float instantWinChance = 0.01f;

    public override string DefaultName => "Aura Farming";
    public override bool RerollOnly => true;

    public override string DefaultDescription =>
        $"Does nothing in battle, but YOUR rewards after a win are +{P(rewardBonus)} (+{P(rewardBonus * teamShare)} in 3v3). " +
        $"LOC battles: {P(instantWinChance)} chance to win at once. Only from Talent rerolls.";

    /// <summary>Reward multiplier of a fighter (1 = no Aura Farming).</summary>
    public static float RewardMultiplier(CardRuntime fighter)
    {
        if (fighter == null) return 1f;
        foreach (var t in fighter.talents)
            if (t is AuraFarming a) return 1f + Mathf.Max(0f, a.rewardBonus) * (fighter.IsTeam ? Mathf.Clamp01(a.teamShare) : 1f);
        return 1f;
    }

    public override void OnBattleStart(CardRuntime self, CardRuntime enemy)
    {
        var engine = BattleLog.Current;
        if (engine == null || !engine.CampaignFloor || enemy == null || !enemy.IsAlive) return;
        if (BattleRandom.Value >= instantWinChance) return;
        BattleLog.Passive(self, $"<color=#FFD54F>[Aura Farming] {self.DisplayName}'s aura is too strong: {enemy.DisplayName} gives up!</color>");
        int rest = enemy.health;
        enemy.health = 0;
        BattleLog.Damaged(enemy, rest, DamageKind.True);
    }
}
