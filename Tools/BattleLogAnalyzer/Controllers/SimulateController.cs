using BattleLogAnalyzer.Models;
using BattleLogAnalyzer.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace BattleLogAnalyzer.Controllers;

/// <summary>Battle Simulator: re-run a saved battle many times with the game's own battle engine.</summary>
/// <remarks>Each visitor can run 6 simulations a minute (HTTP 429 after that).</remarks>
[ApiController]
[Route("api")]
[Produces("application/json")]
[EnableRateLimiting("simulate")]
public class SimulateController : ControllerBase
{
    const int MaxChars = 8 * 1024 * 1024;
    readonly SimulatorService sim;
    public SimulateController(SimulatorService sim) { this.sim = sim; }

    /// <summary>Re-run a battle log: the same cards, stats and talents fight again, many times.</summary>
    /// <remarks>
    /// The log needs the DATA block (saved since 17 Dec 2026). Both sides are rebuilt from it (1v1, 3v3, bosses) and fight
    /// with today's talent numbers and rules ("now"), with the numbers saved in the log ("log"), or both, side by side.
    /// 1v1: up to 500 battles, 3v3: up to 200. The same seed gives the same results. The answer carries one simulated
    /// battle as a full battle log, which /api/analyze/text can read.
    /// </remarks>
    /// <param name="request">The log text, how many battles, which numbers and an optional seed.</param>
    /// <response code="200">Win rates, rounds and damage by source.</response>
    /// <response code="400">No log, or a log that can't be rebuilt (no DATA block).</response>
    [HttpPost("simulate")]
    [Consumes("application/json")]
    [ProducesResponseType(typeof(SimulationResult), 200)]
    [ProducesResponseType(typeof(ProblemDetails), 400)]
    public ActionResult<SimulationResult> Simulate([FromBody] SimulateRequest request)
    {
        if (string.IsNullOrWhiteSpace(request?.Text)) return Problem("The log is empty.", statusCode: 400);
        if (request.Text.Length > MaxChars) return Problem("The log is too big (8 MB max).", statusCode: 400);
        try { return sim.Simulate(request.Text, request.Battles, request.Numbers, request.Seed); }
        catch (SimulationException ex) { return Problem(ex.Message, statusCode: 400); }
    }
}
