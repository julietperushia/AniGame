using System.Globalization;
using System.Text.Json;

namespace BattleLogAnalyzer.Services;

/// <summary>
/// The 3v3 simulation (Tools > AniGame > Talent Balancer): every talent's win rate in 3v3, measured as "its team (the
/// talent on one card) against random teams". Read from whichever is newer: the project's
/// <c>Logs/TalentBalancer/balance_result.csv</c> (on your PC) or this tool's <c>data/balance_result.csv</c> (the
/// committed copy, used online; the balancer writes it after a finished run, with <c>balance_result_meta.json</c>).
/// The balancer also measures 1v1 (fewer battles than the talent matrix, so the matrix is used for 1v1).
/// </summary>
public class TeamSimData
{
    readonly GameDataService data;
    readonly string[] candidates;
    readonly object gate = new();
    DateTime checkedAt = DateTime.MinValue, loadedStamp = DateTime.MinValue;
    string? loaded;
    Dictionary<string, (double Win3v3, double? Win1v1)> rates = new(StringComparer.OrdinalIgnoreCase);

    public DateTime? Generated { get; private set; }
    public int? TeamBattles { get; private set; }

    public TeamSimData(GameDataService data, IWebHostEnvironment env)
    {
        this.data = data;
        candidates = new[]
        {
            Path.Combine(data.ProjectPath, "Logs", "TalentBalancer", "balance_result.csv"),
            Path.Combine(AppContext.BaseDirectory, "data", "balance_result.csv"),
            Path.Combine(env.ContentRootPath, "data", "balance_result.csv"),
        };
    }

    public bool Found { get { Refresh(); return rates.Count > 0; } }

    /// <summary>The talents measured, strongest 3v3 first (current names).</summary>
    public List<(string Talent, double WinRate)> Ranked()
    {
        Refresh();
        return rates.Select(kv => (Talent: kv.Key, WinRate: kv.Value.Win3v3)).OrderByDescending(x => x.WinRate).ThenBy(x => x.Talent).ToList();
    }

    public double? WinRate(string talent) { Refresh(); return rates.TryGetValue(Canon(talent), out var r) ? r.Win3v3 : null; }

    public string? Note()
    {
        if (!Found) return null;
        string when = Generated.HasValue ? Generated.Value.ToString("d MMM yyyy", CultureInfo.InvariantCulture) : "an unknown date";
        string n = TeamBattles.HasValue ? $"{TeamBattles} 3v3 battles per talent" : "several 3v3 battles per talent";
        int missing = data.Found ? data.Talents.Count(t => !rates.ContainsKey(t.Name)) : 0;
        string miss = missing > 0 ? $" {missing} current talent{(missing == 1 ? " isn't" : "s aren't")} in it yet." : "";
        return $"3v3 simulation (Talent Balancer) from {when}: {rates.Count} talents, {n}: a team with the talent on one card against random teams.{miss}";
    }

    string Canon(string name) => data.Found ? data.FindByName(name)?.Name ?? name : name;

    void Refresh()
    {
        lock (gate)
        {
            if ((DateTime.UtcNow - checkedAt).TotalSeconds < 30) return;
            checkedAt = DateTime.UtcNow;
            var best = candidates.Where(File.Exists).OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
            if (best == null) { rates = new(StringComparer.OrdinalIgnoreCase); loaded = null; return; }
            var stamp = File.GetLastWriteTimeUtc(best);
            if (best == loaded && stamp == loadedStamp) return;
            try { Load(best); loaded = best; loadedStamp = stamp; }
            catch (Exception) { rates = new(StringComparer.OrdinalIgnoreCase); loaded = null; }
        }
    }

    void Load(string path)
    {
        var lines = File.ReadAllLines(path);
        var table = new Dictionary<string, (double, double?)>(StringComparer.OrdinalIgnoreCase);
        if (lines.Length > 1)
        {
            var head = TalentMatrix.SplitCsv(lines[0].TrimStart('\uFEFF'));
            int Col(string name) => head.FindIndex(h => h.Equals(name, StringComparison.OrdinalIgnoreCase));
            int cT = Col("Talent"), c3 = Col("3v3 after %"), c1 = Col("1v1 after %");
            if (c3 < 0) c3 = Col("3v3 before %");
            for (int i = 1; i < lines.Length; i++)
            {
                var c = TalentMatrix.SplitCsv(lines[i]);
                if (cT < 0 || c3 < 0 || c.Count <= Math.Max(cT, c3)) continue;
                if (!double.TryParse(c[c3], NumberStyles.Float, CultureInfo.InvariantCulture, out double w3) || w3 < 0) continue;
                double? w1 = c1 >= 0 && c1 < c.Count && double.TryParse(c[c1], NumberStyles.Float, CultureInfo.InvariantCulture, out double v) && v >= 0 ? v : null;
                table[Canon(c[cT].Trim())] = (w3, w1);
            }
        }
        rates = table;
        Generated = File.GetLastWriteTimeUtc(path);
        TeamBattles = null;
        string meta = Path.Combine(Path.GetDirectoryName(path)!, "balance_result_meta.json");
        string json = Path.Combine(Path.GetDirectoryName(path)!, "last_result.json");
        try
        {
            if (File.Exists(meta))
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(meta));
                if (doc.RootElement.TryGetProperty("teamBattles", out var tb) && tb.TryGetInt32(out int n)) TeamBattles = n;
                if (doc.RootElement.TryGetProperty("generated", out var g) && DateTime.TryParse(g.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal, out var d)) Generated = d;
            }
            else if (File.Exists(json))
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(json));
                if (doc.RootElement.TryGetProperty("settings", out var s) && s.TryGetProperty("teamBattles", out var tb) && tb.TryGetInt32(out int n)) TeamBattles = n;
            }
        }
        catch (Exception) { }
    }
}
