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
    readonly BattleAnalyzer analyzer;
    readonly object gate = new();
    RankingResult? ranking;
    DateTime rankedAt = DateTime.MinValue;

    public TalentInsights(GameDataService data, TalentMatrix matrix, FloorData floors, BattleAnalyzer analyzer)
    {
        this.data = data;
        this.matrix = matrix;
        this.floors = floors;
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

    RankingResult BuildRanking()
    {
        var names = data.Found ? data.Talents.Select(t => t.Name).ToList() : matrix.Ranked().Select(r => r.Talent).ToList();
        var rows = names.Distinct().Select(n => new RankingRow { Talent = n, Active = Find(n)?.Active ?? false, Series = Find(n)?.Series }).ToList();
        var byName = rows.ToDictionary(r => r.Talent, StringComparer.OrdinalIgnoreCase);

        if (matrix.Found)
        {
            int rank = 0;
            foreach (var (talent, avg) in matrix.Ranked())
            {
                rank++;
                if (byName.TryGetValue(Canon(talent), out var row) && row.MatrixRank == null) { row.MatrixWin = Math.Round(avg, 1); row.MatrixRank = rank; }
            }
        }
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

        int mCount = rows.Count(r => r.MatrixRank != null), fCount = rows.Count(r => r.FloorRank != null);
        double Pct(int? rank, int count) => rank == null ? double.NaN : count <= 1 ? 100 : 100.0 * (count - rank.Value) / (count - 1);
        foreach (var r in rows)
        {
            var parts = new[] { Pct(r.MatrixRank, mCount), Pct(r.FloorRank, fCount) }.Where(p => !double.IsNaN(p)).ToList();
            r.Score = parts.Count == 0 ? -1 : Math.Round(parts.Average(), 1);
        }
        var ordered = rows.OrderByDescending(r => r.Score).ThenByDescending(r => r.MatrixWin ?? 0).ThenBy(r => r.Talent).ToList();
        var scored = ordered.Where(r => r.Score >= 0).ToList();
        for (int i = 0; i < ordered.Count; i++)
        {
            var r = ordered[i];
            r.Rank = i + 1;
            if (r.Score < 0) { r.Tier = "?"; continue; }
            double top = (i + 1.0) / Math.Max(1, scored.Count); // share of ranked talents at or above this one
            r.Tier = top <= 0.10 ? "S" : top <= 0.30 ? "A" : top <= 0.70 ? "B" : top <= 0.90 ? "C" : "D";
        }
        return new RankingResult
        {
            MatrixNote = matrix.Note(), FloorNote = floors.Note(), Rows = ordered,
            TierRule = "Score = the average of the talent's place in the 1v1 matrix (average win rate) and in the floor test (floors cleared), " +
                       "0-100. Tiers by place: S = top 10%, A = next 20%, B = middle 40%, C = next 20%, D = bottom 10%.",
        };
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
            Talent = t, Tier = row?.Tier ?? "?", OverallRank = row?.Score >= 0 ? row.Rank : null, RankedTalents = rank.Rows.Count(r => r.Score >= 0),
            SeriesTalents = string.IsNullOrEmpty(t.Series) ? new() : data.Talents.Where(x => x.Series == t.Series && x.Name != t.Name).Select(x => x.Name).OrderBy(x => x).ToList(),
            MatrixNote = matrix.Note(), FloorNote = floors.Note(),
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
                Talent = talent, Active = Find(talent)?.Active ?? false, Win = win, FloorClear = r?.FloorClear, MatrixWin = r?.MatrixWin,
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
