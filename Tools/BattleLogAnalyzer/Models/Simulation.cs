namespace BattleLogAnalyzer.Models;

/// <summary>POST /api/simulate: re-run a saved battle with the game's real battle engine.</summary>
public class SimulateRequest
{
    /// <summary>The whole battle log (the .txt the game saves; it needs the DATA block, saved since 17 Dec 2026).</summary>
    public string? Text { get; set; }
    /// <summary>How many battles to run (1v1 up to 500, 3v3 up to 200). Default 200 (3v3: 100).</summary>
    public int? Battles { get; set; }
    /// <summary>"now" = today's talent numbers and rules, "log" = the numbers saved in the log, "both" (default) = both, side by side.</summary>
    public string? Numbers { get; set; }
    /// <summary>Optional seed: the same seed gives the same results.</summary>
    public int? Seed { get; set; }
}

/// <summary>The simulated battles: who wins how often, and how.</summary>
public class SimulationResult
{
    public string Mode { get; set; } = "";
    public string? Headline { get; set; }
    /// <summary>What happened in the saved battle: VICTORY, DEFEAT or DRAW.</summary>
    public string OriginalResult { get; set; } = "";
    public int OriginalRounds { get; set; }
    public bool Team { get; set; }
    public SimSide You { get; set; } = new();
    public SimSide Enemy { get; set; } = new();
    /// <summary>One block per set of numbers ("now", "log").</summary>
    public List<SimRun> Runs { get; set; } = new();
    /// <summary>Your battle fought again with its own seed and numbers (logs saved since 25 Dec 2026): it should end exactly the same.</summary>
    public SimReplay? Replay { get; set; }
    /// <summary>A full battle log of one simulated battle (today's numbers when run): open it in the analyzer to replay it.</summary>
    public string? SampleLog { get; set; }
    public List<string> Notes { get; set; } = new();
    public string? GameVersion { get; set; }
    public int ElapsedMs { get; set; }
}

public class SimReplay
{
    public int Seed { get; set; }
    public string Result { get; set; } = "";
    public int Rounds { get; set; }
    public int YouHp { get; set; }
    public int EnemyHp { get; set; }
    public int OriginalYouHp { get; set; }
    public int OriginalEnemyHp { get; set; }
    /// <summary>Same winner, same rounds and the same HP left on both sides as the saved battle.</summary>
    public bool Identical { get; set; }
    /// <summary>The replay as a full battle log.</summary>
    public string? Log { get; set; }
}

public class SimSide
{
    public string Name { get; set; } = "";
    public bool Team { get; set; }
    public List<SimCardInfo> Cards { get; set; } = new();
    public List<SimTalentInfo> Talents { get; set; } = new();
}

public class SimCardInfo
{
    public string Name { get; set; } = "";
    public string? Rarity { get; set; }
    public string? Element { get; set; }
    public int Hp { get; set; }
    public int Atk { get; set; }
    public int Def { get; set; }
    public int Spd { get; set; }
    public List<string> Talents { get; set; } = new();
}

public class SimTalentInfo
{
    public string Name { get; set; } = "";
    public string? ClassName { get; set; }
    public string? Owner { get; set; }
    /// <summary>The talent exists in today's game (false: removed, simulated with the log's numbers only).</summary>
    public bool InGameNow { get; set; }
    /// <summary>Numbers that are different today: "field: then -> now".</summary>
    public List<string> Changes { get; set; } = new();
}

public class SimRun
{
    /// <summary>"now" or "log".</summary>
    public string Numbers { get; set; } = "";
    public string Label { get; set; } = "";
    public int Battles { get; set; }
    public int Wins { get; set; }
    public int Losses { get; set; }
    public int Draws { get; set; }
    public double WinRate { get; set; }
    public double LossRate { get; set; }
    public double DrawRate { get; set; }
    public double AvgRounds { get; set; }
    public int MinRounds { get; set; }
    public int MaxRounds { get; set; }
    /// <summary>Your HP left at the end of the battles you won, in % of max HP.</summary>
    public double AvgHpLeftWhenWinning { get; set; }
    /// <summary>The enemy's HP left at the end of the battles you lost, in %.</summary>
    public double AvgEnemyHpLeftWhenLosing { get; set; }
    /// <summary>Average damage per battle dealt by each source (a talent, or normal attacks / Burn...).</summary>
    public List<SimDamage> YouDamage { get; set; } = new();
    public List<SimDamage> EnemyDamage { get; set; } = new();
}

public class SimDamage
{
    public string Source { get; set; } = "";
    public bool IsTalent { get; set; }
    public double Average { get; set; }
    public double Share { get; set; }
}

/// <summary>A log that can't be simulated (no data block, no cards...): the message is shown as it is.</summary>
public class SimulationException : Exception
{
    public SimulationException(string message) : base(message) { }
}
