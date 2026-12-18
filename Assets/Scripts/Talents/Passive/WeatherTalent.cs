using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Weather talents (Dec 2026): while the card is in battle, every round both sides take true damage: 3% of max HP (3v3: 1%
/// of each card's own max HP) + 2% for each Weather Forecast stack (1 stack per weather card in the battle, either side).
/// Cards of the weather's element are immune; cards of the element it beats take double. The weather card becomes that
/// element for good (Prism Shift can't change it) and element weaknesses can't hurt it. Several weathers all hit.
/// </summary>
public abstract class WeatherTalent : PassiveTalent
{
    [Tooltip("1v1: true damage every round, in % of max HP (0.03 = 3%). Shared by every weather talent.")]
    [SeriesShared] public float damage1v1 = 0.03f;
    [Tooltip("3v3: true damage every round, in % of each card's own max HP (0.01 = 1%). Shared by every weather talent.")]
    [SeriesShared] public float damagePerCard3v3 = 0.01f;
    [Tooltip("Extra damage per Weather Forecast stack (1 stack per weather card in the battle) (0.02 = +2%). Shared by every weather talent.")]
    [SeriesShared] public float perStack = 0.02f;
    [Tooltip("Damage multiplier for cards of the element the weather beats (1.5 = +50%; was x2 until 15 Dec 2026). Shared by every weather talent.")]
    [SeriesShared] public float victimMultiplier = 1.5f;

    public override TalentSeries Series => TalentSeries.WeatherForecast;

    /// <summary>The weather's element: immune, and the weather card turns into it.</summary>
    public abstract CardElement WeatherElement { get; }

    /// <summary>The element that takes double: the one the weather's element beats.</summary>
    public CardElement Victim => ElementSystem.Beats(WeatherElement) ?? WeatherElement;

    public override string DefaultDescription
    {
        get
        {
            string e = ElementSystem.DisplayName(WeatherElement), v = ElementSystem.DisplayName(Victim);
            return $"Every round both sides take true damage equal to {P(damage1v1)} of max HP (3v3: {P(damagePerCard3v3)} of each card's), " +
                   $"+{P(perStack)} for each Weather Forecast stack. {e} cards are immune and {v} cards take {P(Mathf.Max(0f, victimMultiplier - 1f))} more. " +
                   $"THIS CARD always counts as {e}, and element weaknesses can't hurt it.";
        }
    }

    public override void OnBattleStart(CardRuntime self, CardRuntime enemy)
    {
        var m = self.Holder(this);
        if (m != null) { m.element = WeatherElement; m.elementLocked = true; m.ignoreWeakness = true; }
        else { self.element = WeatherElement; self.elementLocked = true; self.ignoreWeakness = true; }
        BattleLog.Passive(self, $"<color=#90CAF9>[{DisplayName}] {(m != null ? m.name : self.DisplayName)} calls the weather: {ElementSystem.DisplayName(WeatherElement)} cards are safe, {ElementSystem.DisplayName(Victim)} cards suffer</color>");
    }

    /// <summary>Weather Forecast stacks: every card in the battle that has a weather talent.</summary>
    public static int Stacks(BattleEngine engine)
    {
        int n = 0;
        foreach (var side in new[] { engine.Player, engine.Enemy })
        {
            var counted = new HashSet<TeamMember>();
            if (side.IsTeam)
                foreach (var m in side.members)
                    foreach (var t in m.talents)
                        if (t is WeatherTalent) { counted.Add(m); n++; break; }
            bool single = false;
            foreach (var t in side.talents)
            {
                if (!(t is WeatherTalent)) continue;
                var owner = side.OwnerOf(t);
                if (side.IsTeam) { if (owner == null || !counted.Contains(owner)) { n++; if (owner != null) counted.Add(owner); } }
                else if (!single) { single = true; n++; } // 1v1: the card counts once
            }
        }
        return n;
    }

    /// <summary>Called by the engine at the start of every round: every weather in the battle hits both sides.</summary>
    public static void TickRound(BattleEngine engine)
    {
        if (engine == null) return;
        var weathers = new List<WeatherTalent>();
        foreach (var side in new[] { engine.Player, engine.Enemy })
            foreach (var t in side.talents) if (t is WeatherTalent w) weathers.Add(w);
        if (weathers.Count == 0) return;
        int stacks = Stacks(engine);
        foreach (var w in weathers)
        {
            // the weather's element flashes in the middle of the screen (BattleScreen / TeamBattleScreen, tag "weather")
            var flash = engine.Emit(BattleEventType.Info, null, null);
            flash.tag = "weather";
            flash.amount = (int)w.WeatherElement;
            flash.text = $"<color=#90CAF9>[{w.DisplayName}] {ElementSystem.DisplayName(w.WeatherElement)} weather!</color>";
            // saved battle logs name this weather as the source of its hits (nothing changes in battle)
            BattleLog.From(w, () =>
            {
                foreach (var c in new[] { engine.Player, engine.Enemy })
                {
                    if (!c.IsAlive) continue;
                    int dmg = w.DamageTo(c, stacks);
                    if (dmg <= 0) continue;
                    BattleLog.Status(c, $"<color=#90CAF9>[{w.DisplayName}] The weather hits {c.DisplayName} ({stacks} forecast stack{(stacks == 1 ? "" : "s")})</color>");
                    c.TakeWeatherDamage(dmg);
                }
            });
        }
    }

    float Factor(CardElement e, bool ignoreWeakness)
    {
        if (e == WeatherElement) return 0f;
        if (e == Victim && !ignoreWeakness) return Mathf.Max(0f, victimMultiplier);
        return 1f;
    }

    /// <summary>This weather's damage to one side this round.</summary>
    public int DamageTo(CardRuntime c, int stacks)
    {
        float extra = Mathf.Max(0, stacks) * perStack;
        if (!c.IsTeam) return Mathf.RoundToInt(c.maxHealth * (damage1v1 + extra) * Factor(c.Element, c.ignoreWeakness));
        float sum = 0f, grow = c.baseMaxHealth > 0 ? c.maxHealth / (float)c.baseMaxHealth : 1f; // max HP changes count for every card
        foreach (var m in c.members) sum += m.hp * grow * (damagePerCard3v3 + extra) * Factor(m.element, m.ignoreWeakness);
        return Mathf.RoundToInt(sum);
    }
}
