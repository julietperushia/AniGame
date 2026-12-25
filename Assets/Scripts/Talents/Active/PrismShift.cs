using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Prism Shift (Dec 2026 rework, permanent): picks the element that counters the enemy cards best (most advantage minus
/// disadvantage over every enemy card; a tie goes to an element the enemies have). One card changes per cast (user change,
/// 25 Dec 2026): THIS CARD first, then its allies one by one, then the enemy cards one by one (each into the element it
/// beats). Against only Light / Dark cards it takes the element of a weather in the battle, or a random one. Weather (and
/// other element-locked) cards keep their element. Then THIS CARD strikes.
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
        "For good, one card per cast: THIS CARD takes the element that counters the enemy cards best; once it has it, the next cast gives it to an ALLY, " +
        "and once every ALLY has it, an enemy card turns into the element it beats (one per cast). " +
        $"Then THIS CARD strikes for {PctF(atkPercent)} of YOUR ATK as elemental damage. Against only Light and Dark cards it takes a weather's element, " +
        "or a random one. Weather cards keep their element.";

    public override void Activate(CardRuntime self, CardRuntime enemy)
    {
        var holder = self.Holder(this);
        bool selfLocked = holder != null ? holder.elementLocked : self.elementLocked;
        // the element is chosen on the first cast and kept, so the cards changed one by one all get the same one
        int kept = self.GetTalentState("PrismShift.element", -1);
        var e = selfLocked ? self.Element : kept >= 0 ? (CardElement)kept : Pick(self, enemy);
        if (!selfLocked) self.SetTalentState("PrismShift.element", (int)e);
        var victim = ElementSystem.Beats(e) ?? e;

        // one card per cast: THIS CARD, then its allies, then the enemy cards
        string changed = ShiftOne(self, holder, e, enemy, victim, out bool enemyCard);
        BattleLog.Info($"<color=#E1BEE7>[Prism Shift] {self.ActorName} declares {ElementSystem.DisplayName(e)}" +
                       (changed != null ? $": {changed} turns {ElementSystem.DisplayName(enemyCard ? victim : e)}" : ": every card already has its element") + "</color>");

        int dmg = DamageCalculator.WithElement(DamageCalculator.FromStat(self.SumAttack, Scaled(atkPercent, self)), self, enemy);
        enemy.TakeDamage(dmg, DamageKind.Skill);
    }

    /// <summary>Changes the first card that still needs it: THIS CARD, then each ally, then each enemy card. Returns its name (null: none).</summary>
    public static string ShiftOne(CardRuntime self, TeamMember holder, CardElement e, CardRuntime enemy, CardElement victim, out bool enemyCard)
    {
        enemyCard = false;
        if (self.IsTeam)
        {
            var me = holder ?? self.currentMember;
            if (me != null && !me.elementLocked && me.element != e) { me.element = e; return me.name; }
            foreach (var m in self.members) if (m != me && !m.elementLocked && m.element != e) { m.element = e; return m.name; }
        }
        else if (!self.elementLocked && self.element != e) { self.element = e; return self.DisplayName; }
        enemyCard = true;
        if (enemy.IsTeam)
        {
            foreach (var m in enemy.members) if (!m.elementLocked && m.element != victim) { m.element = victim; return m.name; }
        }
        else if (!enemy.elementLocked && enemy.element != victim) { enemy.element = victim; return enemy.DisplayName; }
        return null;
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
