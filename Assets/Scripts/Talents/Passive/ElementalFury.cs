using UnityEngine;

/// <summary>
/// Elemental Fury (Dec 2026): THIS CARD's hits that have element advantage (any, so 3v3's averaged advantage and
/// Non-Neutral's small one count) add an effect of THIS CARD's element.
/// </summary>
[CreateAssetMenu(menuName = "Talents/Passive/ElementalFury")]
public class ElementalFury : PassiveTalent
{
    [Tooltip("Fire: Burn, in % of the enemy's max HP per stack (0.02 = 2%).")]
    public float burnPercent = 0.02f;
    [Tooltip("Water: healing the enemy receives is cut by this (0.8 = -80%)...")]
    public float healCut = 0.8f;
    [Tooltip("...for this many of its turns.")]
    [BalancerFixed] public int healCutTurns = 2;
    [Tooltip("Tree: heal, in % of max HP (0.02 = 2%).")]
    public float treeHeal = 0.02f;
    [Tooltip("Lightning: chance (%) to stun.")]
    public int stunChance = 20;
    [Tooltip("Rock: the enemy loses this part of its base DEF for good (0.03 = 3%).")]
    public float defBreak = 0.03f;
    [Tooltip("Light / Dark: turns of Blind (50% to miss).")]
    [BalancerFixed] public int blindTurns = 1;
    [Tooltip("Neutral / Non-Neutral: a random stat of THIS CARD rises by this part of its base (0.02 = 2%).")]
    public float statGain = 0.02f;

    public override string DefaultName => "Elemental Fury";
    public override string DefaultDescription =>
        "THIS CARD's hits with element advantage add an effect of its element. " +
        $"Fire: Burn of {PctF(burnPercent)} max HP. Water: the enemy's healing -{P(healCut)} for {N(healCutTurns, "turn")}. Tree: ALLIES heal {PctF(treeHeal)} of max HP. " +
        $"Lightning: {Pct(stunChance)} chance to stun. Rock: the enemy loses {PctF(defBreak)} of its base DEF for good. Light / Dark: Blind for {N(blindTurns, "turn")}. " +
        $"Neutral / Non-Neutral: a random stat of THIS CARD +{PctF(statGain)}.";

    public override void OnAfterAttack(CardRuntime self, CardRuntime enemy)
    {
        if (self == null || enemy == null || !self.IsAlive || !enemy.IsAlive || !self.lastAttackLanded) return;
        if (DamageCalculator.ElementMul(self, enemy) <= 1.01f) return;
        switch (self.Element)
        {
            case CardElement.Fire:
                StatusEffects.ApplyBurn(enemy, 1, Scaled(burnPercent, self), 5, 0.8f, 12, 7);
                break;
            case CardElement.Water:
                StatusEffects.ApplyWound(enemy, Mathf.Max(1, healCutTurns), healCut);
                break;
            case CardElement.Tree:
                BattleLog.Passive(self, $"<color=#81C784>[Elemental Fury] {self.ActorName} draws life from the hit</color>");
                self.Heal(Mathf.Max(1, Mathf.RoundToInt(self.maxHealth * Scaled(treeHeal, self))));
                break;
            case CardElement.Lightning:
                if (BattleRandom.Chance(Scaled(stunChance, self))) StatusEffects.ApplyStun(enemy, 0);
                break;
            case CardElement.Rock:
            {
                int loss = Mathf.Max(1, Mathf.RoundToInt(enemy.baseDefense * Scaled(defBreak, self)));
                enemy.defense -= loss;
                BattleLog.Passive(self, $"<color=#BCAAA4>[Elemental Fury] The rock cracks {enemy.DisplayName}'s guard: -{loss} DEF</color>");
                break;
            }
            case CardElement.Light:
            case CardElement.Dark:
                StatusEffects.ApplyBlind(enemy, Mathf.Max(1, blindTurns), 50);
                break;
            default:
                BattleLog.Passive(self, $"<color=#E0E0E0>[Elemental Fury] {self.ActorName} grows stronger: {CoinStats.Change(self, BattleRandom.Range(0, 4), Scaled(statGain, self), +1, this)}</color>");
                break;
        }
    }
}
