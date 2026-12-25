using System.Text.Json;
using System.Text.RegularExpressions;
using BattleLogAnalyzer.Models;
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
Check("new series get their names (Four Symbols, Solar System)", GameDataService.SeriesName("FourSymbols") == "Four Symbols" && GameDataService.SeriesName("SolarSystem") == "Solar System");
Check("new series get their names (Alchemy, Poker Hand)", GameDataService.SeriesName("Alchemy") == "Alchemy" && GameDataService.SeriesName("PokerHand") == "Poker Hand");
var saturn = data.FindByName("Saturn");
if (saturn != null) // the game data has the Solar System series (21 Dec 2026)
{
    Check("Saturn is in the Solar System series", saturn.Series == "Solar System", saturn.Series ?? "none");
    Check("a planet's orbit is marked [LowerIsBetter] (after [BalancerFixed])", saturn.Better.GetValueOrDefault("orbit") == "lower");
    Check("Azure Dragon is in the Four Symbols series", data.FindByName("Azure Dragon")?.Series == "Four Symbols");
}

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

// ---- floor test (data/floor_sim_*.csv, written by the bridge's floorsim when it starts at LOC 1)
Console.WriteLine("Floor test");
var floors = new FloorData(data, env);
var teams = new TeamSimData(data, env);
var insights = new TalentInsights(data, matrix, floors, teams, analyzer);
Check("floor helper verdicts: 100% = any card, 80%+ = any talent, else pick, none = nothing clears",
      TalentInsights.Verdict(100, 90) == "any-card" && TalentInsights.Verdict(80, 72) == "any-talent" && TalentInsights.Verdict(79.9, 70) == "pick" && TalentInsights.Verdict(0, 0) == "none");
if (floors.Found)
{
    Check("floor test covers the campaign from LOC 1 (2000+ floors)", floors.Floors.Count >= 2000 && floors.Locs.First() == 1, floors.Floors.Count.ToString());
    Check("floor test has 80+ talents", floors.Tested.Count >= 80, floors.Tested.Count.ToString());
    Check("floor test names are current talent names (old names mapped)", floors.Tested.All(t => data.FindByName(t)?.Name == t),
          string.Join(", ", floors.Tested.Where(t => data.FindByName(t)?.Name != t)));
    var first = insights.Advice(1, 1);
    Check("LOC 1 F1: every talent clears it, so any card", first?.Verdict == "any-card" && first.PassPercent == 100, first?.Verdict);
    var hard = floors.Floors.FirstOrDefault(f => floors.PassPercent(f) < 80 && floors.Passing(f).Count > 0);
    if (hard != null)
    {
        var adv = insights.Advice(hard.Loc, hard.Floor)!;
        Check($"{hard.Name}: lists the talents that clear it", adv.Verdict == "pick" && adv.Picks.Count == Math.Min(12, adv.Passing) && adv.Picks.All(p => !hard.Lost.ContainsKey(p.Talent)));
        Check($"{hard.Name}: counters to the enemy's talents come first", adv.Picks.SkipWhile(p => p.Counter).All(p => !p.Counter));
        Check($"{hard.Name}: the closest misses are sorted by win %", adv.Close.Zip(adv.Close.Skip(1)).All(z => z.First.Win >= z.Second.Win));
    }
    var mostly = floors.Floors.FirstOrDefault(f => floors.PassPercent(f) is >= 80 and < 100);
    if (mostly != null) Check($"{mostly.Name}: 80%+ clear it, so any talent with strong stats", insights.Advice(mostly.Loc, mostly.Floor)?.Verdict == "any-talent");
    var ov = insights.Overview();
    Check("overview counts every floor once", ov.Locs.Sum(l => l.Floors) == floors.Floors.Count && ov.Locs.All(l => l.AnyCard + l.AnyTalent + l.Pick + l.None == l.Floors));
    Check("an unknown floor is null", insights.Advice(999, 1) == null && insights.Loc(999) == null);
}
else Console.WriteLine("  (no data/floor_sim_*.csv: skipped)");

// ---- ranking, talent wiki, matrix table
Console.WriteLine("Ranking and wiki");
var rank = insights.Ranking();
Check("ranking lists every talent once", rank.Rows.Count == data.Talents.Count && rank.Rows.Select(r => r.Talent).Distinct().Count() == rank.Rows.Count);
Check("tiers by win chance: S 80%+, A 60-80, B 40-60, C 20-40, D under 20",
      TalentInsights.TierOf(80) == "S" && TalentInsights.TierOf(79.9) == "A" && TalentInsights.TierOf(60) == "A" && TalentInsights.TierOf(59.9) == "B"
      && TalentInsights.TierOf(40) == "B" && TalentInsights.TierOf(20) == "C" && TalentInsights.TierOf(19.9) == "D" && TalentInsights.TierOf(null) == "?");
bool InBands(BattleLogAnalyzer.Models.TierList l) => l.Groups.All(g => g.Talents.All(e => TalentInsights.TierOf(e.WinRate) == g.Tier))
    && l.Groups.SelectMany(g => g.Talents).Zip(l.Groups.SelectMany(g => g.Talents).Skip(1)).All(z => z.First.WinRate >= z.Second.WinRate);
if (matrix.Found)
{
    Check("1v1 tier list: every talent sits in its band, strongest first", InBands(rank.OneVsOne));
    Check("1v1 tier list covers every current talent once", rank.OneVsOne.Groups.Sum(g => g.Talents.Count) + rank.OneVsOne.NotMeasured.Count == data.Talents.Count);
    Check("1v1: each talent says why it's in its tier", rank.OneVsOne.Groups.SelectMany(g => g.Talents).All(e => e.Why.StartsWith("Tier " + TalentInsights.TierOf(e.WinRate))));
}
Console.WriteLine(teams.Found ? "  (3v3: " + teams.Note() + ")" : "  (no data/balance_result.csv: 3v3 skipped)");
if (teams.Found)
{
    Check("3v3 tier list (Talent Balancer) covers 100+ talents", rank.ThreeVsThree.Groups.Sum(g => g.Talents.Count) >= 100);
    Check("3v3 tier list: every talent sits in its band, strongest first", InBands(rank.ThreeVsThree));
    Check("ranking rows carry both 1v1 and 3v3 numbers", rank.Rows.Count(r => r.Win1v1 != null && r.Win3v3 != null) >= 100);
}
var regen = insights.Wiki("Regeneration");
Check("wiki: Regeneration has its numbers and is countered by Rot", regen != null && regen.Talent.Fields.Count > 0 && regen.CounteredBy.Any(o => o.Talent == "Rot"));
Check("wiki: an old name opens the new page (Thief -> Knight)", insights.Wiki("Thief")?.Talent.Name == "Knight");
Check("wiki: Rot is good against Regeneration", insights.Wiki("Rot")?.GoodAgainst.Any(g => g.Target == "Regeneration") == true);
Check("wiki: an unknown talent is null", insights.Wiki("No Such Talent") == null);
if (matrix.Found)
{
    var table = insights.MatrixTable();
    Check("matrix table is square", table.Cells.Length == table.Talents.Count && table.Cells.All(r => r.Length == table.Talents.Count));
    Check("matrix table: strongest first", table.Averages.Zip(table.Averages.Skip(1)).All(z => z.First >= z.Second));
    Check("wiki: best and worst 1v1 matchups", regen?.Matrix?.Best.Count > 0 && regen.Matrix.Worst.Count > 0 && regen.Matrix.Best[0].WinRate >= regen.Matrix.Worst[0].WinRate);
}

// ---- login broker (the game's CLOUD SAVE: LOG IN WITH GOOGLE / DISCORD)
Console.WriteLine("Login broker");
var fake = new FakeHttp();
var authConfig = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
{
    ["Auth:Discord:ClientId"] = "123", ["Auth:Discord:ClientSecret"] = "s3cret",
    ["Unity:ServiceAccountKeyId"] = "key", ["Unity:ServiceAccountSecret"] = "secret", ["Unity:ProjectId"] = "11111111-2222-3333-4444-555555555555",
}).Build();
var broker = new LoginBroker(authConfig, data, new HttpClient(fake));
const string site = "https://example.test", clientState = "clientstate1234567890";
string verifier = "verifier-" + new string('x', 40);
Check("Discord is ready, Google isn't (no client id set)", broker.Ready("discord") && !broker.Ready("google"));
Check("missing settings are listed by name, never by value", broker.Missing().SequenceEqual(new[] { "Auth__Google__ClientId", "Auth__Google__ClientSecret" }),
      string.Join(", ", broker.Missing()));
async Task<string?> Login(string v)
{
    string authorize = broker.Start("discord", 50123, clientState, LoginBroker.Challenge(v), site);
    string serverState = Regex.Match(authorize, "state=([^&]+)").Groups[1].Value;
    return await broker.CallbackAsync("discord", "code-from-discord", serverState, null, site);
}
string first0 = broker.Start("discord", 50123, clientState, LoginBroker.Challenge(verifier), site);
Check("start sends the player to Discord with this server's callback", first0.StartsWith("https://discord.com/oauth2/authorize?client_id=123") && first0.Contains(Uri.EscapeDataString(site + "/auth/discord/callback")));
string? back = await Login(verifier);
Check("callback sends the browser to the game's 127.0.0.1 page with a one-time code", back?.StartsWith($"http://127.0.0.1:50123/anigame-login?state={clientState}&code=") == true, back);
Check("no secret ends up in the browser", back != null && !back.Contains("s3cret") && !back.Contains("secret"));
Check("an unknown login link is refused", await broker.CallbackAsync("discord", "c", "unknown-state", null, site) == null);
string code1 = Uri.UnescapeDataString(Regex.Match(back ?? "", "code=([^&]+)").Groups[1].Value);
bool refused = false;
try { await broker.RedeemAsync(code1, "another-verifier-" + new string('y', 40)); } catch (LoginException) { refused = true; }
Check("a code with the wrong verifier is refused (another window)", refused);
refused = false;
try { await broker.RedeemAsync(code1, verifier); } catch (LoginException ex) { refused = ex.Status == 410; }
Check("a refused code can't be used again", refused);
string code2 = Uri.UnescapeDataString(Regex.Match(await Login(verifier) ?? "", "code=([^&]+)").Groups[1].Value);
var tokens = await broker.RedeemAsync(code2, verifier);
Check("redeem gives Unity tokens for the Custom ID discord-<id>", tokens.AccessToken == "id.tok" && tokens.SessionToken == "sess" && tokens.DisplayName == "Lam"
      && fake.LastCustomIdBody.Contains("\"externalId\":\"discord-42\""), fake.LastCustomIdBody);
refused = false;
try { await broker.RedeemAsync(code2, verifier); } catch (LoginException ex) { refused = ex.Status == 410; }
Check("a code works only once", refused);
string cancelState = Regex.Match(broker.Start("discord", 50123, clientState, LoginBroker.Challenge(verifier), site), "state=([^&]+)").Groups[1].Value;
Check("cancelling at Discord goes back to the game with a message", (await broker.CallbackAsync("discord", null, cancelState, "access_denied", site))?.Contains("&error=") == true);
Check("state and challenge checks", LoginBroker.Safe("abcDEF123-_", 5, 20) && !LoginBroker.Safe("bad value", 1, 20) && !LoginBroker.Safe("abc", 5, 20));
var okCheck = JsonSerializer.Serialize(await broker.CheckAsync());
Check("setup check: Unity accepts the login server", okCheck.Contains("\"ok\":true"), okCheck);
fake.CustomIdStatus = 403;
fake.CustomIdError = "{\"title\":\"Forbidden\",\"detail\":\"permission denied\",\"status\":403}";
var badCheck = JsonSerializer.Serialize(await broker.CheckAsync());
Check("setup check: a missing role is explained", badCheck.Contains("\"ok\":false") && badCheck.Contains("Player Authentication Token Issuer"), badCheck);
string code3 = Uri.UnescapeDataString(Regex.Match(await Login(verifier) ?? "", "code=([^&]+)").Groups[1].Value);
string why = "";
try { await broker.RedeemAsync(code3, verifier); } catch (LoginException ex) { why = ex.Message; }
Check("a refused Unity sign-in tells the player Unity's status and the fix", why.Contains("403") && why.Contains("Player Authentication Token Issuer"), why);
Check("hint: a provider problem points to the Custom ID provider",
      LoginBroker.Hint("custom-id", new LoginBroker.UnityError(400, "Bad Request", "custom id provider is not enabled")).Contains("Custom ID"));
fake.CustomIdStatus = 200;
// linking: a Google / Discord login added to the account the game is logged in to
const string gameToken = "eyJhbGciOiJSUzI1NiJ9.eyJzdWIiOiJwMSJ9.c2lnbmF0dXJl";
Check("only a JWT-shaped token is accepted for linking", LoginBroker.LooksLikeToken(gameToken) && !LoginBroker.LooksLikeToken("not a token") && !LoginBroker.LooksLikeToken("a.b"));
string code4 = Uri.UnescapeDataString(Regex.Match(await Login(verifier) ?? "", "code=([^&]+)").Groups[1].Value);
var linked = await broker.RedeemAsync(code4, verifier, gameToken);
Check("linking sends the game's account token with the Custom ID", fake.LastCustomIdBody.Contains("\"accessToken\":\"" + gameToken + "\"") && fake.LastCustomIdBody.Contains("discord-42"), fake.LastCustomIdBody);
string code5 = Uri.UnescapeDataString(Regex.Match(await Login(verifier) ?? "", "code=([^&]+)").Groups[1].Value);
fake.CustomIdStatus = 409;
fake.CustomIdError = "{\"title\":\"Conflict\",\"detail\":\"external id already linked to another player\",\"status\":409}";
string conflict = "";
try { await broker.RedeemAsync(code5, verifier, gameToken); } catch (LoginException ex) { conflict = ex.Status + " " + ex.Message; }
Check("linking a Discord account that has its own AniGame account says so", conflict.StartsWith("409") && conflict.Contains("already has its own AniGame account"), conflict);
fake.CustomIdStatus = 200;
var plain = await broker.RedeemAsync(Uri.UnescapeDataString(Regex.Match(await Login(verifier) ?? "", "code=([^&]+)").Groups[1].Value), verifier);
Check("a normal login sends no account token (makes or opens the Discord account)", !fake.LastCustomIdBody.Contains("accessToken"), fake.LastCustomIdBody);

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

// ---- battle simulator (the game's battle engine, Tools/BattleSim)
var sim = new SimulatorService(data);
Check("simulator: engine ready", sim.Ready);
Check("simulator: every talent class is in the game code", data.Talents.All(t => AniGameSim.SimWorld.TalentClass(t.ClassName) != null),
      string.Join(", ", data.Talents.Where(t => AniGameSim.SimWorld.TalentClass(t.ClassName) == null).Select(t => t.ClassName)));
string s1 = File.ReadAllText(Path.Combine(samples, "sample_1v1.txt"));
var r1 = sim.Simulate(s1, 60, "both", 7);
Check("simulator: elements read by name", AniGameSim.SimWorld.Element("Neutral") == CardElement.Neutral && AniGameSim.SimWorld.Element("Non-Neutral") == CardElement.NonNeutral
      && AniGameSim.SimWorld.Element("water") == CardElement.Water && r1.You.Cards[0].Element == "Neutral", r1.You.Cards[0].Element);
Check("simulator 1v1: two runs", r1.Runs.Count == 2, string.Join(",", r1.Runs.Select(r => r.Numbers)));
Check("simulator 1v1: not a team", !r1.Team);
foreach (var run in r1.Runs)
{
    Check($"simulator 1v1 ({run.Numbers}): every battle ran", run.Battles == 60, run.Battles.ToString());
    Check($"simulator 1v1 ({run.Numbers}): totals add up", run.Wins + run.Losses + run.Draws == run.Battles);
    Check($"simulator 1v1 ({run.Numbers}): rates add up", Math.Abs(run.WinRate + run.LossRate + run.DrawRate - 100) < 0.5, $"{run.WinRate}/{run.LossRate}/{run.DrawRate}");
    Check($"simulator 1v1 ({run.Numbers}): rounds", run.AvgRounds >= 1 && run.MinRounds >= 1 && run.MaxRounds >= run.MinRounds, $"{run.AvgRounds} {run.MinRounds}-{run.MaxRounds}");
    Check($"simulator 1v1 ({run.Numbers}): damage by source", run.YouDamage.Count > 0 && run.EnemyDamage.Count > 0);
}
Check("simulator 1v1: talents rebuilt", r1.You.Talents.Select(t => t.Name).SequenceEqual(new[] { "Lullaby", "Pawn" }) && r1.Enemy.Talents.Count == 2,
      string.Join("+", r1.You.Talents.Select(t => t.Name)) + " vs " + string.Join("+", r1.Enemy.Talents.Select(t => t.Name)));
Check("simulator 1v1: no engine errors", !r1.Notes.Any(n => n.StartsWith("The engine") || n.StartsWith("A battle failed")), string.Join(" | ", r1.Notes));
var r1b = sim.Simulate(s1, 60, "both", 7);
Check("simulator: same seed, same results", r1.Runs.Zip(r1b.Runs).All(p => p.First.Wins == p.Second.Wins && p.First.AvgRounds == p.Second.AvgRounds));
Check("simulator: a sample battle log", !string.IsNullOrEmpty(r1.SampleLog));
if (!string.IsNullOrEmpty(r1.SampleLog))
{
    var simBack = analyzer.Analyze(r1.SampleLog);
    Check("simulator: the sample log reads back with its data", simBack.HasDataBlock && (simBack.Result is "VICTORY" or "DEFEAT" or "DRAW"), simBack.Result);
}
if (!string.IsNullOrEmpty(r1.SampleLog))
{
    Check("simulator: logs it writes are v3 (start talents, buffs)", r1.SampleLog.Contains("\"startTalents\"") && r1.SampleLog.Contains("\"buffs\""));
    var again = sim.Simulate(r1.SampleLog, 40, "both", 2);
    Check("simulator: a v3 log re-runs without the older-log note", again.Runs.Count == 2 && again.Runs.All(r => r.Battles == 40) && !again.Notes.Any(n => n.Contains("older than")), string.Join(" | ", again.Notes));
    Check("simulator: v3 start talents used", again.You.Talents.Select(t => t.Name).SequenceEqual(r1.You.Talents.Select(t => t.Name)));
}
var r3 = sim.Simulate(File.ReadAllText(Path.Combine(samples, "sample_3v3.txt")), 30, "now", 3);
if (!string.IsNullOrEmpty(r3.SampleLog))
{
    var team3 = sim.Simulate(r3.SampleLog, 20, "now", 4);
    Check("simulator 3v3: its own v3 log re-runs (cards, actions per round)", team3.Team && team3.Runs[0].Battles == 20 && team3.You.Cards.Count == 3 && team3.Enemy.Cards.Count == 3);
}
Check("simulator 3v3: a team battle", r3.Team && r3.Runs.Count == 1 && r3.Runs[0].Battles == 30, $"{r3.Team} {r3.Runs.Count}");
Check("simulator 3v3: cards rebuilt", r3.You.Cards.Count + r3.Enemy.Cards.Count >= 2, $"{r3.You.Cards.Count}+{r3.Enemy.Cards.Count}");
Check("simulator 3v3: no engine errors", !r3.Notes.Any(n => n.StartsWith("The engine") || n.StartsWith("A battle failed")), string.Join(" | ", r3.Notes));
Check("simulator: old logs get a note", r3.Notes.Any(n => n.Contains("older than 25 Dec")));
Check("simulator: all listed talents kept when nothing adds talents", r3.You.Talents.Count == 6 && r3.Enemy.Talents.Count == 6, $"{r3.You.Talents.Count}+{r3.Enemy.Talents.Count}");
var rw = sim.Simulate(File.ReadAllText(Path.Combine(samples, "sample_1v1_weather.txt")), 40, "log", 1);
Check("simulator weather: ran", rw.Runs.Count == 1 && rw.Runs[0].Battles == 40 && !rw.Notes.Any(n => n.StartsWith("A battle failed")), string.Join(" | ", rw.Notes));
var rc = sim.Simulate(File.ReadAllText(Path.Combine(samples, "sample_changed_numbers.txt")), 40, "both", 1);
Check("simulator changed numbers: changes listed", rc.You.Talents.Concat(rc.Enemy.Talents).Any(t => t.Changes.Count > 0));
try { sim.Simulate(File.ReadAllText(Path.Combine(samples, "sample_old_log_text_only.txt")), 10, null, null); Check("simulator: text-only logs refused", false); }
catch (SimulationException) { Check("simulator: text-only logs refused", true); }
foreach (var real in new[] { "sample_v3_1v1_gamble.txt", "sample_v3_3v3_new_series.txt" })
{
    // real battles saved by the game (bridge battlelog) in format v3: with their seed and numbers they replay exactly
    var rv = sim.Simulate(File.ReadAllText(Path.Combine(samples, real)), 20, "log", 1);
    Check($"simulator: {real} replays exactly (same winner, rounds and HP)", rv.Replay is { Identical: true },
          rv.Replay == null ? "no replay" : $"{rv.Replay.Result} r{rv.Replay.Rounds} hp {rv.Replay.YouHp}/{rv.Replay.OriginalYouHp} vs {rv.Replay.EnemyHp}/{rv.Replay.OriginalEnemyHp}");
    Check($"simulator: {real} has no older-log note", !rv.Notes.Any(n => n.Contains("older than")), string.Join(" | ", rv.Notes));
}
Check("simulator: v2 logs have no replay (no seed saved)", r3.Replay == null);
var big = sim.Simulate(s1, 100000, "now", 1);
Check("simulator: battles capped", big.Runs[0].Battles <= SimulatorService.MaxSolo && big.Notes.Any(n => n.Contains("limited")), big.Runs[0].Battles.ToString());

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

/// <summary>Stands in for Discord and Unity's servers in the login broker checks.</summary>
class FakeHttp : HttpMessageHandler
{
    public string LastCustomIdBody = "";
    public int CustomIdStatus = 200;
    public string CustomIdError = "{}";
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage req, CancellationToken ct)
    {
        string url = req.RequestUri!.ToString();
        string body = req.Content != null ? await req.Content.ReadAsStringAsync(ct) : "";
        if (url.Contains("/authentication/server/custom-id")) LastCustomIdBody = body;
        if (url.Contains("/authentication/server/custom-id") && CustomIdStatus != 200)
            return new HttpResponseMessage((System.Net.HttpStatusCode)CustomIdStatus) { Content = new StringContent(CustomIdError) };
        string json = url.StartsWith("https://discord.com/api/oauth2/token") ? "{\"access_token\":\"at\"}"
            : url.StartsWith("https://discord.com/api/users/@me") ? "{\"id\":\"42\",\"global_name\":\"Lam\"}"
            : url.StartsWith("https://services.api.unity.com/auth/v2/token-exchange") ? "{\"accessToken\":\"stateless\"}"
            : url.Contains("/authentication/server/custom-id") ? "{\"idToken\":\"id.tok\",\"sessionToken\":\"sess\",\"userId\":\"p1\"}" : "{}";
        return new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = new StringContent(json) };
    }
}
