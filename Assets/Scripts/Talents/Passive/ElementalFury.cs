using UnityEngine;

/// <summary>
/// Elemental Fury (Dec 2026): THIS CARD's hits that have element advantage (any, so 3v3's averaged advantage and
/// Non-Neutral's small one count) add an effect of THIS CARD's element. 3v3 (user change, 25 Dec 2026): ALLIES' hits with
/// advantage add the effect of their own element at 50% strength. When the same lasting effect is already on the enemy
/// (Burn, the healing cut, Blind), the stronger one counts and the weaker keeps working until a stronger one comes.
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
    [Tooltip("3v3: ALLIES' hits with element advantage add their element's effect at this strength (0.5 = 50%).")]
    public float allyStrength = 0.5f;

    public override string DefaultName => "Elemental Fury";
    public override string DefaultDescription =>
        "THIS CARD's hits with element advantage add an effect of its element. " +
        $"Fire: Burn of {PctF(burnPercent)} max HP. Water: the enemy's healing -{P(healCut)} for {N(healCutTurns, "turn")}. Tree: ALLIES heal {PctF(treeHeal)} of max HP. " +
        $"Lightning: {Pct(stunChance)} chance to stun. Rock: the enemy loses {PctF(defBreak)} of its base DEF for good. Light / Dark: Blind for {N(blindTurns, "turn")}. " +
        $"Neutral / Non-Neutral: a random stat of THIS CARD +{PctF(statGain)}. " +
        $"In 3v3, ALLIES' hits with element advantage add the effect of their own element at {P(allyStrength)} strength; when the same effect is already on, " +
        "the stronger one counts (the weaker keeps working until a stronger one comes).";

    /// <summary>THIS CARD's own attack: the full effect.</summary>
    public override void OnAfterAttack(CardRuntime self, CardRuntime enemy) => Fury(self, enemy, 1f);

    /// <summary>3v3: a teammate's attack (THIS CARD's own goes through OnAfterAttack): the effect at the ally strength.</summary>
    public override void OnAnyAttack(CardRuntime self, CardRuntime enemy, CardRuntime attacker)
    {
        if (attacker != self || !self.IsTeam || self.currentMember == null) return;
        var owner = self.OwnerOf(this);
        if (owner == null || self.currentMember == owner) return;
        Fury(self, enemy, Mathf.Clamp01(allyStrength));
    }

    void Fury(CardRuntime self, CardRuntime enemy, float strength)
    {
        if (self == null || enemy == null || !self.IsAlive || !enemy.IsAlive || !self.lastAttackLanded || strength <= 0f) return;
        if (DamageCalculator.ElementMul(self, enemy) <= 1.01f) return;
        string who = strength < 1f ? $" ({self.ActorName}, {strength * 100f:0}%)" : "";
        switch (self.Element)
        {
            case CardElement.Fire: // Burn keeps the stronger % while it burns (StatusEffects.ApplyBurn)
                StatusEffects.ApplyBurn(enemy, 1, Scaled(burnPercent, self) * strength, 5, 0.8f, 12, 7);
                break;
            case CardElement.Water: // the healing cut keeps the stronger one while it lasts (ApplyWound)
                StatusEffects.ApplyWound(enemy, Mathf.Max(1, healCutTurns), healCut * strength);
                break;
            case CardElement.Tree:
                BattleLog.Passive(self, $"<color=#81C784>[Elemental Fury] {self.ActorName} draws life from the hit{who}</color>");
                self.Heal(Mathf.Max(1, Mathf.RoundToInt(self.maxHealth * Scaled(treeHeal, self) * strength)));
                break;
            case CardElement.Lightning:
                if (BattleRandom.Chance(Scaled(stunChance, self) * strength)) StatusEffects.ApplyStun(enemy, 0);
                break;
            case CardElement.Rock:
            {
                int loss = Mathf.Max(1, Mathf.RoundToInt(enemy.baseDefense * Scaled(defBreak, self) * strength));
                enemy.defense -= loss;
                BattleLog.Passive(self, $"<color=#BCAAA4>[Elemental Fury] The rock cracks {enemy.DisplayName}'s guard: -{loss} DEF{who}</color>");
                break;
            }
            case CardElement.Light:
            case CardElement.Dark: // Blind keeps the stronger miss chance while it lasts (ApplyBlind)
                StatusEffects.ApplyBlind(enemy, Mathf.Max(1, blindTurns), Mathf.Max(1, Mathf.RoundToInt(50 * strength)));
                break;
            default:
                BattleLog.Passive(self, $"<color=#E0E0E0>[Elemental Fury] {self.ActorName} grows stronger{who}: {CoinStats.Change(self, BattleRandom.Range(0, 4), Scaled(statGain, self) * strength, +1, this)}</color>");
                break;
        }
    }
}
