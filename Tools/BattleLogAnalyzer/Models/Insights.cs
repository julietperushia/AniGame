namespace BattleLogAnalyzer.Models;

// Models for the 1v1 Matrix, Ranking, Talent wiki and Floor helper tabs (Dec 2026).

/// <summary>GET /api/matrix/table: the whole 1v1 talent matrix.</summary>
public class MatrixTable
{
    public bool Found { get; set; }
    public string? Note { get; set; }
    public int? BattlesPerPair { get; set; }
    /// <summary>Talents, strongest first (by average win rate).</summary>
    public List<string> Talents { get; set; } = new();
    public List<double> Averages { get; set; } = new();
    /// <summary>"A" (active), "P" (passive) or "" (no longer in the game), per talent.</summary>
    public List<string> Kinds { get; set; } = new();
    /// <summary>cells[row][col]: the row talent's win % against the column talent (null = not measured / itself).</summary>
    public double?[][] Cells { get; set; } = Array.Empty<double?[]>();
}

/// <summary>GET /api/ranking.</summary>
public class RankingResult
{
    public string? MatrixNote { get; set; }
    public string? FloorNote { get; set; }
    public string TierRule { get; set; } = "";
    public List<RankingRow> Rows { get; set; } = new();
}

public class RankingRow
{
    public int Rank { get; set; }
    public string Talent { get; set; } = "";
    public bool Active { get; set; }
    public string? Series { get; set; }
    /// <summary>S, A, B, C, D (or "?" when the talent isn't measured yet).</summary>
    public string Tier { get; set; } = "?";
    /// <summary>Average 1v1 win % against every other talent (talent matrix).</summary>
    public double? MatrixWin { get; set; }
    public int? MatrixRank { get; set; }
    /// <summary>% of campaign floors cleared alone on the floor test card.</summary>
    public double? FloorClear { get; set; }
    public int? FloorRank { get; set; }
    public int? ClearedInARow { get; set; }
    public string? FirstLost { get; set; }
    /// <summary>0-100: the average of its matrix and floor percentiles.</summary>
    public double Score { get; set; }
}

/// <summary>GET /api/wiki/{talent}: everything known about one talent.</summary>
public class TalentWikiPage
{
    public CurrentTalent Talent { get; set; } = new();
    public string Tier { get; set; } = "?";
    public int? OverallRank { get; set; }
    public int RankedTalents { get; set; }
    public List<string> SeriesTalents { get; set; } = new();
    public WikiMatrix? Matrix { get; set; }
    public WikiFloors? Floors { get; set; }
    public List<CounterOption> CounteredBy { get; set; } = new();
    public List<GoodAgainstItem> GoodAgainst { get; set; } = new();
    public string? MatrixNote { get; set; }
    public string? FloorNote { get; set; }
}

public class WikiMatrix
{
    public int Rank { get; set; }
    public int Of { get; set; }
    public double Average { get; set; }
    public List<WinRateItem> Best { get; set; } = new();
    public List<WinRateItem> Worst { get; set; } = new();
}

public class WinRateItem
{
    public string Talent { get; set; } = "";
    public double WinRate { get; set; }
}

public class WikiFloors
{
    public int Cleared { get; set; }
    public int Total { get; set; }
    public double Percent { get; set; }
    public int Rank { get; set; }
    public int Of { get; set; }
    public int ClearedInARow { get; set; }
    public string? FirstLost { get; set; }
    /// <summary>The first locations (campaign order) where it doesn't clear every floor, with the % it clears there.</summary>
    public List<LocRate> StruggleLocs { get; set; } = new();
}

public class LocRate
{
    public int Loc { get; set; }
    public double Percent { get; set; }
}

public class GoodAgainstItem
{
    /// <summary>An enemy talent, or a battle situation ("A faster enemy").</summary>
    public string Target { get; set; } = "";
    public string Why { get; set; } = "";
    public bool Situation { get; set; }
    public double? MatrixWinRate { get; set; }
}

/// <summary>GET /api/floors: the floor test and every location.</summary>
public class FloorsOverview
{
    public bool Found { get; set; }
    public string? Note { get; set; }
    public string? Card { get; set; }
    public int Tested { get; set; }
    public List<LocSummary> Locs { get; set; } = new();
}

public class LocSummary
{
    public int Loc { get; set; }
    public int Floors { get; set; }
    public double AvgPass { get; set; }
    public double MinPass { get; set; }
    public string? Hardest { get; set; }
    /// <summary>Floors by verdict: any card / any talent with good stats / pick a talent / nothing clears alone.</summary>
    public int AnyCard { get; set; }
    public int AnyTalent { get; set; }
    public int Pick { get; set; }
    public int None { get; set; }
}

/// <summary>GET /api/floors/{loc}: the floors of one location.</summary>
public class FloorSummary
{
    public int Floor { get; set; }
    public string Enemy { get; set; } = "";
    public string Element { get; set; } = "";
    public List<string> EnemyTalents { get; set; } = new();
    public double PassPercent { get; set; }
    /// <summary>"any-card" (100%), "any-talent" (80%+), "pick" or "none" (no talent clears it alone).</summary>
    public string Verdict { get; set; } = "";
}

/// <summary>GET /api/floors/{loc}/{floor}: which talents to use on one floor.</summary>
public class FloorAdvice
{
    public string Name { get; set; } = "";
    public int Loc { get; set; }
    public int Floor { get; set; }
    public string Enemy { get; set; } = "";
    public List<string> EnemyTalents { get; set; } = new();
    public string Element { get; set; } = "";
    public int Hp { get; set; }
    public int Atk { get; set; }
    public int Def { get; set; }
    public int Spd { get; set; }
    public int Passing { get; set; }
    public int Tested { get; set; }
    public double PassPercent { get; set; }
    /// <summary>"any-card" (100% of talents clear it), "any-talent" (80%+: stats matter more), "pick" or "none".</summary>
    public string Verdict { get; set; } = "";
    public string Headline { get; set; } = "";
    public string Detail { get; set; } = "";
    /// <summary>Talents that clear it: counters to the enemy's talents first, then the strongest in the campaign.</summary>
    public List<FloorPick> Picks { get; set; } = new();
    public int MorePicks { get; set; }
    /// <summary>Talents that don't clear it, closest first (their win % here).</summary>
    public List<FloorPick> Close { get; set; } = new();
    public int MoreClose { get; set; }
    public List<FloorCounter> Counters { get; set; } = new();
    public ElementAdvice? ElementTip { get; set; }
    public List<string> StatTips { get; set; } = new();
    public string? Card { get; set; }
    public int? CardHp { get; set; }
    public int? CardStat { get; set; }
    public string? TestNote { get; set; }
    public int? PrevLoc { get; set; }
    public int? PrevFloor { get; set; }
    public int? NextLoc { get; set; }
    public int? NextFloor { get; set; }
}

public class FloorPick
{
    public string Talent { get; set; } = "";
    public bool Active { get; set; }
    /// <summary>Its win % on this floor (only known for talents that don't clear it).</summary>
    public double? Win { get; set; }
    /// <summary>% of all campaign floors it clears.</summary>
    public double? FloorClear { get; set; }
    public double? MatrixWin { get; set; }
    /// <summary>It counters one of the enemy's talents (counter table).</summary>
    public bool Counter { get; set; }
    public string? Why { get; set; }
}

public class FloorCounter
{
    public string Against { get; set; } = "";
    public string Talent { get; set; } = "";
    public string Kind { get; set; } = "";
    public string Why { get; set; } = "";
    /// <summary>Did it clear this floor in the floor test (null = not tested, or an element).</summary>
    public bool? Clears { get; set; }
}

public class ElementAdvice
{
    public string Enemy { get; set; } = "";
    public List<string> Best { get; set; } = new();
    public List<string> Avoid { get; set; } = new();
    public string Text { get; set; } = "";
}
