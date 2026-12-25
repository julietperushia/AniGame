using UnityEngine;

/// <summary>Adaptation (Dec 2026): ALLIES take less damage from every element that has hit them (stacks per element).</summary>
[CreateAssetMenu(menuName = "Talents/Passive/Adaptation")]
public class Adaptation : PassiveTalent
{
    [Tooltip("Less damage from an element per stack of it (0.08 = 8%).")]
    public float perStack = 0.08f;
    [Tooltip("Most stacks per element.")]
    [BalancerFixed] public int maxStacks = 5;
    [Tooltip("Chance that a normal attack of ALLIES adds a stack of a random element (0.3 = 30%).")]
    public float randomChance = 0.3f;

    public override string DefaultName => "Adaptation";
    public override string DefaultDescription =>
        $"Each hit on ALLIES gives a stack of the attacker's element (max {maxStacks} per element): ALLIES take {PctF(perStack)} less damage from that element per stack. " +
        $"Each normal attack of ALLIES has a {PctF(randomChance)} chance to add a stack of a random element.";

    static readonly CardElement[] All = (CardElement[])System.Enum.GetValues(typeof(CardElement));

    public override void OnBattleStart(CardRuntime self, CardRuntime enemy)
    {
        self.adaptPer = Mathf.Max(self.adaptPer, Scaled(perStack, self));
        self.adaptMax = Mathf.Max(self.adaptMax, Mathf.Max(1, maxStacks));
        self.adaptChance = Mathf.Max(self.adaptChance, Scaled(randomChance, self));
        if (self.adaptStacks == null) self.adaptStacks = new int[All.Length + 1];
    }

    /// <summary>A stack of an element (up to the max).</summary>
    public static void AddStack(CardRuntime card, CardElement element, string why)
    {
        if (card == null || card.adaptPer <= 0f || !card.IsAlive) return;
        if (card.adaptStacks == null) card.adaptStacks = new int[All.Length + 1];
        int i = (int)element;
        if (i < 0 || i >= card.adaptStacks.Length || card.adaptStacks[i] >= card.adaptMax) return;
        card.adaptStacks[i]++;
        BattleLog.Status(card, $"<color=#4DB6AC>[Adaptation] {why}: {element} x{card.adaptStacks[i]} (-{card.adaptPer * card.adaptStacks[i] * 100f:0.#}% damage from {element})</color>");
    }

    /// <summary>A normal attack of the card's side: a chance for a random element stack.</summary>
    public static void OnAttack(CardRuntime attacker)
    {
        if (attacker == null || attacker.adaptChance <= 0f || !attacker.IsAlive) return;
        if (BattleRandom.Value >= Mathf.Clamp01(attacker.adaptChance)) return;
        AddStack(attacker, All[BattleRandom.Range(0, All.Length)], "ALLIES attack");
    }

    /// <summary>The element with the most stacks (the battle chip), or -1.</summary>
    public static int Strongest(CardRuntime card, out int stacks)
    {
        stacks = 0;
        int best = -1;
        if (card == null || card.adaptStacks == null) return -1;
        for (int i = 0; i < card.adaptStacks.Length; i++) if (card.adaptStacks[i] > stacks) { stacks = card.adaptStacks[i]; best = i; }
        return best;
    }
}
