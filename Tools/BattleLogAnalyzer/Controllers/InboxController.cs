using BattleLogAnalyzer.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace BattleLogAnalyzer.Controllers;

/// <summary>Hand-off from the game: ANALYZE IN BROWSER posts the battle log here and opens the page on it.</summary>
/// <remarks>Logs are kept in memory for 1 hour, then deleted. Nothing is written to disk.</remarks>
[ApiController]
[Route("api/inbox")]
[Produces("application/json")]
[EnableRateLimiting("analyze")]
public class InboxController : ControllerBase
{
    const int MaxChars = 8 * 1024 * 1024;
    readonly LogInbox inbox;
    public InboxController(LogInbox inbox) { this.inbox = inbox; }

    /// <summary>Store a battle log for 1 hour and get the page link that opens it.</summary>
    /// <param name="request">The whole content of the log file (as the game's SAVE BATTLE LOG writes it).</param>
    /// <response code="200">The id and the page link ("/?log=id").</response>
    /// <response code="400">Empty, too big, or not an AniGame battle log.</response>
    [HttpPost]
    [Consumes("application/json")]
    [ProducesResponseType(typeof(InboxReply), 200)]
    [ProducesResponseType(typeof(ProblemDetails), 400)]
    public ActionResult<InboxReply> Post([FromBody] LogText request)
    {
        string text = request?.Text ?? "";
        if (string.IsNullOrWhiteSpace(text)) return Problem("The log is empty.", statusCode: 400);
        if (text.Length > MaxChars) return Problem("The log is too big (8 MB max).", statusCode: 400);
        if (!LooksLikeBattleLog(text)) return Problem("This isn't an AniGame battle log.", statusCode: 400);
        string id = inbox.Add(text);
        return new InboxReply { Id = id, Url = $"/?log={id}", ExpiresInMinutes = (int)LogInbox.Lifetime.TotalMinutes };
    }

    /// <summary>Read back a log sent by the game (until it expires).</summary>
    /// <param name="id">The id returned when the log was posted.</param>
    [HttpGet("{id}")]
    [Produces("text/plain")]
    [ProducesResponseType(typeof(string), 200)]
    [ProducesResponseType(typeof(ProblemDetails), 404)]
    public IActionResult Get(string id)
    {
        var text = id.Length is > 0 and <= 64 ? inbox.Get(id) : null;
        if (text == null) return Problem("This battle log has expired (they are kept for 1 hour) or the link is wrong. Send it again from the game, or save it and drop the file on the page.", statusCode: 404);
        return Content(text, "text/plain; charset=utf-8");
    }

    static bool LooksLikeBattleLog(string text) =>
        text.Contains(LogParser.DataStart, StringComparison.Ordinal) || text.StartsWith("AniGame battle log", StringComparison.OrdinalIgnoreCase);
}

/// <summary>POST /api/inbox reply.</summary>
public class InboxReply
{
    public string Id { get; set; } = "";
    /// <summary>The page link that opens this log ("/?log=id").</summary>
    public string Url { get; set; } = "";
    public int ExpiresInMinutes { get; set; }
}
