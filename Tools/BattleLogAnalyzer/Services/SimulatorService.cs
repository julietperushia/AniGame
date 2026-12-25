using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using AniGameSim;
using BattleLogAnalyzer.Models;

namespace BattleLogAnalyzer.Services;

/// <summary>
/// Battle Simulator (Dec 2026): rebuilds both sides of a saved battle (cards, rarity, element, stats, the talents they started
/// with) and runs it again many times with the GAME'S OWN battle engine (Tools/BattleSim compiles Assets/Scripts), with
/// today's talent numbers and rules and/or the numbers saved in the log. The game code keeps static state, so one
/// simulation runs at a time (<see cref="SimWorld.Gate"/>).
/// </summary>
public class SimulatorService
{
    public const int MaxSolo = 500, MaxTeam = 200, DefaultSolo = 200, DefaultTeam = 100;
    const int TimeBudgetMs = 25000;

    readonly GameDataService data;
    IReadOnlyList<CurrentTalent>? installedFrom;
    readonly Dictionary<string, Talent> now = new(StringComparer.OrdinalIgnoreCase); // class -> talent with today's numbers
    List<Talent> pool = new();                                                        // CardDatabase.talents, in the game's order

    public SimulatorService(GameDataService data) { this.data = data; }

    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    // ------------------------------------------------------------------ today's game

    /// <summary>Today's talents and GameBalance, from the project files (again whenever they change).</summary>
    void EnsureInstalled()
    {
        var list = data.Talents;
        if (ReferenceEquals(list, installedFrom) && now.Count > 0) return;
        now.Clear();
        var all = new List<Talent>();
        foreach (var ct in list)
        {
            var t = SimWorld.MakeTalent(ct.ClassName, ct.Name, ct.Fields);
            if (t == null) continue;
            now[ct.ClassName] = t;
            all.Add(t);
        }
        // the game's CardDatabase keeps its talents sorted by name (CampaignGenerator: OrdinalIgnoreCase); random draws
        // (Gamble) pick by index, so the same order gives the same draws
        all.Sort((x, y) => string.Compare(x.DisplayName, y.DisplayName, StringComparison.OrdinalIgnoreCase));
        pool = all;
        SimWorld.Install(all, data.Balance.ToDictionary(kv => kv.Key, kv => kv.Value), data.GameVersion);
        installedFrom = list;
    }

    /// <summary>The engine can run here (the game code and the talents are found).</summary>
    public bool Ready
    {
        get
        {
            if (!data.Found) return false;
            lock (SimWorld.Gate) { EnsureInstalled(); return now.Count > 0; }
        }
    }

    // ------------------------------------------------------------------ one plan per side (what to build for every battle)

    class CardPlan
    {
        public SimCard Card = new();
        public List<(string name, TalentData? saved)> Talents = new();
    }

    class SidePlan
    {
        public string Name = "";
        public bool Team;
        public List<CardPlan> Cards = new();
        public double SecondWind, StrongestHero;
    }

    public SimulationResult Simulate(string text, int? battles, string? numbers, int? seed)
    {
        var sw = Stopwatch.StartNew();
        var rec = LogParser.Parse(text);
        var d = rec.Data;
        if (d == null || d.Sides.Count < 2)
            throw new SimulationException("This log has no DATA block, so its cards can't be rebuilt. Logs saved by the game since 17 Dec 2026 have it.");
        var result = new SimulationResult
        {
            Mode = d.Mode ?? rec.Mode ?? "",
            Headline = rec.Headline,
            OriginalResult = rec.Result,
            OriginalRounds = rec.Rounds,
            GameVersion = data.GameVersion,
        };
        if (!data.Found) throw new SimulationException("The game data isn't found on the server, so the battle engine can't run.");

        var you = Plan(d.Sides.FirstOrDefault(s => s.Side == "player") ?? d.Sides[0], d, result.Notes);
        var foe = Plan(d.Sides.FirstOrDefault(s => s.Side == "enemy") ?? d.Sides[1], d, result.Notes);
        result.Team = you.Team || foe.Team;
        int max = result.Team ? MaxTeam : MaxSolo;
        int count = Math.Clamp(battles ?? (result.Team ? DefaultTeam : DefaultSolo), 1, max);
        if (battles > max) result.Notes.Add($"{(result.Team ? "3v3" : "1v1")} battles are limited to {max} per run here.");
        string mode = (numbers ?? "both").Trim().ToLowerInvariant();
        bool runNow = mode is "now" or "both" or "", runLog = mode is "log" or "both" or "";
        int baseSeed = seed ?? Environment.TickCount & 0x3FFFFFFF;

        var errors = new List<string>();
        lock (SimWorld.Gate)
        {
            UnityEngine.Debug.Sink = m => { if (errors.Count < 3) errors.Add(m.Split('\n')[0]); };
            try
            {
                EnsureInstalled();
                result.You = Describe(you);
                result.Enemy = Describe(foe);
                // today's numbers: the installed talents; the log's numbers: talents made from the saved fields (once per run)
                var nowCache = new Dictionary<string, Talent?>();
                var logCache = new Dictionary<string, Talent?>();
                Talent? NowTalent(string name, TalentData? saved)
                {
                    string key = (saved?.ClassName ?? "") + "|" + name;
                    if (nowCache.TryGetValue(key, out var t)) return t;
                    var cur = (saved?.ClassName != null ? data.FindByClass(saved.ClassName) : null) ?? data.FindByName(saved?.Name ?? name) ?? data.FindByName(name);
                    t = cur != null && now.TryGetValue(cur.ClassName, out var inst) ? inst : LogTalent(name, saved); // gone today: its old numbers
                    nowCache[key] = t;
                    return t;
                }
                Talent? LogTalent(string name, TalentData? saved)
                {
                    string key = (saved?.ClassName ?? "") + "|" + name;
                    if (logCache.TryGetValue(key, out var t)) return t;
                    var cls = saved?.ClassName;
                    if (SimWorld.TalentClass(cls ?? "") == null) cls = (data.FindByName(saved?.Name ?? name) ?? data.FindByName(name))?.ClassName; // renamed class
                    var fields = saved?.Fields?.ToDictionary(kv => kv.Key, kv => JsonText(kv.Value));
                    t = cls != null ? SimWorld.MakeTalent(cls, saved?.Name ?? name, fields) : null;
                    if (t == null && saved == null) t = NowTalent(name, null);
                    logCache[key] = t;
                    return t;
                }

                string? sample = null;
                bool campaign = d.CampaignFloor ?? result.Mode.StartsWith("campaign", StringComparison.OrdinalIgnoreCase);
                bool logRules = false;
                void LogRules()
                {
                    if (logRules) return;
                    logRules = true;
                    var balance = d.Balance?.ToDictionary(kv => kv.Key, kv => JsonText(kv.Value));
                    if (balance is { Count: > 0 }) SimWorld.UseBalance(data.Balance.ToDictionary(kv => kv.Key, kv => kv.Value), balance);
                    // the database holds the very talents the cards fight with (Gamble skips the ones its card has, by object)
                    var mine = new Dictionary<Type, Talent>();
                    foreach (var side in new[] { you, foe })
                        foreach (var c in side.Cards)
                            foreach (var (name, saved) in c.Talents)
                                if (LogTalent(name, saved) is Talent lt) mine.TryAdd(lt.GetType(), lt);
                    // talents Gamble / Mimic added are listed in the log too: draws get the battle's numbers as well
                    foreach (var side in d.Sides)
                        foreach (var t in side.Talents)
                            if (!string.IsNullOrEmpty(t.Name) && LogTalent(t.Name, t) is Talent lt) mine.TryAdd(lt.GetType(), lt);
                    SimWorld.SetDatabaseTalents(pool.Select(t => mine.TryGetValue(t.GetType(), out var lt) ? lt : t).ToList());
                }
                if (runNow)
                {
                    var run = Run("now", "Today's numbers", you, foe, count, baseSeed, campaign, NowTalent, sw, result.Notes, e => sample ??= SimWorld.LogOf(e, result.Mode.Length > 0 ? result.Mode : "simulated", "Simulated with today's numbers"));
                    result.Runs.Add(run);
                }
                if (d.Seed is int logSeed && logSeed != 0)
                {
                    LogRules();
                    result.Replay = Replay(you, foe, logSeed, campaign, LogTalent, d, result.Mode);
                }
                if (runLog)
                {
                    LogRules();
                    var run = Run("log", "The battle's numbers", you, foe, count, baseSeed, campaign, LogTalent, sw, result.Notes, e => sample ??= SimWorld.LogOf(e, result.Mode.Length > 0 ? result.Mode : "simulated", "Simulated with the battle's numbers"));
                    result.Runs.Add(run);
                }
                result.SampleLog = sample;
            }
            finally
            {
                SimWorld.UseBalance(data.Balance.ToDictionary(kv => kv.Key, kv => kv.Value), null); // today's rules and talents again
                SimWorld.SetDatabaseTalents(pool);
                SimWorld.ResetCaches();
                UnityEngine.Debug.Sink = null;
            }
        }
        foreach (var e in errors) result.Notes.Add("The engine reported: " + e);
        if (d.Version < 3)
            result.Notes.Add("This log is older than 25 Dec 2026, so battle buffs (Second Wind, Strongest Hero) and a boss's extra turns weren't saved " +
                             "(the simulated battles run without them), and each card starts with the element it had at the end (Prism Shift or Sun's Grace may have changed it).");
        result.ElapsedMs = (int)sw.ElapsedMilliseconds;
        return result;
    }

    static string JsonText(JsonElement v) => v.ValueKind switch
    {
        JsonValueKind.Number => v.GetRawText(),
        JsonValueKind.True => "1",
        JsonValueKind.False => "0",
        JsonValueKind.String => v.GetString() ?? "",
        _ => v.GetRawText(),
    };

    /// <summary>The talents a card started with. Logs before v3 list them after the battle, when Gamble and Mimic may have added
    /// some at the end: then the card keeps as many as its rarity has (at least up to the Gamble / Mimic).</summary>
    static List<string> StartNames(IList<string>? start, IList<TalentData> listed, CardRarity rarity, string who, List<string> notes)
    {
        if (start != null) return start.ToList();
        var names = listed.Select(t => t.Name ?? "").Where(n => n.Length > 0).ToList();
        int adder = listed.ToList().FindLastIndex(t => SimWorld.AddsTalents(t.ClassName ?? ""));
        if (adder < 0) return names;
        int keep = Math.Min(names.Count, Math.Max(adder + 1, SimWorld.TalentSlots(rarity)));
        if (keep < names.Count)
            notes.Add($"{who}: this older log lists talents after the battle; {string.Join(", ", names.Skip(keep))} came from Gamble or Mimic, so the simulation starts without them.");
        return names.Take(keep).ToList();
    }

    SidePlan Plan(SideData s, BattleData d, List<string> notes)
    {
        var plan = new SidePlan { Name = s.Name ?? s.Side ?? "?", Team = s.Team && s.Cards is { Count: > 0 } };
        if (s.Buffs != null)
        {
            plan.SecondWind = s.Buffs.GetValueOrDefault("secondWind");
            plan.StrongestHero = s.Buffs.GetValueOrDefault("strongestHero");
        }
        TalentData? Saved(string name, string? owner) =>
            s.Talents.FirstOrDefault(t => string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase) && (owner == null || string.Equals(t.Owner, owner, StringComparison.OrdinalIgnoreCase)))
            ?? s.Talents.FirstOrDefault(t => string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase));
        if (plan.Team)
        {
            bool bossAlone = s.Cards!.Count == 1 && (d.Mode ?? "").Contains("boss", StringComparison.OrdinalIgnoreCase);
            foreach (var c in s.Cards!)
            {
                var cp = new CardPlan();
                var r = SimWorld.Rarity(c.Rarity ?? s.Rarity ?? "God");
                cp.Card = new SimCard
                {
                    name = c.Name ?? "Card", rarity = r, element = SimWorld.Element(c.StartElement ?? c.Element), hp = c.Hp, atk = c.Atk, def = c.Def, spd = c.Spd,
                    critRate = c.CritRate, critDamage = c.CritDamage, evasion = c.Evasion,
                    actionsPerRound = c.ActionsPerRound ?? (bossAlone ? 3 : 1),
                };
                var listed = c.Talents.Select(n => Saved(n, c.Name) ?? new TalentData { Name = n }).ToList();
                var names = StartNames(c.StartTalents, listed, r, c.Name ?? plan.Name, notes);
                foreach (var n in names) cp.Talents.Add((n, Saved(n, c.Name)));
                plan.Cards.Add(cp);
            }
        }
        else
        {
            var st = s.Start ?? new Dictionary<string, double>();
            var r = SimWorld.Rarity(s.Rarity ?? "God");
            var cp = new CardPlan
            {
                Card = new SimCard
                {
                    name = plan.Name, rarity = r, element = SimWorld.Element(s.StartElement ?? s.Element),
                    hp = (int)st.GetValueOrDefault("maxHp", 1000), atk = (int)st.GetValueOrDefault("atk", 100), def = (int)st.GetValueOrDefault("def", 100),
                    spd = (int)st.GetValueOrDefault("spd", 100), critRate = (int)st.GetValueOrDefault("critRate", 5), critDamage = (int)st.GetValueOrDefault("critDamage", 135),
                    maxMana = (int)st.GetValueOrDefault("maxMana", 100), evasion = (int)st.GetValueOrDefault("evasion", 5), lifesteal = (int)st.GetValueOrDefault("lifesteal", 0),
                    critNow = st.TryGetValue("critNow", out var cn) ? (int)cn : -1,
                },
            };
            var names = StartNames(s.StartTalents, s.Talents, r, plan.Name, notes);
            foreach (var n in names) cp.Talents.Add((n, Saved(n, null)));
            plan.Cards.Add(cp);
        }
        return plan;
    }

    SimSide Describe(SidePlan p)
    {
        var side = new SimSide { Name = p.Name, Team = p.Team };
        foreach (var c in p.Cards)
        {
            side.Cards.Add(new SimCardInfo
            {
                Name = c.Card.name, Rarity = CardStats.RarityName(c.Card.rarity), Element = ElementSystem.DisplayName(c.Card.element),
                Hp = c.Card.hp, Atk = c.Card.atk, Def = c.Card.def, Spd = c.Card.spd, Talents = c.Talents.Select(t => t.name).ToList(),
            });
            foreach (var (name, saved) in c.Talents)
            {
                var cur = (saved?.ClassName != null ? data.FindByClass(saved.ClassName) : null) ?? data.FindByName(name);
                var info = new SimTalentInfo { Name = name, ClassName = cur?.ClassName ?? saved?.ClassName, Owner = p.Team ? c.Card.name : null, InGameNow = cur != null };
                if (cur != null && saved?.Fields != null)
                    foreach (var kv in saved.Fields)
                    {
                        if (!cur.Fields.TryGetValue(kv.Key, out var nowText)) continue;
                        string then = JsonText(kv.Value);
                        if (double.TryParse(then, NumberStyles.Float, Inv, out var a) && double.TryParse(nowText, NumberStyles.Float, Inv, out var b))
                        {
                            if (Math.Abs(a - b) > 1e-4 * Math.Max(1, Math.Abs(a))) info.Changes.Add($"{kv.Key}: {Num(a)} -> {Num(b)}");
                        }
                        else if (!string.Equals(then.Trim('\'', '"'), nowText.Trim('\'', '"'), StringComparison.OrdinalIgnoreCase)) info.Changes.Add($"{kv.Key}: {then} -> {nowText}");
                    }
                side.Talents.Add(info);
            }
        }
        return side;
    }

    static string Num(double v) => v.ToString("0.####", Inv);

    // ------------------------------------------------------------------ running the battles

    CardRuntime Build(SidePlan p, Func<string, TalentData?, Talent?> talentOf)
    {
        var cards = new List<SimCard>();
        foreach (var c in p.Cards)
        {
            var card = new SimCard
            {
                name = c.Card.name, rarity = c.Card.rarity, element = c.Card.element, hp = c.Card.hp, atk = c.Card.atk, def = c.Card.def, spd = c.Card.spd,
                critRate = c.Card.critRate, critDamage = c.Card.critDamage, evasion = c.Card.evasion, maxMana = c.Card.maxMana,
                actionsPerRound = c.Card.actionsPerRound, lifesteal = c.Card.lifesteal, critNow = c.Card.critNow,
            };
            foreach (var (name, saved) in c.Talents)
            {
                var t = talentOf(name, saved);
                if (t != null && !card.talents.Contains(t)) card.talents.Add(t);
            }
            cards.Add(card);
        }
        var rt = p.Team ? SimWorld.Team(p.Name, cards) : SimWorld.Solo(cards[0]);
        rt.secondWindChance = (float)p.SecondWind;
        rt.strongestHeroChance = (float)p.StrongestHero;
        return rt;
    }

    /// <summary>The saved battle again, with its own seed and numbers: the same engine gives the same battle.</summary>
    SimReplay Replay(SidePlan you, SidePlan foe, int seed, bool campaign, Func<string, TalentData?, Talent?> talentOf, BattleData d, string mode)
    {
        UnityEngine.Random.InitState(seed);
        var e = new BattleEngine(Build(you, talentOf), Build(foe, talentOf), seed) { CampaignFloor = campaign };
        e.RunToEnd();
        int EndHp(string side) => (int)((d.Sides.FirstOrDefault(s => s.Side == side)?.End ?? new()).GetValueOrDefault("hp", -1));
        var r = new SimReplay
        {
            Seed = seed, Rounds = e.Round, YouHp = Math.Max(0, e.Player.health), EnemyHp = Math.Max(0, e.Enemy.health),
            Result = e.State == BattleState.PlayerWon ? "VICTORY" : e.State == BattleState.EnemyWon ? "DEFEAT" : "DRAW",
            OriginalYouHp = EndHp("player"), OriginalEnemyHp = EndHp("enemy"),
        };
        string original = (d.Result ?? "").ToUpperInvariant();
        r.Identical = r.Result == original && r.Rounds == d.Rounds && Math.Max(0, r.OriginalYouHp) == r.YouHp && Math.Max(0, r.OriginalEnemyHp) == r.EnemyHp;
        r.Log = SimWorld.LogOf(e, mode.Length > 0 ? mode : "replay", "Replay of your battle");
        return r;
    }

    SimRun Run(string key, string label, SidePlan you, SidePlan foe, int count, int seed, bool campaign, Func<string, TalentData?, Talent?> talentOf,
               Stopwatch sw, List<string> notes, Action<BattleEngine> keepSample)
    {
        var run = new SimRun { Numbers = key, Label = label, MinRounds = int.MaxValue };
        var youDmg = new Dictionary<string, (double sum, bool talent)>();
        var foeDmg = new Dictionary<string, (double sum, bool talent)>();
        double hpLeft = 0, foeHpLeft = 0, rounds = 0;
        int failed = 0;
        for (int i = 0; i < count; i++)
        {
            if (sw.ElapsedMilliseconds > TimeBudgetMs) { notes.Add($"Stopped after {run.Battles} battles ({label}): the server's time limit for one run."); break; }
            BattleEngine e;
            try
            {
                UnityEngine.Random.InitState(seed + i);
                var a = Build(you, talentOf);
                var b = Build(foe, talentOf);
                e = new BattleEngine(a, b, seed + i) { CampaignFloor = campaign };
                e.RunToEnd();
            }
            catch (Exception ex)
            {
                if (failed++ == 0) notes.Add($"A battle failed to run ({label}): {ex.GetType().Name}: {ex.Message}");
                continue;
            }
            run.Battles++;
            if (e.State == BattleState.PlayerWon) { run.Wins++; hpLeft += 100.0 * Math.Max(0, e.Player.health) / Math.Max(1, e.Player.maxHealth); }
            else if (e.State == BattleState.EnemyWon) { run.Losses++; foeHpLeft += 100.0 * Math.Max(0, e.Enemy.health) / Math.Max(1, e.Enemy.maxHealth); }
            else run.Draws++;
            rounds += e.Round;
            run.MinRounds = Math.Min(run.MinRounds, e.Round);
            run.MaxRounds = Math.Max(run.MaxRounds, e.Round);
            foreach (var ev in e.Events)
            {
                if (ev.type != BattleEventType.Damage || ev.amount <= 0 || ev.target == null) continue;
                var into = ev.target == e.Enemy ? youDmg : ev.target == e.Player ? foeDmg : null;
                if (into == null) continue;
                string src = ev.source != null ? ev.source.DisplayName : SourceOfKind(ev.kind);
                into[src] = (into.GetValueOrDefault(src).sum + ev.amount, ev.source != null);
            }
            if (i == 0) keepSample(e);
        }
        int n = Math.Max(1, run.Battles);
        run.WinRate = Math.Round(100.0 * run.Wins / n, 1);
        run.LossRate = Math.Round(100.0 * run.Losses / n, 1);
        run.DrawRate = Math.Round(100.0 * run.Draws / n, 1);
        run.AvgRounds = Math.Round(rounds / n, 1);
        if (run.MinRounds == int.MaxValue) run.MinRounds = 0;
        run.AvgHpLeftWhenWinning = run.Wins > 0 ? Math.Round(hpLeft / run.Wins, 1) : 0;
        run.AvgEnemyHpLeftWhenLosing = run.Losses > 0 ? Math.Round(foeHpLeft / run.Losses, 1) : 0;
        run.YouDamage = Damage(youDmg, n);
        run.EnemyDamage = Damage(foeDmg, n);
        return run;
    }

    static string SourceOfKind(DamageKind k) => k switch
    {
        DamageKind.Normal or DamageKind.Critical => "Normal attacks",
        DamageKind.Burn => "Burn",
        DamageKind.Poison => "Poison",
        DamageKind.Bleed => "Bleed",
        DamageKind.Reflect => "Reflected damage",
        DamageKind.Recoil => "Recoil",
        DamageKind.True => "True damage",
        _ => "Skills",
    };

    static List<SimDamage> Damage(Dictionary<string, (double sum, bool talent)> d, int battles)
    {
        double total = d.Values.Sum(v => v.sum);
        return d.OrderByDescending(kv => kv.Value.sum)
                .Select(kv => new SimDamage { Source = kv.Key, IsTalent = kv.Value.talent, Average = Math.Round(kv.Value.sum / battles), Share = total > 0 ? Math.Round(100 * kv.Value.sum / total, 1) : 0 })
                .ToList();
    }
}
