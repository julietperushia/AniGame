namespace BattleLogAnalyzer.Models;

/// <summary>Why a battle was won or lost: the result of POST /api/analyze.</summary>
public class AnalysisResult
{
    /// <summary>VICTORY, DEFEAT or DRAW (the player's side).</summary>
    public string Result { get; set; } = "";
    public string? Headline { get; set; }
    public string? Mode { get; set; }
    public string? SavedAt { get; set; }
    public string? GameVersion { get; set; }
    public int Rounds { get; set; }
    /// <summary>True when the log has the DATA block (saved by the game since 17 Dec 2026): exact events, stats and talent numbers.
    /// Older logs are read from their text only (less precise).</summary>
    public bool HasDataBlock { get; set; }
    /// <summary>One-sentence summary.</summary>
    public string Verdict { get; set; } = "";
    /// <summary>The factors that decided the battle, most important first.</summary>
    public List<Reason> Reasons { get; set; } = new();
    public SideReport You { get; set; } = new();
    public SideReport Enemy { get; set; } = new();
    /// <summary>HP of both sides at the end of every round.</summary>
    public List<RoundPoint> Timeline { get; set; } = new();
    public TurningPoint? TurningPoint { get; set; }
    public List<Suggestion> Suggestions { get; set; } = new();
    /// <summary>For each enemy talent that can be countered: the talents (or element) that answer it.</summary>
    public List<CounterplayEntry> Counterplay { get; set; } = new();
    /// <summary>What changed in the game data (talent numbers, rules) between this battle and now.</summary>
    public DataChanges Changes { get; set; } = new();
    public SeriesReport? Series { get; set; }
    public List<string> Warnings { get; set; } = new();
}

public class Reason
{
    public string Category { get; set; } = "";
    public string Title { get; set; } = "";
    public string Detail { get; set; } = "";
    /// <summary>"you", "enemy" or "none".</summary>
    public string Favors { get; set; } = "none";
    /// <summary>How much this decided the battle (higher = more).</summary>
    public double Weight { get; set; }
}

public class SideReport
{
    public string Name { get; set; } = "";
    public bool Team { get; set; }
    public string? Rarity { get; set; }
    public List<string> Elements { get; set; } = new();
    public Dictionary<string, double> Stats { get; set; } = new();
    public int EndHp { get; set; }
    public int MaxHp { get; set; }
    public double EndHpPercent { get; set; }
    public List<CardReport> Cards { get; set; } = new();
    public List<TalentReport> Talents { get; set; } = new();
    public int DamageDealt { get; set; }
    public int DamageTaken { get; set; }
    public Dictionary<string, int> DamageByKind { get; set; } = new();
    public int SelfDamage { get; set; }
    public int Healing { get; set; }
    public int Attacks { get; set; }
    public int Crits { get; set; }
    public double CritRate { get; set; }
    /// <summary>This side's attacks that the enemy dodged or that missed.</summary>
    public int AttacksAvoided { get; set; }
    /// <summary>Enemy attacks this side dodged.</summary>
    public int Dodges { get; set; }
    public Dictionary<string, int> Skills { get; set; } = new();
    public Dictionary<string, int> TurnsSkipped { get; set; } = new();
    public Hit? BiggestHit { get; set; }
    /// <summary>Average element multiplier of this side's attacks (1 = neutral, 1.25 = super effective).</summary>
    public double AverageElement { get; set; } = 1;
    public double DamagePerRound { get; set; }
}

public class CardReport
{
    public string Name { get; set; } = "";
    public string? Rarity { get; set; }
    public string? Element { get; set; }
    public Dictionary<string, int> Stats { get; set; } = new();
    public List<string> Talents { get; set; } = new();
}

public class TalentReport
{
    public string Name { get; set; } = "";
    public string? ClassName { get; set; }
    public bool Active { get; set; }
    public string? Series { get; set; }
    public string? Group { get; set; }
    public string? Owner { get; set; }
    public double Power { get; set; }
    public string? Description { get; set; }
    /// <summary>How often the battle log shows it working ("[Name] ..." lines, casts).</summary>
    public int Triggers { get; set; }
    /// <summary>"same", "changed", "renamed", "removed" or "unknown" (no current data).</summary>
    public string DataStatus { get; set; } = "unknown";
}

public class Hit
{
    public int Amount { get; set; }
    public int Round { get; set; }
    public string? Kind { get; set; }
    public string? Text { get; set; }
}

public class RoundPoint
{
    public int Round { get; set; }
    public double YouHpPercent { get; set; }
    public double EnemyHpPercent { get; set; }
    public int YouDamage { get; set; }
    public int EnemyDamage { get; set; }
}

public class TurningPoint
{
    public int Round { get; set; }
    public string Detail { get; set; } = "";
}

public class Suggestion
{
    /// <summary>"element", "talent", "stat" or "play".</summary>
    public string Kind { get; set; } = "";
    public string Title { get; set; } = "";
    public string Detail { get; set; } = "";
    /// <summary>For a talent: its current name.</summary>
    public string? Talent { get; set; }
    /// <summary>What it answers: enemy talents and things that happened ("its higher ATK", "Regeneration"...).</summary>
    public List<string>? Answers { get; set; }
    /// <summary>For a talent: the start of its current description.</summary>
    public string? Description { get; set; }
    /// <summary>For a talent: how strongly it fits this battle (higher = better).</summary>
    public double? Score { get; set; }
}

/// <summary>One enemy talent and how to counter it.</summary>
public class CounterplayEntry
{
    public string Talent { get; set; } = "";
    public string? Series { get; set; }
    /// <summary>How often it worked in this battle.</summary>
    public int Triggers { get; set; }
    public List<CounterOption> Options { get; set; } = new();
}

/// <summary>A talent (or an element) that answers another talent.</summary>
public class CounterOption
{
    public string Talent { get; set; } = "";
    /// <summary>"active", "passive" or "element".</summary>
    public string Kind { get; set; } = "";
    public string Why { get; set; } = "";
    /// <summary>In an analysis: true when your side already has it.</summary>
    public bool YouHave { get; set; }
}

public class DataChanges
{
    public bool CurrentDataFound { get; set; }
    public string Note { get; set; } = "";
    public List<TalentChange> Talents { get; set; } = new();
    public List<FieldChange> Rules { get; set; } = new();
}

public class TalentChange
{
    public string Side { get; set; } = "";
    public string Talent { get; set; } = "";
    public string? ClassName { get; set; }
    /// <summary>"changed", "renamed", "removed" or "same".</summary>
    public string Status { get; set; } = "";
    public string? NowName { get; set; }
    /// <summary>"likely nerfed", "likely buffed", "mixed" or "changed".</summary>
    public string? Summary { get; set; }
    public List<FieldChange> Fields { get; set; } = new();
}

public class FieldChange
{
    public string Field { get; set; } = "";
    public string Then { get; set; } = "";
    public string Now { get; set; } = "";
    /// <summary>"higher", "lower" or "changed".</summary>
    public string Direction { get; set; } = "";
    /// <summary>"buff", "nerf" or "?" (a guess from the field's name).</summary>
    public string Effect { get; set; } = "?";
}

public class SeriesReport
{
    public List<string> Notes { get; set; } = new();
}

/// <summary>POST /api/compare: what changed between two saved battles (talent numbers, rules, result).</summary>
public class ComparisonResult
{
    public string? OlderSavedAt { get; set; }
    public string? NewerSavedAt { get; set; }
    public string? OlderResult { get; set; }
    public string? NewerResult { get; set; }
    public List<TalentChange> Talents { get; set; } = new();
    public List<FieldChange> Rules { get; set; } = new();
    public List<string> Notes { get; set; } = new();
}

/// <summary>A talent as it is in the AniGame project now (its asset).</summary>
public class CurrentTalent
{
    public string Name { get; set; } = "";
    public string ClassName { get; set; } = "";
    public bool Active { get; set; }
    public string? Series { get; set; }
    public string? Group { get; set; }
    public string? Description { get; set; }
    public Dictionary<string, string> Fields { get; set; } = new();
}
