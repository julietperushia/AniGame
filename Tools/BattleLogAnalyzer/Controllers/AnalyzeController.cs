using System.Text;
using BattleLogAnalyzer.Models;
using BattleLogAnalyzer.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace BattleLogAnalyzer.Controllers;

/// <summary>Analyze battle logs saved by AniGame (the result screen's SAVE BATTLE LOG button).</summary>
/// <remarks>Each visitor can run 30 analyses a minute (HTTP 429 after that).</remarks>
[ApiController]
[Route("api")]
[Produces("application/json")]
[EnableRateLimiting("analyze")]
public class AnalyzeController : ControllerBase
{
    const long MaxBytes = 8 * 1024 * 1024;
    readonly BattleAnalyzer analyzer;
    public AnalyzeController(BattleAnalyzer analyzer) { this.analyzer = analyzer; }

    /// <summary>Upload a battle log (.txt) and get why the battle was won or lost.</summary>
    /// <remarks>
    /// The file is the .txt the game saves (1v1, 3v3, boss and traveller battles). Logs saved since 17 Dec 2026 carry a
    /// DATA block with every event, stat and talent number: the analysis is exact and compares the talents with the
    /// current project to show what was nerfed or buffed since. Older logs are read from their text only.
    /// </remarks>
    /// <param name="file">The battle log file.</param>
    /// <response code="200">The analysis.</response>
    /// <response code="400">No file, or the file is too big.</response>
    [HttpPost("analyze")]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(typeof(AnalysisResult), 200)]
    [ProducesResponseType(typeof(ProblemDetails), 400)]
    public async Task<ActionResult<AnalysisResult>> Analyze(IFormFile file)
    {
        var (text, error) = await ReadFile(file);
        if (error != null) return Problem(error, statusCode: 400);
        return analyzer.Analyze(text!);
    }

    /// <summary>Analyze a battle log pasted as text.</summary>
    /// <param name="request">The whole content of the log file.</param>
    [HttpPost("analyze/text")]
    [Consumes("application/json")]
    [ProducesResponseType(typeof(AnalysisResult), 200)]
    [ProducesResponseType(typeof(ProblemDetails), 400)]
    public ActionResult<AnalysisResult> AnalyzeText([FromBody] LogText request)
    {
        if (string.IsNullOrWhiteSpace(request?.Text)) return Problem("The text is empty.", statusCode: 400);
        return analyzer.Analyze(request.Text);
    }

    /// <summary>Compare two saved battles: which talent numbers and rules changed between them.</summary>
    /// <remarks>Both logs need the DATA block (saved since 17 Dec 2026). Talents are matched by their class, so renamed talents are found too.</remarks>
    /// <param name="request">The older and the newer log file.</param>
    [HttpPost("compare")]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(typeof(ComparisonResult), 200)]
    [ProducesResponseType(typeof(ProblemDetails), 400)]
    public async Task<ActionResult<ComparisonResult>> Compare([FromForm] CompareRequest request)
    {
        var (older, e1) = await ReadFile(request.Older);
        if (e1 != null) return Problem("Older log: " + e1, statusCode: 400);
        var (newer, e2) = await ReadFile(request.Newer);
        if (e2 != null) return Problem("Newer log: " + e2, statusCode: 400);
        return analyzer.Compare(older!, newer!);
    }

    static async Task<(string? text, string? error)> ReadFile(IFormFile? file)
    {
        if (file == null || file.Length == 0) return (null, "No file uploaded.");
        if (file.Length > MaxBytes) return (null, $"The file is too big ({file.Length / 1024} KB; the limit is {MaxBytes / 1024 / 1024} MB).");
        using var reader = new StreamReader(file.OpenReadStream(), Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        return (await reader.ReadToEndAsync(), null);
    }
}

/// <summary>A battle log as text.</summary>
public class LogText
{
    /// <summary>The whole content of the log file.</summary>
    public string Text { get; set; } = "";
}

/// <summary>Two battle logs to compare.</summary>
public class CompareRequest
{
    /// <summary>The older battle log.</summary>
    public IFormFile? Older { get; set; }
    /// <summary>The newer battle log.</summary>
    public IFormFile? Newer { get; set; }
}
