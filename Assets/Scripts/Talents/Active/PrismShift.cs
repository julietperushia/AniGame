using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Prism Shift (Dec 2026 rework, permanent): picks the element that counters the enemy cards best (most advantage minus
/// disadvantage over every enemy card; a tie goes to an element the enemies have). THIS CARD and its allies take it, and
/// every enemy card turns into the element it beats. Against only Light / Dark cards it takes the element of a weather in
/// the battle, or a random one. Weather cards keep their element. Then THIS CARD strikes.
/// </summary>
[CreateAssetMenu(menuName = "Talents/Active/PrismShift")]
public class PrismShift : ActiveTalent
{
    [Tooltip("Elemental skill damage, in % of your ATK (0.15 = 15%).")]
    public float atkPercent = 0.15f;

    static readonly CardElement[] Choices =
        { CardElement.Fire, CardElement.Tree, CardElement.Rock, CardElement.Lightning, CardElement.Water, CardElement.Light, CardElement.Dark };
    static readonly CardElement[] Cycle =
        { CardElement.Fire, CardElement.Tree, CardElement.Rock, CardElement.Lightning, CardElement.Water };

    public override string DefaultName => "Prism Shift";
    public override string DefaultDescription =>
        "For good: THIS CARD and ALLIES take the element that counters the enemy cards best, and every enemy card turns into the element it beats. " +
        $"Then THIS CARD strikes for {PctF(atkPercent)} of YOUR ATK as elemental damage. Against only Light and Dark cards it takes a weather's element, " +
        "or a random one. Weather cards keep their element.";

    public override void Activate(CardRuntime self, CardRuntime enemy)
    {
        var holder = self.Holder(this);
        bool selfLocked = holder != null ? holder.elementLocked : self.elementLocked;
        var e = selfLocked ? self.Element : Pick(self, enemy);
        var victim = ElementSystem.Beats(e) ?? e;

        // THIS CARD and its allies
        var changed = new List<string>();
        if (self.IsTeam)
        {
            foreach (var m in self.members) if (!m.elementLocked && m.element != e) { m.element = e; changed.Add(m.name); }
        }
        else if (!self.elementLocked && self.element != e) { self.element = e; changed.Add(self.DisplayName); }
        BattleLog.Info($"<color=#E1BEE7>[Prism Shift] {self.ActorName} declares {ElementSystem.DisplayName(e)}" +
                       (changed.Count > 0 ? $": {string.Join(", ", changed)} turn {ElementSystem.DisplayName(e)}" : "") + "</color>");

        // every enemy card turns into the element it beats
        var twisted = new List<string>();
        if (enemy.IsTeam)
        {
            foreach (var m in enemy.members) if (!m.elementLocked && m.element != victim) { m.element = victim; twisted.Add(m.name); }
        }
        else if (!enemy.elementLocked && enemy.element != victim) { enemy.element = victim; twisted.Add(enemy.DisplayName); }
        if (twisted.Count > 0) BattleLog.Info($"<color=#E1BEE7>[Prism Shift] {string.Join(", ", twisted)} turn {ElementSystem.DisplayName(victim)}</color>");

        int dmg = DamageCalculator.WithElement(DamageCalculator.FromStat(self.SumAttack, Scaled(atkPercent, self)), self, enemy);
        enemy.TakeDamage(dmg, DamageKind.Skill);
    }

    static List<CardElement> ElementsOf(CardRuntime c) =>
        c.IsTeam ? c.members.Select(m => m.element).ToList() : new List<CardElement> { c.element };

    /// <summary>The element that counters the enemy cards best.</summary>
    static CardElement Pick(CardRuntime self, CardRuntime enemy)
    {
        var foes = ElementsOf(enemy);
        if (foes.Count > 0 && foes.All(x => x == CardElement.Light || x == CardElement.Dark))
        {
            var weather = WeatherElement(self, enemy);
            if (weather.HasValue) return weather.Value;
            return Cycle[BattleRandom.Range(0, Cycle.Length)];
        }
        CardElement best = Choices[0];
        float bestScore = float.MinValue;
        bool bestPresent = false;
        foreach (var c in Choices)
        {
            float score = 0f;
            foreach (var f in foes) score += ElementSystem.GetElementMultiplier(c, f) - ElementSystem.GetElementMultiplier(f, c);
            bool present = foes.Contains(c);
            if (score > bestScore + 0.0001f || (Mathf.Abs(score - bestScore) <= 0.0001f && present && !bestPresent))
            {
                best = c; bestScore = score; bestPresent = present;
            }
        }
        return best;
    }

    /// <summary>The element of a weather in the battle (own side first), or null.</summary>
    static CardElement? WeatherElement(CardRuntime self, CardRuntime enemy)
    {
        foreach (var side in new[] { self, enemy })
            foreach (var t in side.talents)
                if (t is WeatherTalent w) return w.WeatherElement;
        return null;
    }
}
