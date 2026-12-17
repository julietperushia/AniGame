namespace BattleLogAnalyzer.Services;

/// <summary>The game's element chart (Assets/Scripts/Battle/ElementSystem.cs): Fire > Tree > Rock > Lightning > Water > Fire,
/// Light and Dark beat each other, Non-Neutral and Neutral are special.</summary>
public static class ElementChart
{
    public const double Advantage = 1.25, Disadvantage = 0.75, SameElement = 0.875, NonNeutralBonus = 1.125, Neutral = 1.0;

    public static readonly string[] All = { "Fire", "Tree", "Rock", "Lightning", "Water", "Dark", "Light", "Non-Neutral", "Neutral" };
    static readonly string[] Cycle = { "Fire", "Tree", "Rock", "Lightning", "Water" };

    public static string Clean(string? e)
    {
        if (string.IsNullOrWhiteSpace(e)) return "Neutral";
        string n = e.Replace(" ", "").Replace("-", "").ToLowerInvariant();
        if (n == "nonneutral") return "Non-Neutral";
        return All.FirstOrDefault(a => a.Replace("-", "").ToLowerInvariant() == n) ?? "Neutral";
    }

    public static double Multiplier(string attacker, string defender)
    {
        string a = Clean(attacker), d = Clean(defender);
        if (a == "Non-Neutral") return d is "Neutral" or "Non-Neutral" ? SameElement : NonNeutralBonus;
        if (a == "Neutral") return d == "Non-Neutral" ? Advantage : Neutral;
        if (d is "Non-Neutral" or "Neutral") return Neutral;
        if (a == d) return SameElement;
        if ((a == "Dark" && d == "Light") || (a == "Light" && d == "Dark")) return Advantage;
        int ai = Array.IndexOf(Cycle, a), di = Array.IndexOf(Cycle, d);
        if (ai >= 0 && di >= 0)
        {
            if ((ai + 1) % Cycle.Length == di) return Advantage;
            if ((di + 1) % Cycle.Length == ai) return Disadvantage;
        }
        return Neutral;
    }

    /// <summary>Average multiplier of one element attacking every element of a side (3v3: all three cards).</summary>
    public static double Against(string attacker, IReadOnlyCollection<string> defenders) =>
        defenders.Count == 0 ? 1 : defenders.Average(d => Multiplier(attacker, d));

    public static string Word(double m) =>
        m > 1.2 ? "super effective" : m > 1.01 ? "slightly effective" : m < 0.8 ? "not very effective" : m < 0.99 ? "a little weak" : "neutral";
}
