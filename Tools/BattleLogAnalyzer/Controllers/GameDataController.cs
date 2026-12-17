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
    public GameDataController(GameDataService data) { this.data = data; }

    /// <summary>Is the AniGame project found, and how many talents does it have?</summary>
    [HttpGet("status")]
    [ProducesResponseType(typeof(StatusInfo), 200)]
    public StatusInfo Status() => new()
    {
        ProjectPath = data.ProjectPath, ProjectFound = data.Found, GameVersion = data.GameVersion,
        Talents = data.Talents.Count, ActiveTalents = data.Talents.Count(t => t.Active), Text = data.StatusText(),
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
}
