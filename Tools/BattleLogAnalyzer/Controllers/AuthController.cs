using System.Net;
using BattleLogAnalyzer.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace BattleLogAnalyzer.Controllers;

/// <summary>
/// The game's CLOUD SAVE login with Google / Discord (<see cref="LoginBroker"/>). Browser redirects and a token
/// hand-off for the game only, so it is left out of Swagger.
/// </summary>
[ApiController]
[Route("auth")]
[ApiExplorerSettings(IgnoreApi = true)]
[EnableRateLimiting("auth")]
public class AuthController : ControllerBase
{
    readonly LoginBroker broker;
    readonly ILogger<AuthController> log;
    public AuthController(LoginBroker broker, ILogger<AuthController> log) { this.broker = broker; this.log = log; }

    string PublicUrl => broker.PublicUrl ?? $"{Request.Scheme}://{Request.Host}";

    /// <summary>Which logins are switched on, and the names of the settings still missing (never their values).</summary>
    [HttpGet("providers")]
    public object Providers() => new { google = broker.Ready("google"), discord = broker.Ready("discord"), unity = broker.UnityReady, missing = broker.Missing(), recommended = broker.Recommended() };

    /// <summary>Tries the Unity side of the login with a test id and says what to fix (no secrets in the reply).</summary>
    [HttpGet("check")]
    public Task<object> Check() => broker.CheckAsync();

    [HttpGet("{provider}/start")]
    public IActionResult Start(string provider, [FromQuery] int port, [FromQuery] string? state, [FromQuery] string? challenge)
    {
        provider = provider.ToLowerInvariant();
        if (!LoginBroker.Providers.Contains(provider)) return Page(404, "Unknown login", "AniGame can log in with Google or Discord.");
        if (port < 1024 || port > 65535 || !LoginBroker.Safe(state, 16, 128) || !LoginBroker.Safe(challenge, 43, 43))
            return Page(400, "Bad login link", "Start the login from the game (Settings > Save data > CLOUD SAVE).");
        if (!broker.Ready(provider))
            return Redirect(LoginBroker.Loopback(port, state!, error: $"{LoginBroker.DisplayName(provider)} login isn't set up on the server yet. Use a username and password for now."));
        try { return Redirect(broker.Start(provider, port, state!, challenge!, PublicUrl)); }
        catch (LoginException ex) { return Redirect(LoginBroker.Loopback(port, state!, error: ex.Message)); }
    }

    [HttpGet("{provider}/callback")]
    public async Task<IActionResult> Callback(string provider, [FromQuery] string? code, [FromQuery] string? state, [FromQuery] string? error)
    {
        provider = provider.ToLowerInvariant();
        if (!LoginBroker.Providers.Contains(provider)) return Page(404, "Unknown login", "AniGame can log in with Google or Discord.");
        string? next = await broker.CallbackAsync(provider, code, state, error, PublicUrl);
        if (next == null) return Page(400, "This login link expired", "Go back to AniGame and press the login button again.");
        return Redirect(next);
    }

    public class RedeemRequest
    {
        public string? Code { get; set; }
        public string? Verifier { get; set; }
        /// <summary>Optional: the game's current Unity access token, to link this login to that account.</summary>
        public string? LinkToken { get; set; }
    }

    [HttpPost("redeem")]
    public async Task<IActionResult> Redeem([FromBody] RedeemRequest body)
    {
        if (!LoginBroker.Safe(body?.Code, 20, 128) || !LoginBroker.Safe(body?.Verifier, 32, 128))
            return Problem("Bad login request. Try again from the game.", statusCode: 400);
        string? link = string.IsNullOrEmpty(body!.LinkToken) ? null : body.LinkToken;
        if (link != null && !LoginBroker.LooksLikeToken(link)) return Problem("Bad link request. Log in again in the game.", statusCode: 400);
        try
        {
            var t = await broker.RedeemAsync(body.Code!, body.Verifier!, link);
            return Ok(new { accessToken = t.AccessToken, sessionToken = t.SessionToken, provider = t.Provider, displayName = t.DisplayName, playerId = t.PlayerId });
        }
        catch (LoginException ex) { return Problem(ex.Message, statusCode: ex.Status); }
        catch (Exception ex)
        {
            log.LogWarning("Login redeem failed: {Type}", ex.GetType().Name);
            return Problem("The login server had a problem. Try again later.", statusCode: 502);
        }
    }

    ContentResult Page(int status, string title, string text) => new()
    {
        StatusCode = status, ContentType = "text/html; charset=utf-8",
        Content = "<!doctype html><html><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width, initial-scale=1\"><title>AniGame - " +
                  WebUtility.HtmlEncode(title) + "</title></head><body style=\"font-family:'Segoe UI',system-ui,sans-serif;background:#12151c;color:#e6e9ef;text-align:center;padding:15vh 16px 0\">" +
                  "<h1 style=\"color:#ffd54f\">" + WebUtility.HtmlEncode(title) + "</h1><p style=\"font-size:18px\">" + WebUtility.HtmlEncode(text) + "</p></body></html>",
    };
}
