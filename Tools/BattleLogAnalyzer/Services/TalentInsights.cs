using BattleLogAnalyzer.Models;

namespace BattleLogAnalyzer.Services;

/// <summary>
/// The 1v1 Matrix, Ranking, Talent wiki and Floor helper tabs (Dec 2026): built from the talents as they are now
/// (<see cref="GameDataService"/>), the 1v1 talent matrix (<see cref="TalentMatrix"/>), the campaign floor test
/// (<see cref="FloorData"/>) and the counter table (<see cref="BattleAnalyzer.CountersFor"/>).
/// </summary>
public class TalentInsights
{
    /// <summary>Floor helper: at least this % of talents clear a floor = "any talent, but strong stats".</summary>
    public const double AnyTalentPercent = 80;

    readonly GameDataService data;
    readonly TalentMatrix matrix;
    readonly FloorData floors;
    readonly TeamSimData teams;
    readonly BattleAnalyzer analyzer;
    readonly object gate = new();
    RankingResult? ranking;
    DateTime rankedAt = DateTime.MinValue;

    public TalentInsights(GameDataService data, TalentMatrix matrix, FloorData floors, TeamSimData teams, BattleAnalyzer analyzer)
    {
        this.data = data;
        this.matrix = matrix;
        this.floors = floors;
        this.teams = teams;
        this.analyzer = analyzer;
    }

    public static string Verdict(double passPercent, int passing) =>
        passPercent >= 99.95 ? "any-card" : passPercent >= AnyTalentPercent ? "any-talent" : passing == 0 ? "none" : "pick";

    string Canon(string name) => data.Found ? data.FindByName(name)?.Name ?? name : name;
    CurrentTalent? Find(string name) => data.Found ? data.FindByName(name) : null;

    // ------------------------------------------------------------------ 1v1 matrix

    public MatrixTable MatrixTable()
    {
        if (!matrix.Found) return new MatrixTable { Found = false };
        var (names, averages, cells) = matrix.Table();
        return new MatrixTable
        {
            Found = true, Note = matrix.Note(), BattlesPerPair = matrix.BattlesPerPair, Talents = names, Averages = averages, Cells = cells,
            Kinds = names.Select(n => Find(n) is { } t ? (t.Active ? "A" : "P") : "").ToList(),
        };
    }

    // ------------------------------------------------------------------ ranking

    public RankingResult Ranking()
    {
        lock (gate)
        {
            if (ranking != null && (DateTime.UtcNow - rankedAt).TotalSeconds < 30) return ranking;
            ranking = BuildRanking();
            rankedAt = DateTime.UtcNow;
            return ranking;
        }
    }

    /// <summary>Tiers by win chance (the user's rule): S 80%+, A 60-80%, B 40-60%, C 20-40%, D under 20%.</summary>
    public static readonly TierBand[] Bands =
    {
        new() { Tier = "S", Min = 80, Max = 100, Label = "80%+" },
        new() { Tier = "A", Min = 60, Max = 80, Label = "60-80%" },
        new() { Tier = "B", Min = 40, Max = 60, Label = "40-60%" },
        new() { Tier = "C", Min = 20, Max = 40, Label = "20-40%" },
        new() { Tier = "D", Min = 0, Max = 20, Label = "under 20%" },
    };

    public static string TierOf(double? win) => win is not double w ? "?" : Bands.First(b => w >= b.Min || b.Tier == "D").Tier;

    static string Why(string mode, double win)
    {
        var band = Bands.First(b => b.Tier == TierOf(win));
        string what = mode == "1v1" ? "of its 1v1 battles on average (alone against every other talent, equal cards)" : "of its 3v3 battles (its team against random teams)";
        return $"Tier {band.Tier} in {mode}: wins {win:0.#}% {what}. {band.Tier} = {band.Label}.";
    }

    TierList BuildTierList(string mode, bool found, string? note, List<(string Talent, double WinRate)> ranked)
    {
        var list = new TierList { Mode = mode, Found = found, Note = note };
        var current = data.Found ? data.Talents.Select(t => t.Name).ToHashSet(StringComparer.OrdinalIgnoreCase) : null;
        var entries = ranked.Select(r => (Talent: Canon(r.Talent), r.WinRate))
                            .Where(r => current == null || current.Contains(r.Talent))
                            .GroupBy(r => r.Talent).Select(g => g.First()).ToList();
        int rank = 0;
        var all = entries.Select(e => new TierEntry { Talent = e.Talent, WinRate = Math.Round(e.WinRate, 1), Rank = ++rank, Why = Why(mode, Math.Round(e.WinRate, 1)) }).ToList();
        foreach (var b in Bands)
            list.Groups.Add(new TierGroup { Tier = b.Tier, Label = b.Label, Talents = all.Where(e => TierOf(e.WinRate) == b.Tier).ToList() });
        if (current != null) list.NotMeasured = current.Where(t => !all.Any(e => e.Talent == t)).OrderBy(t => t).ToList();
        return list;
    }

    RankingResult BuildRanking()
    {
        var matrixRanked = matrix.Found ? matrix.Ranked() : new();
        var teamRanked = teams.Found ? teams.Ranked() : new();
        var result = new RankingResult
        {
            Tiers = Bands.ToList(),
            TierRule = "Tiers by win chance: S = 80% or more, A = 60-80%, B = 40-60%, C = 20-40%, D = under 20%.",
            OneVsOne = BuildTierList("1v1", matrix.Found, matrix.Note(), matrixRanked),
            ThreeVsThree = BuildTierList("3v3", teams.Found, teams.Note(), teamRanked),
            FloorNote = floors.Note(),
        };

        var names = data.Found ? data.Talents.Select(t => t.Name).ToList() : matrixRanked.Select(r => r.Talent).ToList();
        var r1 = result.OneVsOne.Groups.SelectMany(g => g.Talents).ToDictionary(e => e.Talent, StringComparer.OrdinalIgnoreCase);
        var r3 = result.ThreeVsThree.Groups.SelectMany(g => g.Talents).ToDictionary(e => e.Talent, StringComparer.OrdinalIgnoreCase);
        var rows = names.Distinct().Select(n =>
        {
            var t = Find(n);
            var row = new RankingRow { Talent = n, Active = t?.Active ?? false, Series = t?.Series, Group = t?.Group };
            if (r1.TryGetValue(n, out var e1))
            {
                row.Win1v1 = e1.WinRate; row.Tier1v1 = TierOf(e1.WinRate); row.Rank1v1 = e1.Rank;
                var all = matrix.Row(n);
                row.Best1v1 = all.Take(3).Select(x => new WinRateItem { Talent = x.Talent, WinRate = Math.Round(x.WinRate, 1) }).ToList();
                row.Worst1v1 = all.AsEnumerable().Reverse().Take(3).Select(x => new WinRateItem { Talent = x.Talent, WinRate = Math.Round(x.WinRate, 1) }).ToList();
            }
            if (r3.TryGetValue(n, out var e3)) { row.Win3v3 = e3.WinRate; row.Tier3v3 = TierOf(e3.WinRate); row.Rank3v3 = e3.Rank; }
            return row;
        }).ToList();

        if (floors.Found)
        {
            int total = floors.Floors.Count;
            var measured = rows.Where(r => floors.WasTested(r.Talent)).Select(r =>
            {
                var lost = floors.LostFloors(r.Talent);
                r.FloorClear = Math.Round(100.0 * (total - lost.Count) / total, 1);
                r.ClearedInARow = lost.Count == 0 ? total : lost[0].Index;
                r.FirstLost = lost.Count == 0 ? null : floors.Floors[lost[0].Index].Name;
                return r;
            }).OrderByDescending(r => r.FloorClear).ThenByDescending(r => r.ClearedInARow).ToList();
            for (int i = 0; i < measured.Count; i++) measured[i].FloorRank = i + 1;
        }
        result.Rows = rows.OrderBy(r => r.Rank1v1 ?? int.MaxValue).ThenBy(r => r.Rank3v3 ?? int.MaxValue).ThenBy(r => r.Talent).ToList();
        return result;
    }

    // ------------------------------------------------------------------ talent wiki

    public TalentWikiPage? Wiki(string name)
    {
        var t = Find(name);
        if (t == null) return null;
        var rank = Ranking();
        var row = rank.Rows.FirstOrDefault(r => r.Talent == t.Name);
        var page = new TalentWikiPage
        {
            Talent = t, Tier1v1 = row?.Tier1v1 ?? "?", Tier3v3 = row?.Tier3v3 ?? "?", Win1v1 = row?.Win1v1, Win3v3 = row?.Win3v3,
            Rank3v3 = row?.Rank3v3, Measured3v3 = rank.Rows.Count(r => r.Rank3v3 != null),
            SeriesTalents = string.IsNullOrEmpty(t.Series) ? new() : data.Talents.Where(x => x.Series == t.Series && x.Name != t.Name).Select(x => x.Name).OrderBy(x => x).ToList(),
            MatrixNote = matrix.Note(), TeamNote = teams.Note(), FloorNote = floors.Note(),
            CounteredBy = analyzer.CountersFor(t.Name),
        };

        if (matrix.Found && matrix.Average(t.Name) is double avg)
        {
            var all = matrix.Row(t.Name);
            var ranked = matrix.Ranked();
            page.Matrix = new WikiMatrix
            {
                Average = Math.Round(avg, 1), Of = ranked.Count,
                Rank = ranked.FindIndex(r => Canon(r.Talent) == t.Name) + 1,
                Best = all.Take(6).Select(x => new WinRateItem { Talent = x.Talent, WinRate = Math.Round(x.WinRate, 1) }).ToList(),
                Worst = all.AsEnumerable().Reverse().Take(6).Select(x => new WinRateItem { Talent = x.Talent, WinRate = Math.Round(x.WinRate, 1) }).ToList(),
            };
        }

        if (floors.Found && floors.WasTested(t.Name) && row?.FloorRank != null)
        {
            var lost = floors.LostFloors(t.Name);
            int total = floors.Floors.Count;
            var lostByLoc = lost.GroupBy(l => floors.Floors[l.Index].Loc).ToDictionary(g => g.Key, g => g.Count());
            page.Floors = new WikiFloors
            {
                Total = total, Cleared = total - lost.Count, Percent = row.FloorClear ?? 0,
                Rank = row.FloorRank.Value, Of = rank.Rows.Count(r => r.FloorRank != null),
                ClearedInARow = row.ClearedInARow ?? 0, FirstLost = row.FirstLost,
                StruggleLocs = lostByLoc.OrderBy(kv => kv.Key).Take(5)
                    .Select(kv => new LocRate { Loc = kv.Key, Percent = Math.Round(100.0 * (floors.InLoc(kv.Key).Count() - kv.Value) / Math.Max(1, floors.InLoc(kv.Key).Count()), 1) }).ToList(),
            };
        }

        // what it answers: enemy talents (counter table) and battle situations
        foreach (var (target, options) in analyzer.AllCounters())
            if (options.FirstOrDefault(o => o.Talent == t.Name) is { } o)
                page.GoodAgainst.Add(new GoodAgainstItem { Target = target, Why = o.Why, MatrixWinRate = o.MatrixWinRate });
        foreach (var (situation, options) in analyzer.SituationCounters())
            if (options.FirstOrDefault(o => o.Talent == t.Name) is { } o)
                page.GoodAgainst.Add(new GoodAgainstItem { Target = situation, Why = o.Why, Situation = true });
        return page;
    }

    // ------------------------------------------------------------------ floor helper

    public FloorsOverview Overview()
    {
        if (!floors.Found) return new FloorsOverview { Found = false };
        var list = new List<LocSummary>();
        foreach (var loc in floors.Locs)
        {
            var fl = floors.InLoc(loc).ToList();
            var pass = fl.Select(f => (f, p: floors.PassPercent(f), v: Verdict(floors.PassPercent(f), floors.Tested.Count - f.Lost.Count))).ToList();
            var hardest = pass.OrderBy(x => x.p).ThenBy(x => x.f.Floor).First();
            list.Add(new LocSummary
            {
                Loc = loc, Floors = fl.Count, AvgPass = Math.Round(pass.Average(x => x.p), 1), MinPass = Math.Round(hardest.p, 1), Hardest = hardest.f.Name,
                AnyCard = pass.Count(x => x.v == "any-card"), AnyTalent = pass.Count(x => x.v == "any-talent"),
                Pick = pass.Count(x => x.v == "pick"), None = pass.Count(x => x.v == "none"),
            });
        }
        return new FloorsOverview { Found = true, Note = floors.Note(), Card = floors.Card, Tested = floors.Tested.Count, Locs = list };
    }

    public List<FloorSummary>? Loc(int loc)
    {
        var fl = floors.InLoc(loc).ToList();
        if (fl.Count == 0) return null;
        return fl.Select(f =>
        {
            double p = floors.PassPercent(f);
            return new FloorSummary
            {
                Floor = f.Floor, Enemy = f.Enemy, Element = f.Element, EnemyTalents = f.EnemyTalents, PassPercent = Math.Round(p, 1),
                Verdict = Verdict(p, floors.Passing(f).Count),
            };
        }).ToList();
    }

    public FloorAdvice? Advice(int loc, int floor)
    {
        var f = floors.Get(loc, floor);
        if (f == null) return null;
        var passing = floors.Passing(f);
        int tested = floors.Tested.Count;
        double pass = floors.PassPercent(f);
        string verdict = Verdict(pass, passing.Count);
        var rank = Ranking().Rows.ToDictionary(r => r.Talent, StringComparer.OrdinalIgnoreCase);

        // counters to the enemy's talents (counter table + measured), and whether each one clears this floor
        var counters = new List<FloorCounter>();
        var counterWhy = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var et in f.EnemyTalents.Distinct())
            foreach (var o in analyzer.CountersFor(et).Take(5))
            {
                bool? clears = o.Kind == "element" || !floors.WasTested(o.Talent) ? null : !f.Lost.ContainsKey(o.Talent);
                counters.Add(new FloorCounter { Against = et, Talent = o.Talent, Kind = o.Kind, Why = o.Why, Clears = clears });
                if (o.Kind != "element") counterWhy.TryAdd(o.Talent, $"counters {et}: {o.Why}");
            }

        FloorPick Pick(string talent, double? win)
        {
            rank.TryGetValue(talent, out var r);
            return new FloorPick
            {
                Talent = talent, Active = Find(talent)?.Active ?? false, Win = win, FloorClear = r?.FloorClear, MatrixWin = r?.Win1v1,
                Counter = counterWhy.ContainsKey(talent), Why = counterWhy.GetValueOrDefault(talent),
            };
        }
        var picks = passing.Select(t => Pick(t, null)).OrderByDescending(p => p.Counter).ThenByDescending(p => p.FloorClear ?? 0).ThenByDescending(p => p.MatrixWin ?? 0).ToList();
        var close = f.Lost.Where(kv => floors.WasTested(kv.Key)).OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key).Select(kv => Pick(kv.Key, kv.Value)).ToList();
        int showPicks = verdict == "pick" ? 12 : 8, showClose = verdict == "any-talent" ? 20 : 8;

        string card = floors.Card is { Length: > 0 } c ? $"the test card ({c})" : "the test card";
        int k = passing.Count;
        var (headline, detail) = verdict switch
        {
            "any-card" => ("Use any card.", $"All {tested} talents tested cleared this floor alone on {card}. The talent doesn't matter here."),
            "any-talent" => ("Use any talent, but bring strong stats.",
                $"{pass:0}% of the talents ({k} of {tested}) cleared it alone on {card}, so your card's stats (rarity, Roll, God Orbs, buffs) matter more than its talent." +
                (close.Count > 0 ? $" Only {close.Count} talent{(close.Count == 1 ? "" : "s")} struggled (listed below)." : "")),
            "none" => ("No talent clears it alone on the test card.",
                $"Every one of the {tested} talents won under half of its battles here on {card}. You need stronger stats than that card, or two talents that work together. The closest tries are below."),
            _ => ($"Pick your talent: only {pass:0}% clear it.",
                $"{k} of {tested} talents cleared it alone on {card}. The best picks are below: counters to the enemy's talents first, then the strongest talents in the campaign."),
        };

        int idx = f.Index;
        var all = floors.Floors;
        return new FloorAdvice
        {
            Name = f.Name, Loc = f.Loc, Floor = f.Floor, Enemy = f.Enemy, EnemyTalents = f.EnemyTalents, Element = f.Element,
            Hp = f.Hp, Atk = f.Atk, Def = f.Def, Spd = f.Spd,
            Passing = k, Tested = tested, PassPercent = Math.Round(pass, 1), Verdict = verdict, Headline = headline, Detail = detail,
            Picks = picks.Take(showPicks).ToList(), MorePicks = Math.Max(0, picks.Count - showPicks),
            Close = close.Take(showClose).ToList(), MoreClose = Math.Max(0, close.Count - showClose),
            Counters = counters, ElementTip = ElementTip(f.Element), StatTips = StatTips(f),
            Card = floors.Card, CardHp = floors.CardHp, CardStat = floors.CardStat, TestNote = floors.Note(),
            PrevLoc = idx > 0 ? all[idx - 1].Loc : null, PrevFloor = idx > 0 ? all[idx - 1].Floor : null,
            NextLoc = idx + 1 < all.Count ? all[idx + 1].Loc : null, NextFloor = idx + 1 < all.Count ? all[idx + 1].Floor : null,
        };
    }

    /// <summary>The elements that hit the enemy's element hardest while taking the least back, and the ones to avoid.</summary>
    public static ElementAdvice ElementTip(string enemy)
    {
        enemy = ElementChart.Clean(enemy);
        var scored = ElementChart.All.Select(e => (e, deal: ElementChart.Multiplier(e, enemy), take: ElementChart.Multiplier(enemy, e)))
                                     .Select(x => (x.e, x.deal, x.take, ratio: x.deal / Math.Max(0.01, x.take))).ToList();
        double best = scored.Max(x => x.ratio);
        var tip = new ElementAdvice { Enemy = enemy };
        if (best > 1.0001)
            tip.Best = scored.Where(x => Math.Abs(x.ratio - best) < 0.0001).Select(x => x.e).ToList();
        tip.Avoid = scored.Where(x => x.ratio < 0.9999).OrderBy(x => x.ratio).Select(x => x.e).ToList();
        var b = tip.Best.Count > 0 ? scored.First(x => x.e == tip.Best[0]) : default;
        tip.Text = tip.Best.Count == 0
            ? $"No element has an edge against a {enemy} enemy."
            : $"{string.Join(" or ", tip.Best)}: deals x{b.deal:0.###} to {enemy} and takes x{b.take:0.###} back." +
              (tip.Avoid.Count > 0 ? $" Avoid {string.Join(", ", tip.Avoid)}." : "");
        return tip;
    }

    List<string> StatTips(SimFloor f)
    {
        var tips = new List<string>();
        int? stat = floors.CardStat, hp = floors.CardHp;
        if (stat is not int s || hp is not int h) return tips;
        if (f.Spd > s * 1.15) tips.Add($"It's faster than the test card (SPD {f.Spd} vs {s}), so it attacks first.");
        if (f.Atk > s * 1.2) tips.Add($"It hits hard (ATK {f.Atk} vs {s}): more HP or DEF helps.");
        if (f.Def > s * 1.2) tips.Add($"High DEF ({f.Def} vs {s}): more ATK, or damage that ignores DEF, helps.");
        if (f.Hp > h * 1.5) tips.Add($"Lots of HP ({f.Hp} vs {h}): a long fight, so healing or damage over time help.");
        if (tips.Count == 0 && f.Atk <= s && f.Def <= s && f.Spd <= s && f.Hp <= h) tips.Add($"All its stats are at or below the test card's (HP {h}, ATK/DEF/SPD {s}).");
        return tips;
    }
}
