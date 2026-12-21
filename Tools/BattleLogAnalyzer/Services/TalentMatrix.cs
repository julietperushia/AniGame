using System.Globalization;
using System.Text.Json;

namespace BattleLogAnalyzer.Services;

/// <summary>
/// The 1v1 talent matrix (bridge <c>talentmatrix</c>): every talent against every talent, each alone on equal cards,
/// as "row talent's win %" against each column. Used to show measured win rates next to counters and matchups.
/// Read from whichever is newer: the project's <c>Logs/AniGameBridge/TalentMatrix/talent_matrix.csv</c> or
/// <c>Logs/TalentMatrix/talent_matrix.csv</c> (on your PC)
/// or this tool's <c>data/talent_matrix.csv</c> (committed copy, used online). Battles per pair come from
/// <c>talent_pairs.csv</c> next to it, or <c>data/talent_matrix_meta.json</c>. Old talent names are mapped to new ones.
/// </summary>
public class TalentMatrix
{
    /// <summary>Below this many battles per pair a win rate is too noisy to rank counters with (it is still shown).</summary>
    public const int MinReliableBattles = 10;

    readonly GameDataService data;
    readonly string[] candidates;
    readonly object gate = new();
    DateTime checkedAt = DateTime.MinValue, loadedStamp = DateTime.MinValue;
    Dictionary<(string, string), double> wins = new();
    HashSet<string> rows = new();
    Dictionary<string, string> display = new();   // key -> current talent name
    Dictionary<string, double> average = new();   // key -> its average win rate against everything
    readonly System.Collections.Concurrent.ConcurrentDictionary<string, string> keys = new(StringComparer.OrdinalIgnoreCase);
    public string? SourcePath { get; private set; }
    public DateTime? Generated { get; private set; }
    public int? BattlesPerPair { get; private set; }
    public int TalentCount { get; private set; }

    public TalentMatrix(GameDataService data, IWebHostEnvironment env)
    {
        this.data = data;
        candidates = new[]
        {
            Path.Combine(data.ProjectPath, "Logs", "AniGameBridge", "TalentMatrix", "talent_matrix.csv"),
            Path.Combine(data.ProjectPath, "Logs", "TalentMatrix", "talent_matrix.csv"), // Tools > AniGame > 1v1 Talent Matrix > Export
            Path.Combine(AppContext.BaseDirectory, "data", "talent_matrix.csv"),
            Path.Combine(env.ContentRootPath, "data", "talent_matrix.csv"),
        };
    }

    public bool Found { get { Refresh(); return wins.Count > 0; } }
    public bool Reliable => Found && (BattlesPerPair ?? 0) >= MinReliableBattles;

    /// <summary>Win % of talent <paramref name="a"/> against talent <paramref name="b"/> (null when not measured).</summary>
    public double? WinRate(string a, string b)
    {
        Refresh();
        return wins.TryGetValue((Key(a), Key(b)), out var v) ? v : null;
    }

    /// <summary>Talents that beat <paramref name="talent"/> far more often than they beat everything else: measured
    /// counters (not just generally strong talents). wr = win rate against it, edge = wr minus the talent's own average.</summary>
    public List<(string Talent, double WinRate, double Edge)> BestAgainst(string talent, int count = 3, double minWin = 60, double minEdge = 15)
    {
        Refresh();
        string x = Key(talent);
        return rows.Where(y => y != x && wins.ContainsKey((y, x)))
                   .Select(y => (Talent: display.GetValueOrDefault(y, y), WinRate: wins[(y, x)], Edge: wins[(y, x)] - average.GetValueOrDefault(y, 50)))
                   .Where(t => t.WinRate >= minWin && t.Edge >= minEdge)
                   .OrderByDescending(t => t.Edge).ThenByDescending(t => t.WinRate).Take(count).ToList();
    }

    /// <summary>A talent's average win rate against every other talent (null when not measured).</summary>
    public double? Average(string talent) { Refresh(); return average.TryGetValue(Key(talent), out var v) ? v : null; }

    /// <summary>The whole matrix for the 1v1 Matrix tab: talents strongest first (by average win rate), their averages, and
    /// cells[row][col] = the row talent's win % against the column talent (null on the diagonal or when not measured).</summary>
    public (List<string> Names, List<double> Averages, double?[][] Cells) Table()
    {
        Refresh();
        var order = rows.OrderByDescending(r => average.GetValueOrDefault(r, 0)).ThenBy(r => display.GetValueOrDefault(r, r)).ToList();
        var cells = order.Select(a => order.Select(b => a != b && wins.TryGetValue((a, b), out var v) ? Math.Round(v, 1) : (double?)null).ToArray()).ToArray();
        return (order.Select(r => display.GetValueOrDefault(r, r)).ToList(), order.Select(r => Math.Round(average.GetValueOrDefault(r, 0), 1)).ToList(), cells);
    }

    /// <summary>A talent's win % against every other measured talent (current names), strongest result first.</summary>
    public List<(string Talent, double WinRate)> Row(string talent)
    {
        Refresh();
        string x = Key(talent);
        return rows.Where(y => y != x && wins.ContainsKey((x, y)))
                   .Select(y => (Talent: display.GetValueOrDefault(y, y), WinRate: wins[(x, y)]))
                   .OrderByDescending(t => t.WinRate).ThenBy(t => t.Talent).ToList();
    }

    /// <summary>The current talents in the matrix, strongest first, with their average win rate.</summary>
    public List<(string Talent, double Average)> Ranked()
    {
        Refresh();
        return rows.Select(r => (Talent: display.GetValueOrDefault(r, r), Average: average.GetValueOrDefault(r, 0)))
                   .OrderByDescending(t => t.Average).ThenBy(t => t.Talent).ToList();
    }

    /// <summary>One line about the matrix in use, for the page and the API.</summary>
    public string? Note()
    {
        if (!Found) return null;
        string when = Generated.HasValue ? Generated.Value.ToString("d MMM yyyy", CultureInfo.InvariantCulture) : "unknown date";
        string n = BattlesPerPair.HasValue ? $"{BattlesPerPair} battle{(BattlesPerPair == 1 ? "" : "s")} per pair" : "battles per pair unknown";
        string warn = Reliable ? "" : " (too few battles to rank counters by; shown for reference)";
        int missing = data.Found ? data.Talents.Count(t => !rows.Contains(Key(t.Name))) : 0;
        string miss = missing > 0 ? $"; {missing} current talent{(missing == 1 ? " is" : "s are")} not in it yet" : "";
        return $"1v1 talent matrix from {when}: {TalentCount} talents, {n}{warn}{miss}.";
    }

    /// <summary>A talent's matrix key: its current name (old names mapped), normalized. Cached: names repeat a lot.</summary>
    string Key(string name) => keys.GetOrAdd(name, n => GameDataService.Normalize(data.Found ? data.FindByName(n)?.Name ?? n : n));

    void Refresh()
    {
        lock (gate)
        {
            if ((DateTime.UtcNow - checkedAt).TotalSeconds < 30) return;
            checkedAt = DateTime.UtcNow;
            var best = candidates.Where(File.Exists).OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
            if (best == null) { wins = new(); rows = new(); SourcePath = null; return; }
            keys.Clear(); // talent names may have changed since
            var stamp = File.GetLastWriteTimeUtc(best);
            if (best == SourcePath && stamp == loadedStamp) return;
            try { Load(best); SourcePath = best; loadedStamp = stamp; }
            catch (Exception) { wins = new(); SourcePath = null; }
        }
    }

    void Load(string path)
    {
        var lines = File.ReadAllLines(path);
        var table = new Dictionary<(string, string), double>();
        if (lines.Length < 2) { wins = table; return; }
        var head = SplitCsv(lines[0].TrimStart('\uFEFF'));
        for (int i = 1; i < lines.Length; i++)
        {
            var cells = SplitCsv(lines[i]);
            if (cells.Count < 2) continue;
            string row = Key(cells[0]);
            for (int c = 1; c < cells.Count && c < head.Count; c++)
                if (double.TryParse(cells[c], NumberStyles.Float, CultureInfo.InvariantCulture, out double v))
                    table[(row, Key(head[c]))] = v;
        }
        wins = table;
        rows = table.Keys.Select(k => k.Item1).ToHashSet();
        display = new();
        foreach (var h in head.Skip(1)) { string k = Key(h); display[k] = data.Found ? data.FindByName(h)?.Name ?? h : h; }
        average = table.GroupBy(kv => kv.Key.Item1).ToDictionary(g => g.Key, g => g.Average(kv => kv.Value));
        TalentCount = Math.Max(0, head.Count - 1);
        Generated = File.GetLastWriteTimeUtc(path);
        BattlesPerPair = null;

        string dir = Path.GetDirectoryName(path)!;
        string meta = Path.Combine(dir, "talent_matrix_meta.json");
        if (File.Exists(meta))
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(meta));
            if (doc.RootElement.TryGetProperty("battlesPerPair", out var b) && b.TryGetInt32(out int n)) BattlesPerPair = n;
            if (doc.RootElement.TryGetProperty("generated", out var g) && DateTime.TryParse(g.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal, out var d)) Generated = d;
        }
        string pairs = Path.Combine(dir, "talent_pairs.csv");
        if (BattlesPerPair == null && File.Exists(pairs))
        {
            using var reader = new StreamReader(pairs);
            var h = SplitCsv((reader.ReadLine() ?? "").TrimStart('\uFEFF'));
            var first = SplitCsv(reader.ReadLine() ?? "");
            int col = h.FindIndex(x => x.Equals("Battles", StringComparison.OrdinalIgnoreCase));
            if (col >= 0 && col < first.Count && int.TryParse(first[col], out int n)) BattlesPerPair = n;
        }
    }

    /// <summary>Splits one CSV line (quoted cells may hold commas).</summary>
    internal static List<string> SplitCsv(string line)
    {
        var cells = new List<string>();
        var cur = new System.Text.StringBuilder();
        bool quoted = false;
        for (int i = 0; i < line.Length; i++)
        {
            char ch = line[i];
            if (quoted)
            {
                if (ch == '"' && i + 1 < line.Length && line[i + 1] == '"') { cur.Append('"'); i++; }
                else if (ch == '"') quoted = false;
                else cur.Append(ch);
            }
            else if (ch == '"') quoted = true;
            else if (ch == ',') { cells.Add(cur.ToString()); cur.Clear(); }
            else cur.Append(ch);
        }
        cells.Add(cur.ToString());
        return cells;
    }
}
