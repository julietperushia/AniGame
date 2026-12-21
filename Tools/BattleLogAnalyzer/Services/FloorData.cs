using System.Globalization;
using System.Text.Json;

namespace BattleLogAnalyzer.Services;

/// <summary>One campaign floor from the floor simulator.</summary>
public class SimFloor
{
    public int Index { get; init; }
    public int Loc { get; init; }
    public int Floor { get; init; }
    public string Enemy { get; init; } = "";
    public List<string> EnemyTalents { get; init; } = new();
    public string Element { get; init; } = "Neutral";
    public int Hp { get; init; }
    public int Atk { get; init; }
    public int Def { get; init; }
    public int Spd { get; init; }
    /// <summary>Talents (current names) that won under half of their battles here, with their win %.</summary>
    public Dictionary<string, double> Lost { get; } = new(StringComparer.OrdinalIgnoreCase);
    public string Name => $"LOC {Loc} F{Floor}";
}

/// <summary>
/// The campaign floor simulator (bridge <c>floorsim</c>): every talent alone on one test card against every campaign
/// floor, several battles each. A run that starts at LOC 1 is copied to this tool's <c>data/floor_sim_floors.csv</c>,
/// <c>floor_sim_lost.csv</c> (every floor each talent loses, under 50% wins) and <c>floor_sim_meta.json</c> (the test
/// card, battles per floor, the talents tested). Used by the floor helper, the talent wiki and the ranking.
/// </summary>
public class FloorData
{
    /// <summary>A talent "clears" a floor when it wins at least this % of its battles there.</summary>
    public const double ClearRate = 50;

    readonly GameDataService data;
    readonly string[] folders;
    readonly object gate = new();
    DateTime checkedAt = DateTime.MinValue, loadedStamp = DateTime.MinValue;
    string? loadedFolder;
    List<SimFloor> floors = new();
    Dictionary<(int, int), SimFloor> byLocFloor = new();
    List<string> tested = new();
    HashSet<string> testedSet = new(StringComparer.OrdinalIgnoreCase);
    Dictionary<string, List<(int Index, double Win)>> lostByTalent = new(StringComparer.OrdinalIgnoreCase);

    public string? Card { get; private set; }
    public int? CardHp { get; private set; }
    public int? CardStat { get; private set; }
    public int? BattlesPerFloor { get; private set; }
    public DateTime? Generated { get; private set; }

    public FloorData(GameDataService data, IWebHostEnvironment env)
    {
        this.data = data;
        folders = new[] { Path.Combine(AppContext.BaseDirectory, "data"), Path.Combine(env.ContentRootPath, "data") };
    }

    public bool Found { get { Refresh(); return floors.Count > 0; } }
    public IReadOnlyList<SimFloor> Floors { get { Refresh(); return floors; } }
    /// <summary>The talents in the run (current names).</summary>
    public IReadOnlyList<string> Tested { get { Refresh(); return tested; } }

    public SimFloor? Get(int loc, int floor) { Refresh(); return byLocFloor.GetValueOrDefault((loc, floor)); }
    public IEnumerable<int> Locs { get { Refresh(); return floors.Select(f => f.Loc).Distinct().OrderBy(l => l); } }
    public IEnumerable<SimFloor> InLoc(int loc) { Refresh(); return floors.Where(f => f.Loc == loc).OrderBy(f => f.Floor); }

    public bool WasTested(string talent) { Refresh(); return testedSet.Contains(Canon(talent)); }

    /// <summary>Talents (current names) that clear the floor.</summary>
    public List<string> Passing(SimFloor f) => Tested.Where(t => !f.Lost.ContainsKey(t)).ToList();

    public double PassPercent(SimFloor f) => Tested.Count == 0 ? 0 : 100.0 * (tested.Count - f.Lost.Keys.Count(testedSet.Contains)) / tested.Count;

    /// <summary>Floors a talent clears, of all floors (null when it wasn't tested).</summary>
    public int? Cleared(string talent)
    {
        if (!WasTested(talent)) return null;
        return floors.Count - LostFloors(talent).Count;
    }

    /// <summary>The floors a talent loses (index into <see cref="Floors"/>, win %), in campaign order.</summary>
    public List<(int Index, double Win)> LostFloors(string talent)
    {
        Refresh();
        return lostByTalent.TryGetValue(Canon(talent), out var l) ? l : new();
    }

    /// <summary>"Floor test from 15 Dec 2026: ..." (null when there is none).</summary>
    public string? Note()
    {
        if (!Found) return null;
        string when = Generated.HasValue ? Generated.Value.ToString("d MMM yyyy", CultureInfo.InvariantCulture) : "an unknown date";
        int locs = Locs.Count();
        int missing = data.Found ? data.Talents.Count(t => !WasTested(t.Name)) : 0;
        string miss = missing > 0 ? $" {missing} current talent{(missing == 1 ? " was" : "s were")} added after it and {(missing == 1 ? "isn't" : "aren't")} in it yet." : "";
        return $"Floor test from {when}: {tested.Count} talents, each alone on the test card{(Card != null ? $" ({Card})" : "")}, {BattlesPerFloor?.ToString() ?? "a few"} battles " +
               $"on each of the {floors.Count:N0} floors of LOC {floors.First().Loc}-{floors.Last().Loc} ({locs} locations). A talent clears a floor when it wins at least half of its battles.{miss}";
    }

    string Canon(string name) => data.Found ? data.FindByName(name)?.Name ?? name : name;

    void Refresh()
    {
        lock (gate)
        {
            if ((DateTime.UtcNow - checkedAt).TotalSeconds < 30) return;
            checkedAt = DateTime.UtcNow;
            var folder = folders.Where(d => File.Exists(Path.Combine(d, "floor_sim_floors.csv")) && File.Exists(Path.Combine(d, "floor_sim_lost.csv")))
                                .OrderByDescending(d => File.GetLastWriteTimeUtc(Path.Combine(d, "floor_sim_floors.csv"))).FirstOrDefault();
            if (folder == null) { floors = new(); loadedFolder = null; return; }
            var stamp = File.GetLastWriteTimeUtc(Path.Combine(folder, "floor_sim_floors.csv"));
            if (folder == loadedFolder && stamp == loadedStamp) return;
            try { Load(folder); loadedFolder = folder; loadedStamp = stamp; }
            catch (Exception) { floors = new(); loadedFolder = null; }
        }
    }

    static int Int(List<string> cells, int col) => col >= 0 && col < cells.Count && int.TryParse(cells[col], NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) ? v : 0;
    static double Dbl(List<string> cells, int col) => col >= 0 && col < cells.Count && double.TryParse(cells[col], NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : 0;
    static string Str(List<string> cells, int col) => col >= 0 && col < cells.Count ? cells[col].Trim() : "";

    void Load(string folder)
    {
        // floors: LOC,Floor,Enemy,Enemy talents,Element,[Card element,]HP,ATK,DEF,SPD,...
        var lines = File.ReadAllLines(Path.Combine(folder, "floor_sim_floors.csv"));
        var list = new List<SimFloor>();
        var map = new Dictionary<(int, int), SimFloor>();
        if (lines.Length > 1)
        {
            var head = TalentMatrix.SplitCsv(lines[0].TrimStart('\uFEFF'));
            int Col(string name) => head.FindIndex(h => h.Equals(name, StringComparison.OrdinalIgnoreCase));
            int cLoc = Col("LOC"), cFloor = Col("Floor"), cEnemy = Col("Enemy"), cTal = Col("Enemy talents"), cEl = Col("Element"),
                cHp = Col("HP"), cAtk = Col("ATK"), cDef = Col("DEF"), cSpd = Col("SPD");
            for (int i = 1; i < lines.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(lines[i])) continue;
                var c = TalentMatrix.SplitCsv(lines[i]);
                var f = new SimFloor
                {
                    Index = list.Count, Loc = Int(c, cLoc), Floor = Int(c, cFloor), Enemy = Str(c, cEnemy),
                    EnemyTalents = Str(c, cTal).Split(" + ", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(Canon).ToList(),
                    Element = ElementChart.Clean(Str(c, cEl)), Hp = Int(c, cHp), Atk = Int(c, cAtk), Def = Int(c, cDef), Spd = Int(c, cSpd),
                };
                if (f.Loc <= 0 || f.Floor <= 0 || map.ContainsKey((f.Loc, f.Floor))) continue;
                list.Add(f);
                map[(f.Loc, f.Floor)] = f;
            }
        }

        // meta: the test card and the talents tested
        var names = new List<string>();
        Card = null; CardHp = CardStat = BattlesPerFloor = null; Generated = File.GetLastWriteTimeUtc(Path.Combine(folder, "floor_sim_floors.csv"));
        string metaPath = Path.Combine(folder, "floor_sim_meta.json");
        if (File.Exists(metaPath))
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(metaPath));
            var root = doc.RootElement;
            if (root.TryGetProperty("card", out var card)) Card = card.GetString();
            if (root.TryGetProperty("cardHp", out var hp) && hp.TryGetInt32(out int h)) CardHp = h;
            if (root.TryGetProperty("cardStat", out var st) && st.TryGetInt32(out int s)) CardStat = s;
            if (root.TryGetProperty("battlesPerFloor", out var bp) && bp.TryGetInt32(out int b)) BattlesPerFloor = b;
            if (root.TryGetProperty("generated", out var g) && DateTime.TryParse(g.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal, out var d)) Generated = d;
            if (root.TryGetProperty("talents", out var tl) && tl.ValueKind == JsonValueKind.Array)
                names.AddRange(tl.EnumerateArray().Select(x => x.GetString() ?? "").Where(x => x.Length > 0).Select(Canon));
        }

        // lost: Talent,LOC,Floor,Win % (the full floorsim_lost_floors.csv works too)
        var lost = new Dictionary<string, List<(int, double)>>(StringComparer.OrdinalIgnoreCase);
        using (var reader = new StreamReader(Path.Combine(folder, "floor_sim_lost.csv")))
        {
            var head = TalentMatrix.SplitCsv((reader.ReadLine() ?? "").TrimStart('\uFEFF'));
            int Col(string name) => head.FindIndex(h => h.Equals(name, StringComparison.OrdinalIgnoreCase));
            int cT = Col("Talent"), cL = Col("LOC"), cF = Col("Floor"), cW = Col("Win %");
            var canon = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            string? line;
            while ((line = reader.ReadLine()) != null)
            {
                if (line.Length == 0) continue;
                var c = TalentMatrix.SplitCsv(line);
                string raw = Str(c, cT);
                if (raw.Length == 0) continue;
                if (!canon.TryGetValue(raw, out var name)) canon[raw] = name = Canon(raw);
                if (!map.TryGetValue((Int(c, cL), Int(c, cF)), out var f)) continue;
                double win = Dbl(c, cW);
                f.Lost[name] = win;
                if (!lost.TryGetValue(name, out var l)) lost[name] = l = new();
                l.Add((f.Index, win));
            }
        }
        if (names.Count == 0) names = lost.Keys.ToList(); // old runs without a meta file: talents that lost somewhere
        foreach (var l in lost.Values) l.Sort((a, b) => a.Item1.CompareTo(b.Item1));

        floors = list;
        byLocFloor = map;
        tested = names.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        testedSet = new HashSet<string>(tested, StringComparer.OrdinalIgnoreCase);
        lostByTalent = lost;
    }
}
