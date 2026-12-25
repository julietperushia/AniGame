using System.Text.RegularExpressions;
using BattleLogAnalyzer.Models;

namespace BattleLogAnalyzer.Services;

/// <summary>
/// The AniGame game data AS IT IS NOW, read straight from the Unity project (no export step):
/// the talent assets (every number), their class, series and group, the GameBalance rules and the game version.
/// The analysis compares a battle's saved numbers with these to show what was nerfed or buffed since.
/// The project folder comes from appsettings.json (AniGame:ProjectPath, default "../..": this tool lives in
/// AniGame/Tools/BattleLogAnalyzer). Files are re-read when they change.
/// </summary>
public class GameDataService
{
    public string ProjectPath { get; }
    readonly object gate = new();
    DateTime loadedStamp = DateTime.MinValue;
    DateTime checkedAt = DateTime.MinValue;
    List<CurrentTalent> talents = new();
    Dictionary<string, string> balance = new();
    string? gameVersion, cloudProjectId;

    /// <summary>Old names of renamed talents (15 Dec 2026), like the game's CardDatabase.FindTalent.</summary>
    static readonly Dictionary<string, string> Renamed = new()
    {
        ["thief"] = "knight", ["sleep"] = "lullaby", ["dexteritydrive"] = "songofswiftness", ["soullink"] = "deathselegy",
    };

    public GameDataService(IConfiguration config, IWebHostEnvironment env)
    {
        string configured = config["AniGame:ProjectPath"] ?? "../..";
        ProjectPath = Path.GetFullPath(Path.IsPathRooted(configured) ? configured : Path.Combine(env.ContentRootPath, configured));
    }

    string TalentFolder => Path.Combine(ProjectPath, "Assets", "Scriptable Objects", "Talent");
    public bool Found => Directory.Exists(TalentFolder);

    public string StatusText() => Found ? $"{Talents.Count} talents, game {GameVersion ?? "?"}" : "talent assets not found: set AniGame:ProjectPath in appsettings.json";

    public IReadOnlyList<CurrentTalent> Talents { get { Refresh(); return talents; } }
    public IReadOnlyDictionary<string, string> Balance { get { Refresh(); return balance; } }
    public string? GameVersion { get { Refresh(); return gameVersion; } }
    /// <summary>The Unity Cloud project the game is linked to (ProjectSettings.asset cloudProjectId): the login broker's default.</summary>
    public string? CloudProjectId { get { Refresh(); return cloudProjectId; } }

    public static string Normalize(string? s) =>
        string.IsNullOrEmpty(s) ? "" : Regex.Replace(s.ToLowerInvariant(), @"[\s_\-'&]", "");

    public CurrentTalent? FindByClass(string? className) =>
        string.IsNullOrEmpty(className) ? null : Talents.FirstOrDefault(t => string.Equals(t.ClassName, className, StringComparison.OrdinalIgnoreCase));

    /// <summary>By display name or class name; old names of renamed talents work too.</summary>
    public CurrentTalent? FindByName(string? name)
    {
        string n = Normalize(name);
        if (n.Length == 0) return null;
        if (Renamed.TryGetValue(n, out var now)) n = now;
        return Talents.FirstOrDefault(t => Normalize(t.Name) == n || Normalize(t.ClassName) == n);
    }

    // ------------------------------------------------------------------ loading

    void Refresh()
    {
        lock (gate)
        {
            if ((DateTime.UtcNow - checkedAt).TotalSeconds < 3) return;
            checkedAt = DateTime.UtcNow;
            if (!Found) { talents = new(); balance = new(); return; }
            var stamp = LatestWrite();
            if (stamp == loadedStamp) return;
            Load();
            loadedStamp = stamp;
        }
    }

    DateTime LatestWrite()
    {
        DateTime latest = DateTime.MinValue;
        foreach (var f in Directory.EnumerateFiles(TalentFolder, "*.asset", SearchOption.AllDirectories))
        {
            var t = File.GetLastWriteTimeUtc(f);
            if (t > latest) latest = t;
        }
        var gb = Path.Combine(ProjectPath, "Assets", "Resources", "GameBalance.asset");
        if (File.Exists(gb) && File.GetLastWriteTimeUtc(gb) > latest) latest = File.GetLastWriteTimeUtc(gb);
        var code = Path.Combine(ProjectPath, "Assets", "Scripts", "Talents"); // series / [LowerIsBetter] marks
        if (Directory.Exists(code))
            foreach (var f in Directory.EnumerateFiles(code, "*.cs", SearchOption.AllDirectories))
                if (File.GetLastWriteTimeUtc(f) > latest) latest = File.GetLastWriteTimeUtc(f);
        return latest;
    }

    void Load()
    {
        var scripts = Path.Combine(ProjectPath, "Assets", "Scripts");
        // script GUID -> class name (the .cs.meta next to every talent class)
        var guidToClass = new Dictionary<string, string>();
        var seriesOf = new Dictionary<string, string>();
        var betterOf = new Dictionary<string, Dictionary<string, string>>(); // class -> field -> "lower" / "tradeoff"
        var talentScripts = Path.Combine(scripts, "Talents");
        if (Directory.Exists(talentScripts))
        {
            foreach (var meta in Directory.EnumerateFiles(talentScripts, "*.cs.meta", SearchOption.AllDirectories))
            {
                var m = Regex.Match(File.ReadAllText(meta), @"guid: (\w+)");
                if (m.Success) guidToClass[m.Groups[1].Value] = Path.GetFileName(meta)[..^8];
            }
            foreach (var cs in Directory.EnumerateFiles(talentScripts, "*.cs", SearchOption.AllDirectories))
            {
                string code = File.ReadAllText(cs), cls = Path.GetFileNameWithoutExtension(cs);
                var marks = Marks(code);
                if (marks.Count > 0) betterOf[cls] = marks;
                var s = Regex.Match(code, @"Series\s*=>\s*TalentSeries\.(\w+)");
                if (s.Success) seriesOf[cls] = SeriesName(s.Groups[1].Value);
                else if (Regex.IsMatch(code, @":\s*WeatherTalent\b")) seriesOf[cls] = "Weather Forecast";
            }
        }
        // fields marked on the base classes (Card/Talent.cs: ActiveTalent.manaCost)
        var baseFile = Path.Combine(scripts, "Card", "Talent.cs");
        var baseMarks = File.Exists(baseFile) ? Marks(File.ReadAllText(baseFile)) : new Dictionary<string, string>();
        baseMarks.TryAdd("manaCost", "lower"); // every active talent's cost, even without Talent.cs (online copy)

        // class -> library group (TalentCatalog.cs)
        var groupOf = new Dictionary<string, string>();
        var catalog = Path.Combine(scripts, "Card", "TalentCatalog.cs");
        if (File.Exists(catalog))
            foreach (Match m in Regex.Matches(File.ReadAllText(catalog), @"\{ ""(\w+)"", TalentCategory\.(\w+) \}"))
                groupOf[m.Groups[1].Value] = GroupName(m.Groups[2].Value);

        var list = new List<CurrentTalent>();
        foreach (var path in Directory.EnumerateFiles(TalentFolder, "*.asset", SearchOption.AllDirectories).OrderBy(p => p))
        {
            var fields = ReadAsset(path, out string? guid, out string? name, out string? description);
            string cls = guid != null && guidToClass.TryGetValue(guid, out var c) ? c : Path.GetFileNameWithoutExtension(path).Replace(" ", "");
            list.Add(new CurrentTalent
            {
                Name = string.IsNullOrEmpty(name) ? Path.GetFileNameWithoutExtension(path) : name,
                ClassName = cls,
                Active = path.Replace('\\', '/').Contains("/Active/"),
                Series = seriesOf.TryGetValue(cls, out var se) ? se : null,
                Group = groupOf.TryGetValue(cls, out var g) ? g : "Special",
                Description = description,
                Fields = fields,
                Better = fields.Keys.Select(f => (f, dir: betterOf.TryGetValue(cls, out var m) && m.TryGetValue(f, out var d) ? d : baseMarks.GetValueOrDefault(f)))
                                    .Where(x => x.dir != null).ToDictionary(x => x.f, x => x.dir!),
            });
        }
        talents = list;

        var gb = Path.Combine(ProjectPath, "Assets", "Resources", "GameBalance.asset");
        balance = File.Exists(gb) ? ReadAsset(gb, out _, out _, out _) : new();

        var ps = Path.Combine(ProjectPath, "ProjectSettings", "ProjectSettings.asset");
        if (File.Exists(ps))
        {
            string text = File.ReadAllText(ps);
            var m = Regex.Match(text, @"bundleVersion: (.+)");
            if (m.Success) gameVersion = m.Groups[1].Value.Trim();
            var c = Regex.Match(text, @"cloudProjectId: ([0-9a-fA-F-]{36})");
            if (c.Success) cloudProjectId = c.Groups[1].Value;
        }
    }

    /// <summary>The fields of a ScriptableObject .asset (Unity YAML): every "  name: value" line of the MonoBehaviour.</summary>
    static Dictionary<string, string> ReadAsset(string path, out string? scriptGuid, out string? talentName, out string? description)
    {
        scriptGuid = talentName = description = null;
        var fields = new Dictionary<string, string>();
        var lines = File.ReadAllLines(path);
        for (int i = 0; i < lines.Length; i++)
        {
            string l = lines[i];
            if (!l.StartsWith("  ") || l.StartsWith("   ")) continue; // top-level fields only (2 spaces)
            int colon = l.IndexOf(':');
            if (colon < 0) continue;
            string key = l.Substring(2, colon - 2).Trim(), value = l[(colon + 1)..].Trim();
            if (key == "m_Script") { var m = Regex.Match(value, @"guid: (\w+)"); if (m.Success) scriptGuid = m.Groups[1].Value; continue; }
            if (key.StartsWith("m_")) continue;
            if (key == "talentName") { talentName = value.Trim('\'', '"'); continue; }
            if (key == "autoDescription") continue;
            if (key == "description")
            {
                var sb = new System.Text.StringBuilder(value);
                while (i + 1 < lines.Length && lines[i + 1].StartsWith("    ")) sb.Append(' ').Append(lines[++i].Trim());
                description = Regex.Replace(sb.ToString().Trim().Trim('\'', '"').Replace("''", "'"), "<.*?>", "");
                continue;
            }
            if (value.Length == 0 || value.StartsWith("{") || value.StartsWith("[")) continue; // references / lists
            fields[key] = value;
        }
        return fields;
    }

    /// <summary>Fields marked [LowerIsBetter] ("lower") or [TradeOff] ("tradeoff") in a C# file.</summary>
    static Dictionary<string, string> Marks(string code)
    {
        var d = new Dictionary<string, string>();
        foreach (Match m in Regex.Matches(code, @"\[(LowerIsBetter|TradeOff)\]\s*(?:\[[^\]\n]*\]\s*)*public\s+\w+\s+(\w+)"))
            d[m.Groups[2].Value] = m.Groups[1].Value == "LowerIsBetter" ? "lower" : "tradeoff";
        return d;
    }

    public static string SeriesName(string enumName) => enumName switch
    {
        "WeatherForecast" => "Weather Forecast", "LunarPhase" => "Lunar Phase", "ChessPiece" => "Chess Piece",
        "SongAndChorus" => "Song & Chorus", "YinYang" => "Yin & Yang", "FourSymbols" => "Four Symbols", "SolarSystem" => "Solar System",
        "Alchemy" => "Alchemy", "PokerHand" => "Poker Hand", // 24 Dec 2026
        _ => enumName,
    };

    static string GroupName(string c) => c switch
    {
        "Attack" => "Attack", "Defense" => "Defense", "Healing" => "Healing & drain", "StatBoost" => "Stat boost",
        "Debuff" => "Debuff", "Control" => "Control & mana", _ => "Special",
    };
}
