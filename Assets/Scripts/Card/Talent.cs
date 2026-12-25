using UnityEngine;

/// <summary>
/// Talent series (Dec 2026): talents that share one battle mechanic (the weather forecast, the moon, the chess board, the Song).
/// Every talent of a series starts its description with the series line, and the numbers marked [SeriesShared] are the same on
/// every talent of the series: editing one in the Inspector changes them all.
/// </summary>
public enum TalentSeries { None, WeatherForecast, LunarPhase, ChessPiece, SongAndChorus, YinYang, FourSymbols, SolarSystem, Alchemy, PokerHand } // append only (saved as numbers)

/// <summary>A number every talent of the series shares: changing it on one talent asset changes it on all of them (Inspector).</summary>
[System.AttributeUsage(System.AttributeTargets.Field)]
public class SeriesSharedAttribute : System.Attribute { }

/// <summary>Battle Log Analyzer (Dec 2026): a SMALLER number is better for the talent's owner (a cost, a miss chance, a
/// delay, a penalty on its own side...). Unmarked numbers count as "bigger is better". Saved in battle logs, so the
/// analyzer can tell a buff from a nerf. Mark new fields when you add them.</summary>
[System.AttributeUsage(System.AttributeTargets.Field)]
public class LowerIsBetterAttribute : System.Attribute { }

/// <summary>Battle Log Analyzer: neither direction is clearly better (a trade-off, like Rook's SPD cut for ATK and DEF).</summary>
[System.AttributeUsage(System.AttributeTargets.Field)]
public class TradeOffAttribute : System.Attribute { }

/// <summary>
/// Base class for every talent. Talents are ScriptableObjects shared by many cards,
/// so NEVER keep per-battle state in fields: use CardRuntime.Get/SetTalentState instead.
///
/// Every number a talent uses is a public field on its asset. The description is written from those
/// fields (<see cref="DefaultDescription"/>), so changing a number changes the text everywhere
/// (Library, Collection, battle, tooltips) and in the asset itself (autoDescription ON).
/// </summary>
public abstract class Talent : ScriptableObject
{
    [Tooltip("Name shown in the game. Empty = the default name.")]
    public string talentName;

    [Tooltip("ON (recommended): the description is written from this talent's numbers and changes whenever you edit one.\n" +
             "OFF: the text below is your own and does NOT follow the numbers.")]
    public bool autoDescription = true;

    [TextArea(3, 12)]
    [Tooltip("Auto description ON: filled in for you from the numbers (edits are overwritten). OFF: your own text.")]
    public string description;

    public virtual bool IsActive => false;

    /// <summary>Only from Talent rerolls (Aura Farming): never from packs, the first card, enemies or random draws (Gamble, simulators).</summary>
    public virtual bool RerollOnly => false;

    /// <summary>Can come from a random draw (packs, enemies, Gamble, simulators): every talent except the reroll-only ones.</summary>
    public static bool InRandomPools(Talent t) => t != null && !t.RerollOnly;

    /// <summary>Name used when the asset's talentName is empty (and by the setup tool when creating assets).</summary>
    public virtual string DefaultName => GetType().Name;

    /// <summary>Full description written from this talent's fields (without the mana cost line).</summary>
    public virtual string DefaultDescription => "";

    /// <summary>The series this talent belongs to (Dec 2026): its line opens the description.</summary>
    public virtual TalentSeries Series => TalentSeries.None;

    public static string SeriesName(TalentSeries s)
    {
        switch (s)
        {
            case TalentSeries.WeatherForecast: return "Weather Forecast";
            case TalentSeries.LunarPhase: return "Lunar Phase";
            case TalentSeries.ChessPiece: return "Chess Piece";
            case TalentSeries.SongAndChorus: return "Song & Chorus";
            case TalentSeries.YinYang: return "Yin & Yang";
            case TalentSeries.FourSymbols: return "Four Symbols";
            case TalentSeries.SolarSystem: return "Solar System";
            case TalentSeries.Alchemy: return "Alchemy";
            case TalentSeries.PokerHand: return "Poker Hand";
            default: return "";
        }
    }

    /// <summary>Colour of a series name in descriptions (bold, hoverable: <see cref="SeriesTag"/>).</summary>
    public static string SeriesColor(TalentSeries s)
    {
        switch (s)
        {
            case TalentSeries.WeatherForecast: return "4FC3F7";
            case TalentSeries.LunarPhase: return "B39DDB";
            case TalentSeries.ChessPiece: return "FFD54F";
            case TalentSeries.SongAndChorus: return "F48FB1";
            case TalentSeries.YinYang: return "E0E0E0";
            case TalentSeries.FourSymbols: return "80E27E";
            case TalentSeries.SolarSystem: return "FFA726";
            case TalentSeries.Alchemy: return "4DD0A8";
            case TalentSeries.PokerHand: return "EF5350";
            default: return "FFFFFF";
        }
    }

    /// <summary>The series name as it appears in a description: bold and coloured. Hovering it in the game shows the series'
    /// full rules (SeriesLinkHover finds this exact markup).</summary>
    public static string SeriesTag(TalentSeries s) =>
        s == TalentSeries.None ? "" :
        s == TalentSeries.YinYang ? $"<b><color=#{YinColor}>YIN</color> <color=#{SeriesColor(s)}>&</color> <color=#{YangColor}>YANG</color></b>" :
        $"<b><color=#{SeriesColor(s)}>{SeriesName(s).ToUpperInvariant()}</color></b>";

    // ---- Yin & Yang (Dec 2026): the two words are highlighted everywhere they appear
    public const string YinColor = "9A9AB8", YangColor = "FFF8E1";
    /// <summary>"YIN", bold and dark silver (descriptions, logs, the meter).</summary>
    public static string YinWord => $"<b><color=#{YinColor}>YIN</color></b>";
    /// <summary>"YANG", bold and warm white.</summary>
    public static string YangWord => $"<b><color=#{YangColor}>YANG</color></b>";

    // ---- keywords (Dec 2026): underlined, hoverable words whose hover explains a hidden rule (SeriesLinkHover)
    public const string KeywordColor = "FFB74E";
    /// <summary>Every hoverable keyword.</summary>
    public static readonly string[] Keywords = { "Combo Mark" };
    /// <summary>A keyword as it appears in a description: coloured, and underlined + hoverable in the game.</summary>
    public static string KeywordTag(string word) => $"<color=#{KeywordColor}>{word}</color>";
    /// <summary>The hover text of a keyword (the rule it hides).</summary>
    public static string KeywordInfo(string word)
    {
        switch (word)
        {
            case "Combo Mark": return Combo.KeywordText();
            default: return word;
        }
    }

    /// <summary>True if the text has anything hoverable: a series name or a keyword.</summary>
    public static bool HasLink(string text)
    {
        if (string.IsNullOrEmpty(text)) return false;
        if (HasSeriesLink(text, out _)) return true;
        if (text.IndexOf("<color=#" + KeywordColor, System.StringComparison.Ordinal) < 0) return false;
        foreach (var k in Keywords) if (text.IndexOf(KeywordTag(k), System.StringComparison.Ordinal) >= 0) return true;
        return false;
    }

    /// <summary>The first line of every description of a series (the full rules are in the hover and the Library's SERIES page).</summary>
    public static string SeriesLine(TalentSeries s) => s == TalentSeries.None ? "" : $"THIS CARD is in {SeriesTag(s)} series.";

    /// <summary>True if the text has a series name that can be hovered; series = the first one.</summary>
    public static bool HasSeriesLink(string text, out TalentSeries series)
    {
        series = TalentSeries.None;
        if (string.IsNullOrEmpty(text) || text.IndexOf("<b><color=#", System.StringComparison.Ordinal) < 0) return false;
        foreach (TalentSeries s in System.Enum.GetValues(typeof(TalentSeries)))
            if (s != TalentSeries.None && text.IndexOf(SeriesTag(s), System.StringComparison.Ordinal) >= 0) { series = s; return true; }
        return false;
    }

    static readonly System.Text.RegularExpressions.Regex RichTag =
        new System.Text.RegularExpressions.Regex(@"</?(b|i)>|<size=[^>]*>|</size>|<color=[^>]*>|</color>|<material=[^>]*>|</material>|<quad[^>]*>");

    /// <summary>Text without rich-text tags (what a Text shows).</summary>
    public static string PlainText(string s) => string.IsNullOrEmpty(s) ? "" : RichTag.Replace(s, "");

    /// <summary>The description without the series line (the Library's SERIES page lists the talents under their series).</summary>
    public string DescriptionWithoutSeries
    {
        get
        {
            string d = Description ?? "";
            string head = SeriesLine(Series);
            return head.Length > 0 && d.StartsWith(head) ? d.Substring(head.Length).TrimStart() : d;
        }
    }

    /// <summary>
    /// The automatic description as the Library shows it: base numbers, and after each number that grows with
    /// rarity its God value, as "18% (Max 22%)". Actives whose cost isn't the usual full bar end with it (ShowManaCost).
    /// Scope words (Dec 2026): THIS CARD / YOU = the talent's own card, ALLIES / YOUR TEAM = the whole team (1v1: the card).
    /// This is the text stored in the asset.
    /// </summary>
    public string GeneratedDescription => ComposeIn(NumMode.WithMax, 1f);

    /// <summary>The automatic description with the base numbers only (Common rarity, no "Max").</summary>
    public string BaseDescription => ComposeIn(NumMode.Base, 1f);

    /// <summary>Library text: the automatic description with "(Max ...)", or the custom text when autoDescription is off.</summary>
    public string Description => autoDescription || string.IsNullOrEmpty(description) ? GeneratedDescription : description;

    /// <summary>A card's own text: every number that grows with rarity at that talent power (what it really does in battle).</summary>
    public string DescriptionFor(float talentPower) =>
        autoDescription || string.IsNullOrEmpty(description) ? ComposeIn(NumMode.AtPower, Mathf.Max(0.1f, talentPower)) : description;

    /// <summary>In battle: the card's own text, showing only the 1v1 or the 3v3 part of talents that work differently (Harmony, King...).</summary>
    public string DescriptionFor(float talentPower, bool team) =>
        autoDescription || string.IsNullOrEmpty(description) ? ComposeIn(NumMode.AtPower, Mathf.Max(0.1f, talentPower), team ? DescMode.Team : DescMode.Solo) : description;

    /// <summary>A card's own text at its rarity (see <see cref="DescriptionFor(float)"/>).</summary>
    public string DescriptionFor(CardRarity rarity) => DescriptionFor(GameRules.TalentPower(GameRules.Tier(rarity)));

    /// <summary>True when the stored text matches the numbers (always true while autoDescription is on and saved).</summary>
    public bool DescriptionInSync => autoDescription && description == GeneratedDescription;

    string Compose()
    {
        string d = DefaultDescription ?? "";
        string head = SeriesLine(Series);
        if (head.Length > 0) d = head + (d.Length > 0 ? " " + d : "");
        // Dec 2026: the mana cost is only written where it differs from the usual full bar (Soul Swap, Jackpot, Damaged Shield)
        if (this is ActiveTalent a && a.ShowManaCost) d += (d.Length > 0 ? " " : "") + a.ManaCostText;
        return d;
    }

    // ---- numbers that grow with rarity, written by the helpers below
    enum NumMode { Base, WithMax, AtPower }
    static NumMode numMode = NumMode.WithMax;
    static float numPower = 1f;

    /// <summary>Which battle the text is for: Both (Library, Collection), Solo (a 1v1 battle) or Team (a 3v3 battle).</summary>
    protected enum DescMode { Both, Solo, Team }
    static DescMode descMode = DescMode.Both;

    string ComposeIn(NumMode mode, float power, DescMode dm = DescMode.Both)
    {
        var m = numMode;
        var p = numPower;
        var d = descMode;
        numMode = mode;
        numPower = power;
        descMode = dm;
        try { return Compose(); }
        finally { numMode = m; numPower = p; descMode = d; }
    }

    /// <summary>A talent that works differently in 3v3 and 1v1: the Library shows "3v3: ... 1v1: ...", a battle only its own part.</summary>
    protected static string ByMode(string team, string solo)
    {
        switch (descMode)
        {
            case DescMode.Team: return team;
            case DescMode.Solo: return solo;
            default: return $"3v3: {team} 1v1: {solo}";
        }
    }

    static string ScaledText(float v, System.Func<float, string> fmt, bool round, float cap)
    {
        float At(float power)
        {
            float x = Mathf.Min(cap, v * power);
            return round ? Mathf.RoundToInt(x) : x;
        }
        switch (numMode)
        {
            case NumMode.AtPower: return fmt(At(numPower));
            case NumMode.WithMax:
                string b = fmt(v), m = fmt(At(GameRules.TalentPower(GameRules.MaxTier)));
                return b == m ? b : $"{b} (Max {m})";
            default: return fmt(v);
        }
    }

    public string DisplayName => string.IsNullOrEmpty(talentName) ? DefaultName : talentName;

    /// <summary>Keeps the stored description in step with the numbers (editor: runs after every Inspector change).</summary>
    protected virtual void OnValidate()
    {
        if (autoDescription)
        {
            string g = GeneratedDescription;
            if (description != g) description = g;
        }
    }

    /// <summary>Writes the generated text into the asset. Returns true if it changed.</summary>
    public bool SyncDescription()
    {
        if (!autoDescription) return false;
        string g = GeneratedDescription;
        if (description == g) return false;
        description = g;
        return true;
    }

    /// <summary>Rarity scaling of this talent for its owner: 1.0 (Common) to 1.2 (God). Every number a talent uses goes through it.</summary>
    protected static float Power(CardRuntime self) => self != null ? Mathf.Max(0.1f, self.talentPower) : 1f;
    protected static int Scaled(int value, CardRuntime self) => Mathf.RoundToInt(value * Power(self));
    protected static float Scaled(float value, CardRuntime self) => value * Power(self);

    // ---- description helpers
    /// <summary>0.15 -> "15%", 0.075 -> "7.5%".</summary>
    protected static string P(float fraction) => $"{fraction * 100f:0.##}%";
    /// <summary>"1 turn" / "3 turns".</summary>
    protected static string N(int n, string word) => n == 1 ? $"1 {word}" : $"{n} {word}s";

    // Numbers that GROW WITH RARITY go through these, so the Library shows "18% (Max 22%)" and a card shows
    // its own value. Use the one that matches how the code scales the number (Scaled(int) rounds, Scaled(float) doesn't).
    /// <summary>Whole-number % from Scaled(int): "18%" / "18% (Max 22%)".</summary>
    protected static string Pct(int v) => ScaledText(v, x => $"{x:0.##}%", true, float.MaxValue);
    /// <summary>Fraction shown as % from Scaled(float): 0.15 -> "15%" / "15% (Max 18%)". cap = the code's upper limit.</summary>
    protected static string PctF(float fraction, float cap = float.MaxValue) => ScaledText(fraction, x => $"{x * 100f:0.##}%", false, cap);
    /// <summary>Plain whole number from Scaled(int): "17" / "17 (Max 20)".</summary>
    protected static string Num(int v) => ScaledText(v, x => $"{x:0.##}", true, float.MaxValue);
    /// <summary>A scaled float rounded to a whole number: "60" / "60 (Max 72)".</summary>
    protected static string NumR(float v) => ScaledText(v, x => $"{x:0}", true, float.MaxValue);
    /// <summary>A scaled float: "3" / "3 (Max 3.6)".</summary>
    protected static string Dec(float v) => ScaledText(v, x => $"{x:0.##}", false, float.MaxValue);
    /// <summary>A scaled multiplier: "2x" / "2x (Max 2.4x)".</summary>
    protected static string Mul(float v) => ScaledText(v, x => $"{x:0.##}x", false, float.MaxValue);
    /// <summary>Turns from Scaled(int): "3 turns" / "3 turns (Max 4 turns)".</summary>
    protected static string TurnsS(int v) => ScaledText(v, x => Mathf.RoundToInt(x) == 1 ? "1 turn" : $"{x:0} turns", true, float.MaxValue);

    // Called when battle starts
    public virtual void OnBattleStart(CardRuntime self, CardRuntime enemy) { }

    /// <summary>The card got this talent during the battle from another talent (copied by Mimic, drawn by Gamble...).</summary>
    public virtual void OnLearnedInBattle(CardRuntime self, CardRuntime enemy) { }

    // Called before attack
    public virtual void OnBeforeAttack(CardRuntime self, CardRuntime enemy) { }

    // Called after attack
    public virtual void OnAfterAttack(CardRuntime self, CardRuntime enemy) { }

    // Called when taking damage from a normal attack
    public virtual void OnTakeDamage(CardRuntime self, ref int damage) { }

    // Called every turn (after status effects, before acting)
    public virtual void OnTurnStart(CardRuntime self, CardRuntime enemy) { }

    /// <summary>After every normal attack in the battle, by either fighter.</summary>
    public virtual void OnAnyAttack(CardRuntime self, CardRuntime enemy, CardRuntime attacker) { }

    /// <summary>After the enemy casts an active talent.</summary>
    public virtual void OnEnemySkill(CardRuntime self, CardRuntime enemy) { }

    /// <summary>This card evaded a normal attack.</summary>
    public virtual void OnEvade(CardRuntime self, CardRuntime attacker) { }

    /// <summary>This card's normal attack was evaded or missed.</summary>
    public virtual void OnAttackMissed(CardRuntime self, CardRuntime enemy) { }

    /// <summary>A normal attack hit this card (after the damage was taken).</summary>
    public virtual void OnHitTaken(CardRuntime self, CardRuntime attacker, int damage, bool crit) { }

    /// <summary>This card (3v3: any card of its team) just cast an active talent (not a Spell Echo copy).</summary>
    public virtual void OnOwnSkill(CardRuntime self, CardRuntime enemy, ActiveTalent skill) { }

    /// <summary>The enemy skipped a turn (Stun, Freeze, Sleep), missed, or had an attack evaded.</summary>
    public virtual void OnEnemyWhiff(CardRuntime self, CardRuntime enemy) { }

    /// <summary>Lunar Phase (Dec 2026): the moon just moved to a new phase (called for every talent of both sides).</summary>
    public virtual void OnMoonPhase(CardRuntime self, CardRuntime enemy, MoonPhase phase) { }

    /// <summary>Category shown in the Library filter.</summary>
    public TalentCategory Category => TalentCatalog.CategoryOf(this);
}

public abstract class PassiveTalent : Talent
{
    public override bool IsActive => false;
}

public abstract class ActiveTalent : Talent
{
    public override bool IsActive => true;

    [Tooltip("Mana cost. 1v1: the talent fires when the mana bar is full, so the real cost is max(manaCost, max Mana). 3v3: the team pays exactly this from its shared pool.")]
    [LowerIsBetter] public int manaCost = 100;

    /// <summary>Anigame rule: an active talent fires when the card's mana bar is full.</summary>
    public virtual int GetManaCost(CardRuntime self) => Mathf.Max(manaCost, self.maxMana);

    public abstract void Activate(CardRuntime self, CardRuntime enemy);

    /// <summary>Mana this talent says it costs. 3v3 teams pay exactly this from the shared pool.</summary>
    public virtual int BaseCost => manaCost;

    /// <summary>Mana a 3v3 team pays for it from the shared pool (Damaged Shield costs less with a small barrier).</summary>
    public virtual int TeamCost(CardRuntime team) => BaseCost;

    /// <summary>Write the mana cost in the description (only for actives whose cost isn't the usual full bar).</summary>
    public virtual bool ShowManaCost => false;

    /// <summary>The mana cost line of the description.</summary>
    public virtual string ManaCostText => $"Mana cost: {BaseCost}.";

    /// <summary>Extra condition to cast (checked before mana is spent). Default: always.</summary>
    public virtual bool CanActivate(CardRuntime self, CardRuntime enemy) => true;
}
