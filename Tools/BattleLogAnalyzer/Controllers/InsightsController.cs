using BattleLogAnalyzer.Models;
using BattleLogAnalyzer.Services;
using Microsoft.AspNetCore.Mvc;

namespace BattleLogAnalyzer.Controllers;

/// <summary>The 1v1 matrix, talent ranking, talent wiki and floor helper (measured data, no battle log needed).</summary>
[ApiController]
[Route("api")]
[Produces("application/json")]
public class InsightsController : ControllerBase
{
    readonly TalentInsights insights;
    public InsightsController(TalentInsights insights) { this.insights = insights; }

    /// <summary>The whole 1v1 talent matrix: every talent's win % against every other talent, strongest first.</summary>
    /// <remarks>cells[row][col] is the row talent's win % against the column talent (each alone on equal cards).
    /// Made by the bridge command <c>talentmatrix</c>.</remarks>
    [HttpGet("matrix/table")]
    [ProducesResponseType(typeof(MatrixTable), 200)]
    public MatrixTable MatrixTable() => insights.MatrixTable();

    /// <summary>1v1 and 3v3 tier lists by win chance (S 80%+, A 60-80%, B 40-60%, C 20-40%, D under 20%), and every
    /// talent's 1v1, 3v3 and floor-test numbers.</summary>
    /// <remarks>1v1 = the talent matrix (each talent alone against every other on equal cards); 3v3 = the Talent
    /// Balancer's team simulation (the talent's team against random teams).</remarks>
    [HttpGet("ranking")]
    [ProducesResponseType(typeof(RankingResult), 200)]
    public RankingResult Ranking() => insights.Ranking();

    /// <summary>A talent's wiki page: description, numbers, tier, best and worst matchups, floor test, counters.</summary>
    /// <param name="name">Talent name (old names of renamed talents work too), e.g. "Blaze".</param>
    [HttpGet("wiki/{name}")]
    [ProducesResponseType(typeof(TalentWikiPage), 200)]
    [ProducesResponseType(typeof(ProblemDetails), 404)]
    public ActionResult<TalentWikiPage> Wiki(string name) =>
        insights.Wiki(name) is { } page ? page : Problem($"No talent called '{name}'.", statusCode: 404);

    /// <summary>Floor helper: the campaign floor test and every location (how many floors any card / any talent can clear).</summary>
    [HttpGet("floors")]
    [ProducesResponseType(typeof(FloorsOverview), 200)]
    public FloorsOverview Floors() => insights.Overview();

    /// <summary>Floor helper: the floors of one location with the share of talents that clear each.</summary>
    /// <param name="loc">Location number, e.g. 42.</param>
    [HttpGet("floors/{loc:int}")]
    [ProducesResponseType(typeof(List<FloorSummary>), 200)]
    [ProducesResponseType(typeof(ProblemDetails), 404)]
    public ActionResult<List<FloorSummary>> Loc(int loc) =>
        insights.Loc(loc) is { } list ? list : Problem($"LOC {loc} isn't in the floor test.", statusCode: 404);

    /// <summary>Floor helper: which talents to use on one floor.</summary>
    /// <remarks>Every talent clears it = use any card; 80% or more = any talent, but strong stats; otherwise the talents
    /// that clear it, counters to the enemy's talents first. Measured by the bridge command <c>floorsim</c> (each talent
    /// alone on one test card).</remarks>
    /// <param name="loc">Location number, e.g. 42.</param>
    /// <param name="floor">Floor number in that location, e.g. 15.</param>
    [HttpGet("floors/{loc:int}/{floor:int}")]
    [ProducesResponseType(typeof(FloorAdvice), 200)]
    [ProducesResponseType(typeof(ProblemDetails), 404)]
    public ActionResult<FloorAdvice> Floor(int loc, int floor) =>
        insights.Advice(loc, floor) is { } advice ? advice : Problem($"LOC {loc} F{floor} isn't in the floor test.", statusCode: 404);
}
