using BattleLogAnalyzer.Models;
using BattleLogAnalyzer.Services;
using Microsoft.AspNetCore.Mvc;

namespace BattleLogAnalyzer.Controllers;

/// <summary>The AniGame game data as it is now, read straight from the Unity project.</summary>
[ApiController]
[Route("api")]
[Produces("application/json")]
public class GameDataController : ControllerBase
{
    readonly GameDataService data;
    readonly BattleAnalyzer analyzer;
    readonly TalentMatrix matrix;
    public GameDataController(GameDataService data, BattleAnalyzer analyzer, TalentMatrix matrix) { this.data = data; this.analyzer = analyzer; this.matrix = matrix; }

    /// <summary>Is the AniGame project found, and how many talents does it have?</summary>
    [HttpGet("status")]
    [ProducesResponseType(typeof(StatusInfo), 200)]
    public StatusInfo Status() => new()
    {
        ProjectPath = data.ProjectPath, ProjectFound = data.Found, GameVersion = data.GameVersion,
        Talents = data.Talents.Count, ActiveTalents = data.Talents.Count(t => t.Active), Text = data.StatusText(),
        UnknownCounterNames = analyzer.UnknownCounterNames(),
        SimulatorTalents = data.Talents.Count(t => AniGameSim.SimWorld.TalentClass(t.ClassName) != null),
    };

    /// <summary>All talents now, with every number (optionally filtered).</summary>
    /// <param name="search">Part of a name, class, series or group (optional).</param>
    /// <param name="series">Only this series, e.g. "Lunar Phase" (optional).</param>
    /// <param name="active">true = active talents only, false = passives only (optional).</param>
    [HttpGet("talents")]
    [ProducesResponseType(typeof(List<CurrentTalent>), 200)]
    public IEnumerable<CurrentTalent> Talents([FromQuery] string? search, [FromQuery] string? series, [FromQuery] bool? active)
    {
        IEnumerable<CurrentTalent> list = data.Talents;
        if (!string.IsNullOrWhiteSpace(search))
        {
            string s = search.Trim();
            list = list.Where(t => t.Name.Contains(s, StringComparison.OrdinalIgnoreCase) || t.ClassName.Contains(s, StringComparison.OrdinalIgnoreCase)
                                || (t.Series?.Contains(s, StringComparison.OrdinalIgnoreCase) ?? false) || (t.Group?.Contains(s, StringComparison.OrdinalIgnoreCase) ?? false));
        }
        if (!string.IsNullOrWhiteSpace(series)) list = list.Where(t => string.Equals(t.Series, series.Trim(), StringComparison.OrdinalIgnoreCase));
        if (active.HasValue) list = list.Where(t => t.Active == active.Value);
        return list.OrderBy(t => t.Name);
    }

    /// <summary>One talent now, by name or class (old names of renamed talents work too).</summary>
    /// <param name="name">e.g. "Knight", "Thief" or "ThiefTalent".</param>
    [HttpGet("talents/{name}")]
    [ProducesResponseType(typeof(CurrentTalent), 200)]
    [ProducesResponseType(typeof(ProblemDetails), 404)]
    public ActionResult<CurrentTalent> Talent(string name)
    {
        var t = data.FindByName(name) ?? data.FindByClass(name);
        if (t == null) return Problem($"No talent called '{name}'.", statusCode: 404);
        return t;
    }

    /// <summary>The talent series now and their talents.</summary>
    [HttpGet("series")]
    [ProducesResponseType(typeof(Dictionary<string, List<string>>), 200)]
    public Dictionary<string, List<string>> Series() =>
        data.Talents.Where(t => !string.IsNullOrEmpty(t.Series))
            .GroupBy(t => t.Series!)
            .OrderBy(g => g.Key)
            .ToDictionary(g => g.Key, g => g.Select(t => t.Name).OrderBy(n => n).ToList());

    /// <summary>Every talent that can be countered, with the talents (or element) that answer it.</summary>
    /// <remarks>The same table the analysis uses for its counter suggestions. Names are current talent names.</remarks>
    [HttpGet("counters")]
    [ProducesResponseType(typeof(Dictionary<string, List<CounterOption>>), 200)]
    public Dictionary<string, List<CounterOption>> Counters() => analyzer.AllCounters();

    /// <summary>Battle situations (higher enemy ATK, lots of healing, lost turns...) and the talents that answer them.</summary>
    /// <remarks>The analysis checks these against each battle (stat gaps, damage types, misses, result).</remarks>
    [HttpGet("counters/situations")]
    [ProducesResponseType(typeof(Dictionary<string, List<CounterOption>>), 200)]
    public Dictionary<string, List<CounterOption>> Situations() => analyzer.SituationCounters();

    /// <summary>Check the counter table against the 1v1 talent matrix: weak entries first.</summary>
    /// <remarks>Uses the newest talent matrix (bridge <c>talentmatrix</c>); "weak" = the counter wins under 45% against the
    /// talent when each is alone on equal cards. A counter can still help in a full build even when this is low.</remarks>
    [HttpGet("counters/check")]
    [ProducesResponseType(typeof(List<CounterCheck>), 200)]
    public ActionResult<List<CounterCheck>> Check()
    {
        if (!matrix.Found) return Problem("No talent matrix found (run the bridge command talentmatrix, or add data/talent_matrix.csv).", statusCode: 404);
        return analyzer.CheckCounters();
    }

    /// <summary>The 1v1 talent matrix in use (date, talents, battles per pair).</summary>
    [HttpGet("matrix")]
    [ProducesResponseType(typeof(MatrixInfo), 200)]
    public MatrixInfo Matrix() => new() { Found = matrix.Found, Note = matrix.Note(), BattlesPerPair = matrix.BattlesPerPair, Talents = matrix.TalentCount, Reliable = matrix.Reliable };

    /// <summary>Measured 1v1 win rate of talent a against talent b (each alone on equal cards).</summary>
    [HttpGet("matrix/{a}/{b}")]
    [ProducesResponseType(typeof(double), 200)]
    [ProducesResponseType(typeof(ProblemDetails), 404)]
    public ActionResult<double> MatrixPair(string a, string b) =>
        matrix.WinRate(a, b) is double wr ? wr : Problem($"No measured win rate for {a} vs {b}.", statusCode: 404);

    /// <summary>How to counter one talent.</summary>
    /// <param name="talent">e.g. "Regeneration", "Evasion", "Heatwave" (old names of renamed talents work too).</param>
    [HttpGet("counters/{talent}")]
    [ProducesResponseType(typeof(List<CounterOption>), 200)]
    [ProducesResponseType(typeof(ProblemDetails), 404)]
    public ActionResult<List<CounterOption>> CountersFor(string talent)
    {
        var list = analyzer.CountersFor(talent);
        if (list.Count == 0) return Problem($"No counters listed for '{talent}'.", statusCode: 404);
        return list;
    }

    /// <summary>The GameBalance rules now (GameBalance.asset).</summary>
    [HttpGet("rules")]
    [ProducesResponseType(typeof(Dictionary<string, string>), 200)]
    public IReadOnlyDictionary<string, string> Rules() => data.Balance;

    /// <summary>The element chart: how much an attacker's element hits a defender's.</summary>
    /// <param name="attacker">Optional: only this attacking element.</param>
    [HttpGet("elements")]
    [ProducesResponseType(typeof(Dictionary<string, Dictionary<string, double>>), 200)]
    public Dictionary<string, Dictionary<string, double>> Elements([FromQuery] string? attacker)
    {
        var from = string.IsNullOrWhiteSpace(attacker) ? ElementChart.All : new[] { ElementChart.Clean(attacker) };
        return from.ToDictionary(a => a, a => ElementChart.All.ToDictionary(d => d, d => ElementChart.Multiplier(a, d)));
    }
}

/// <summary>GET /api/status.</summary>
public class StatusInfo
{
    public string ProjectPath { get; set; } = "";
    public bool ProjectFound { get; set; }
    public string? GameVersion { get; set; }
    public int Talents { get; set; }
    public int ActiveTalents { get; set; }
    public string Text { get; set; } = "";
    /// <summary>Names in the counter table that aren't talents any more (should be empty; fix Services/CounterBook.cs).</summary>
    public List<string> UnknownCounterNames { get; set; } = new();
    /// <summary>Talents the Battle Simulator can build (their class is in the game code it runs); should equal Talents.</summary>
    public int SimulatorTalents { get; set; }
}

/// <summary>GET /api/matrix.</summary>
public class MatrixInfo
{
    public bool Found { get; set; }
    public string? Note { get; set; }
    public int? BattlesPerPair { get; set; }
    public int Talents { get; set; }
    /// <summary>Enough battles per pair to rank counters with.</summary>
    public bool Reliable { get; set; }
}
