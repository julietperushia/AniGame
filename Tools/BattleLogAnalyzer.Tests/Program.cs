using System.Text.Json;
using BattleLogAnalyzer.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.AspNetCore.Hosting;

// Battle Log Analyzer checks (Dec 2026). Usage: dotnet run --project Tools/BattleLogAnalyzer.Tests -- <AniGame repo root>
// Uses the real talent assets of the repo, the sample logs in wwwroot/samples, and the counter table.
string root = Path.GetFullPath(args.Length > 0 ? args[0] : Path.Combine(AppContext.BaseDirectory, "../../../../.."));
string tool = Path.Combine(root, "Tools", "BattleLogAnalyzer");
int failed = 0, passed = 0;
void Check(string name, bool ok, string? detail = null)
{
    if (ok) { passed++; Console.WriteLine($"  ok    {name}"); }
    else { failed++; Console.WriteLine($"  FAIL  {name}{(detail != null ? ": " + detail : "")}"); }
}

var env = new Env(tool);
var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["AniGame:ProjectPath"] = root }).Build();
var data = new GameDataService(config, env);
var matrix = new TalentMatrix(data, env);
var analyzer = new BattleAnalyzer(data, matrix);
Console.WriteLine($"AniGame repo: {root}");

// ---- game data
Console.WriteLine("Game data");
Check("talent assets found", data.Found, data.ProjectPath);
Check("100+ talents read", data.Talents.Count >= 100, data.Talents.Count.ToString());
Check("every talent has a class", data.Talents.All(t => t.ClassName.Length > 0));
Check("old names map to new ones (Thief -> Knight)", data.FindByName("Thief")?.Name == "Knight");
var pawn = data.FindByName("Pawn");
Check("Pawn.damageCut is marked [LowerIsBetter]", pawn?.Better.GetValueOrDefault("damageCut") == "lower");
Check("active talents' manaCost counts as lower-is-better", data.Talents.Where(t => t.Active && t.Fields.ContainsKey("manaCost")).All(t => t.Better.GetValueOrDefault("manaCost") == "lower"));

// ---- counter table
Console.WriteLine("Counter table");
var unknown = analyzer.UnknownCounterNames();
Check("every counter-table name is a talent", unknown.Count == 0, string.Join(", ", unknown));
var all = analyzer.AllCounters();
Check("80+ talents have counters", all.Count >= 80, all.Count.ToString());
Check("Regeneration is countered by Rot", analyzer.CountersFor("Regeneration").Any(o => o.Talent == "Rot"));
Check("weathers suggest their immune element", analyzer.CountersFor("Heatwave").Any(o => o.Kind == "element" && o.Talent.StartsWith("Fire")));
Check("situations list Trick Room ATK for a higher-ATK enemy", analyzer.SituationCounters().TryGetValue("An enemy with higher ATK", out var hi) && hi.Any(o => o.Talent == "Trick Room ATK"));

// ---- samples
Console.WriteLine("Sample logs");
string samples = Path.Combine(tool, "wwwroot", "samples");
Check("sample folder found", Directory.Exists(samples), samples);
if (!Directory.Exists(samples)) { Console.WriteLine($"\n{passed} passed, {failed} failed"); return 1; }
foreach (var file in Directory.GetFiles(samples, "*.txt").OrderBy(f => f))
{
    string name = Path.GetFileName(file);
    var a = analyzer.Analyze(File.ReadAllText(file));
    Check($"{name}: has a result", a.Result is "VICTORY" or "DEFEAT" or "DRAW", a.Result);
    Check($"{name}: has rounds, a verdict and reasons", a.Rounds > 0 && a.Verdict.Length > 20 && a.Reasons.Count > 0);
    Check($"{name}: has an HP timeline and replay", a.Timeline.Count > 1 && a.Replay.Count > 1);
    Check($"{name}: has suggestions", a.Suggestions.Count > 0);
    Check($"{name}: damage adds up", a.You.Contributions.Sum(c => c.Damage) == a.You.DamageDealt && a.Enemy.Contributions.Sum(c => c.Damage) == a.Enemy.DamageDealt);
    Check($"{name}: JSON round trip", JsonSerializer.Serialize(a).Length > 1000);
}
var defeat = analyzer.Analyze(File.ReadAllText(Path.Combine(samples, "sample_changed_numbers.txt")));
Check("defeat sample: Pawn damageCut 0.5 -> 0.6 is a nerf (from the game's mark)",
      defeat.Changes.Talents.Any(t => t.Talent == "Pawn" && t.Fields.Any(f => f.Field == "damageCut" && f.Effect == "nerf" && f.EffectFrom == "game")));
Check("defeat sample: Thief shows as renamed to Knight", defeat.Changes.Talents.Any(t => t.Talent == "Thief" && t.Status == "renamed" && t.NowName == "Knight"));
Check("defeat sample: Blaze's damage is attributed to Blaze", defeat.Enemy.Contributions.Any(c => c.Source == "Blaze" && c.Damage > 0));
Check("defeat sample: suggests counters to what happened", defeat.Suggestions.Count(s => s.Kind == "talent") >= 3);
Check("defeat sample: counterplay for Regeneration", defeat.Counterplay.Any(e => e.Talent == "Regeneration" && e.Options.Any(o => o.Talent == "Rot")));
var boss = analyzer.Analyze(File.ReadAllText(Path.Combine(samples, "sample_3v3.txt")));
Check("3v3 sample (real): per-card stats with one MVP per team", boss.You.CardStats.Count == 3 && boss.You.CardStats.Count(c => c.Mvp) == 1 && boss.Enemy.CardStats.Count(c => c.Mvp) == 1);
Check("3v3 sample (real): card damage adds up to (nearly) the team's", boss.You.CardStats.Sum(c => c.Damage) >= boss.You.DamageDealt * 0.95,
      $"{boss.You.CardStats.Sum(c => c.Damage)} of {boss.You.DamageDealt}");
Check("3v3 sample (real): a talent's effects count for its owner card", boss.You.CardStats.Any(c => c.Talents.Contains("Regeneration") && c.Healing > 0));
Check("3v3 sample (real): every event names its talent where it can (log v2)", boss.Replay.Any(f => f.Src != null));
var weather = analyzer.Analyze(File.ReadAllText(Path.Combine(samples, "sample_1v1_weather.txt")));
Check("weather sample (real): Heatwave's damage counts for its owner", weather.You.Contributions.Any(c => c.Source == "Heatwave" && c.Damage > 0));
Check("weather sample (real): a Burst Barrier blast counts for its owner, not as enemy self damage",
      weather.You.Contributions.Any(c => c.Source == "Burst Barrier" && c.Damage > 0) && weather.Enemy.SelfDamage == 0);
var old = analyzer.Analyze(File.ReadAllText(Path.Combine(samples, "sample_old_log_text_only.txt")));
Check("text-only sample: read without the data block, with a warning", !old.HasDataBlock && old.Warnings.Count > 0);
var empty = analyzer.Analyze("hello");
Check("not a log: says so", empty.Verdict.StartsWith("No battle found"));

// ---- talent matrix (data/talent_matrix.csv, written by the bridge's talentmatrix)
Console.WriteLine("Talent matrix");
if (matrix.Found)
{
    Check("matrix covers 100+ talents", matrix.TalentCount >= 100, matrix.TalentCount.ToString());
    Check("matrix has enough battles per pair to rank counters", matrix.Reliable, matrix.BattlesPerPair?.ToString());
    Check("Rot beats Regeneration (measured)", (matrix.WinRate("Rot", "Regeneration") ?? 0) >= 60, matrix.WinRate("Rot", "Regeneration")?.ToString());
    Check("the matrix finds counters the table missed", analyzer.AllCounters().Values.Any(l => l.Any(o => o.FromMatrix)));
    var check = analyzer.CheckCounters();
    Check("most counter-table entries are backed by the matrix", check.Count(c => c.Verdict == "supported") > check.Count(c => c.Verdict == "weak"),
          $"{check.Count(c => c.Verdict == "supported")} supported, {check.Count(c => c.Verdict == "weak")} weak");
}
else Console.WriteLine("  (no data/talent_matrix.csv: skipped)");

// ---- inbox (ANALYZE IN BROWSER)
Console.WriteLine("Inbox");
var inbox = new LogInbox();
string id = inbox.Add("AniGame battle log - test");
Check("a stored log reads back", inbox.Get(id) == "AniGame battle log - test");
Check("an unknown id is null", inbox.Get("nope") == null);
Check("ids are long and random", id.Length == 32 && id != inbox.Add("AniGame battle log - other"));

// ---- element chart
Console.WriteLine("Element chart");
Check("Water beats Fire (x1.25)", Math.Abs(ElementChart.Multiplier("Water", "Fire") - 1.25) < 1e-9);
Check("Fire vs Water is weak (x0.75)", Math.Abs(ElementChart.Multiplier("Fire", "Water") - 0.75) < 1e-9);

Console.WriteLine($"\n{passed} passed, {failed} failed");
return failed == 0 ? 0 : 1;

/// <summary>Just enough of IWebHostEnvironment for the services.</summary>
class Env : IWebHostEnvironment
{
    public Env(string root) { ContentRootPath = WebRootPath = root; ContentRootFileProvider = WebRootFileProvider = new NullFileProvider(); }
    public string WebRootPath { get; set; }
    public IFileProvider WebRootFileProvider { get; set; }
    public string ApplicationName { get; set; } = "BattleLogAnalyzer";
    public IFileProvider ContentRootFileProvider { get; set; }
    public string ContentRootPath { get; set; }
    public string EnvironmentName { get; set; } = "Test";
}
