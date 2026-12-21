using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace BattleLogAnalyzer.Services;

/// <summary>A login problem to show to the player (the message is safe to display).</summary>
public class LoginException : Exception
{
    public int Status { get; }
    public LoginException(string message, int status = 400) : base(message) { Status = status; }
}

/// <summary>
/// Login broker for the game's CLOUD SAVE (Dec 2026): "LOG IN WITH GOOGLE / DISCORD". The OAuth client secrets and a
/// Unity service account stay on this server (environment variables), never in the game:
/// <list type="number">
/// <item>The game listens on 127.0.0.1:port and opens <c>/auth/{provider}/start?port&amp;state&amp;challenge</c>
///   (challenge = base64url SHA-256 of a random verifier only the game knows).</item>
/// <item>The player logs in at Google / Discord, which sends the browser back to <c>/auth/{provider}/callback</c>.</item>
/// <item>This server confirms who it is and sends the browser to <c>http://127.0.0.1:port/anigame-login</c> with a
///   one-time code (3 minutes, single use).</item>
/// <item>The game posts the code and its verifier to <c>/auth/redeem</c> and gets Unity Authentication tokens for the
///   Custom ID "google-&lt;id&gt;" / "discord-&lt;id&gt;" (Unity's server-side Custom ID sign-in).</item>
/// </list>
/// Settings: <c>Auth:Google:ClientId/ClientSecret</c>, <c>Auth:Discord:ClientId/ClientSecret</c>, <c>Auth:PublicUrl</c>
/// (optional), <c>Unity:ServiceAccountKeyId/ServiceAccountSecret</c>, <c>Unity:ProjectId</c> (default: the game's
/// cloudProjectId), <c>Unity:EnvironmentName</c> (default production), <c>Unity:EnvironmentId</c> (optional).
/// </summary>
public class LoginBroker
{
    public static readonly string[] Providers = { "google", "discord" };
    const int MaxPending = 2000;
    static readonly TimeSpan PendingLife = TimeSpan.FromMinutes(10), CodeLife = TimeSpan.FromMinutes(3);

    record Pending(string Provider, int Port, string ClientState, string Challenge, DateTime Created);
    record Done(string Provider, string ExternalId, string DisplayName, string Challenge, DateTime Created);

    readonly IConfiguration config;
    readonly GameDataService data;
    readonly HttpClient http;
    readonly ConcurrentDictionary<string, Pending> pending = new();
    readonly ConcurrentDictionary<string, Done> done = new();
    readonly SemaphoreSlim tokenGate = new(1, 1);
    string? stateless;
    DateTime statelessUntil = DateTime.MinValue;

    public LoginBroker(IConfiguration config, GameDataService data, HttpClient http)
    {
        this.config = config;
        this.data = data;
        this.http = http;
    }

    string? Setting(string key) => config[key] is { Length: > 0 } v ? v.Trim() : null;
    string? ClientId(string provider) => Setting($"Auth:{Cap(provider)}:ClientId");
    string? ClientSecret(string provider) => Setting($"Auth:{Cap(provider)}:ClientSecret");
    static string Cap(string p) => p.Length == 0 ? p : char.ToUpperInvariant(p[0]) + p[1..];
    public static string DisplayName(string provider) => provider == "google" ? "Google" : provider == "discord" ? "Discord" : provider;

    public string? ProjectId => Setting("Unity:ProjectId") ?? data.CloudProjectId;
    string EnvironmentName => Setting("Unity:EnvironmentName") ?? "production";
    public bool UnityReady => Setting("Unity:ServiceAccountKeyId") != null && Setting("Unity:ServiceAccountSecret") != null && ProjectId != null;
    public bool Ready(string provider) => Providers.Contains(provider) && ClientId(provider) != null && ClientSecret(provider) != null && UnityReady;
    public string? PublicUrl => Setting("Auth:PublicUrl")?.TrimEnd('/');

    /// <summary>The names (never the values) of the settings that are still empty, as Render's environment variables
    /// spell them. Shown by GET /auth/providers so a missing secret is easy to spot.</summary>
    public List<string> Missing()
    {
        var keys = new[] { "Unity:ServiceAccountKeyId", "Unity:ServiceAccountSecret", "Auth:Google:ClientId", "Auth:Google:ClientSecret", "Auth:Discord:ClientId", "Auth:Discord:ClientSecret" };
        var list = keys.Where(k => Setting(k) == null).Select(k => k.Replace(":", "__")).ToList();
        if (ProjectId == null) list.Add("Unity__ProjectId");
        return list;
    }

    /// <summary>Letters, digits, '-' and '_' only, within a length range (state, challenge, codes).</summary>
    public static bool Safe(string? s, int min, int max) =>
        s != null && s.Length >= min && s.Length <= max && s.All(c => c is (>= 'a' and <= 'z') or (>= 'A' and <= 'Z') or (>= '0' and <= '9') or '-' or '_');

    public static string Loopback(int port, string state, string? code = null, string? error = null) =>
        $"http://127.0.0.1:{port}/anigame-login?state={Uri.EscapeDataString(state)}" +
        (code != null ? "&code=" + Uri.EscapeDataString(code) : "") + (error != null ? "&error=" + Uri.EscapeDataString(error) : "");

    static string Random(int bytes) => UrlSafe(RandomNumberGenerator.GetBytes(bytes));
    static string UrlSafe(byte[] b) => Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    public static string Challenge(string verifier) => UrlSafe(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));

    void Sweep()
    {
        var now = DateTime.UtcNow;
        foreach (var kv in pending) if (now - kv.Value.Created > PendingLife) pending.TryRemove(kv.Key, out _);
        foreach (var kv in done) if (now - kv.Value.Created > CodeLife) done.TryRemove(kv.Key, out _);
    }

    /// <summary>Step 1: remembers the game's login and returns the provider's login page.</summary>
    public string Start(string provider, int port, string clientState, string challenge, string publicUrl)
    {
        Sweep();
        if (pending.Count >= MaxPending) throw new LoginException("Too many logins at once. Try again in a minute.", 503);
        string serverState = Random(24);
        pending[serverState] = new Pending(provider, port, clientState, challenge, DateTime.UtcNow);
        string redirect = Uri.EscapeDataString($"{publicUrl}/auth/{provider}/callback");
        string id = Uri.EscapeDataString(ClientId(provider)!);
        return provider == "google"
            ? $"https://accounts.google.com/o/oauth2/v2/auth?client_id={id}&redirect_uri={redirect}&response_type=code&scope=openid%20profile&state={serverState}&prompt=select_account"
            : $"https://discord.com/oauth2/authorize?client_id={id}&redirect_uri={redirect}&response_type=code&scope=identify&state={serverState}";
    }

    /// <summary>Step 2 (the provider sent the browser back): returns where to send the browser next, the game's
    /// 127.0.0.1 page with a one-time code or an error. Null when the login link is unknown or expired.</summary>
    public async Task<string?> CallbackAsync(string provider, string? code, string? serverState, string? error, string publicUrl)
    {
        Sweep();
        if (serverState == null || !pending.TryRemove(serverState, out var p) || p.Provider != provider) return null;
        if (!string.IsNullOrEmpty(error) || string.IsNullOrEmpty(code))
            return Loopback(p.Port, p.ClientState, error: $"The {DisplayName(provider)} login was cancelled.");
        try
        {
            var (id, name) = await IdentifyAsync(provider, code, $"{publicUrl}/auth/{provider}/callback");
            string oneTime = Random(32);
            done[oneTime] = new Done(provider, $"{provider}-{id}", name, p.Challenge, DateTime.UtcNow);
            return Loopback(p.Port, p.ClientState, code: oneTime);
        }
        catch (Exception ex)
        {
            string why = ex is LoginException ? ex.Message : $"{DisplayName(provider)} didn't confirm the login.";
            return Loopback(p.Port, p.ClientState, error: why);
        }
    }

    public record Tokens(string AccessToken, string SessionToken, string Provider, string DisplayName, string? PlayerId);

    /// <summary>Step 3: the game trades the one-time code (and its verifier) for Unity Authentication tokens.</summary>
    public async Task<Tokens> RedeemAsync(string code, string verifier)
    {
        Sweep();
        if (!done.TryRemove(code, out var d)) throw new LoginException("This login expired. Try again.", 410);
        if (!CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(Challenge(verifier)), Encoding.ASCII.GetBytes(d.Challenge)))
            throw new LoginException("This login belongs to another game window. Try again.", 400);
        var (access, session, player) = await UnityCustomIdAsync(d.ExternalId);
        return new Tokens(access, session, d.Provider, d.DisplayName, player);
    }

    // ------------------------------------------------------------------ providers

    async Task<(string Id, string Name)> IdentifyAsync(string provider, string code, string redirectUri)
    {
        string clientId = ClientId(provider)!, secret = ClientSecret(provider)!;
        if (provider == "google")
        {
            var form = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["code"] = code, ["client_id"] = clientId, ["client_secret"] = secret, ["redirect_uri"] = redirectUri, ["grant_type"] = "authorization_code",
            });
            using var res = await http.PostAsync("https://oauth2.googleapis.com/token", form);
            using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync());
            if (!res.IsSuccessStatusCode || !doc.RootElement.TryGetProperty("id_token", out var idt)) throw new LoginException("Google didn't confirm the login.");
            // The ID token comes straight from Google's token endpoint over TLS, so its claims can be read without a signature check.
            var claims = JwtPayload(idt.GetString() ?? "");
            string aud = claims.TryGetProperty("aud", out var a) ? a.GetString() ?? "" : "";
            string iss = claims.TryGetProperty("iss", out var i) ? i.GetString() ?? "" : "";
            if (aud != clientId || (iss != "https://accounts.google.com" && iss != "accounts.google.com")) throw new LoginException("Google sent a login for another app.");
            string sub = claims.TryGetProperty("sub", out var s) ? s.GetString() ?? "" : "";
            string name = claims.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "";
            if (!Safe(sub, 1, 64)) throw new LoginException("Google didn't send an account id.");
            return (sub, name.Length > 0 ? name : "Google player");
        }
        else
        {
            var form = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "authorization_code", ["code"] = code, ["redirect_uri"] = redirectUri,
            });
            using var req = new HttpRequestMessage(HttpMethod.Post, "https://discord.com/api/oauth2/token") { Content = form };
            req.Headers.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes($"{clientId}:{secret}")));
            using var res = await http.SendAsync(req);
            using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync());
            if (!res.IsSuccessStatusCode || !doc.RootElement.TryGetProperty("access_token", out var at)) throw new LoginException("Discord didn't confirm the login.");
            using var me = new HttpRequestMessage(HttpMethod.Get, "https://discord.com/api/users/@me");
            me.Headers.Authorization = new AuthenticationHeaderValue("Bearer", at.GetString());
            using var meRes = await http.SendAsync(me);
            using var user = JsonDocument.Parse(await meRes.Content.ReadAsStringAsync());
            string id = user.RootElement.TryGetProperty("id", out var idp) ? idp.GetString() ?? "" : "";
            string name = user.RootElement.TryGetProperty("global_name", out var g) && g.ValueKind == JsonValueKind.String ? g.GetString() ?? ""
                        : user.RootElement.TryGetProperty("username", out var u) ? u.GetString() ?? "" : "";
            if (!meRes.IsSuccessStatusCode || !Safe(id, 1, 32)) throw new LoginException("Discord didn't send an account id.");
            return (id, name.Length > 0 ? name : "Discord player");
        }
    }

    static JsonElement JwtPayload(string jwt)
    {
        var parts = jwt.Split('.');
        if (parts.Length < 2) throw new LoginException("Bad login token.");
        string b64 = parts[1].Replace('-', '+').Replace('_', '/');
        b64 = b64.PadRight(b64.Length + (4 - b64.Length % 4) % 4, '=');
        return JsonDocument.Parse(Convert.FromBase64String(b64)).RootElement.Clone();
    }

    // ------------------------------------------------------------------ Unity Authentication (Custom ID)

    async Task<string> StatelessTokenAsync()
    {
        await tokenGate.WaitAsync();
        try
        {
            if (stateless != null && DateTime.UtcNow < statelessUntil) return stateless;
            string url = $"https://services.api.unity.com/auth/v2/token-exchange?projectId={Uri.EscapeDataString(ProjectId!)}" +
                         (Setting("Unity:EnvironmentId") is { } env ? "&environmentId=" + Uri.EscapeDataString(env) : "");
            using var req = new HttpRequestMessage(HttpMethod.Post, url);
            req.Headers.Authorization = new AuthenticationHeaderValue("Basic",
                Convert.ToBase64String(Encoding.UTF8.GetBytes($"{Setting("Unity:ServiceAccountKeyId")}:{Setting("Unity:ServiceAccountSecret")}")));
            using var res = await http.SendAsync(req);
            using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync());
            if (!res.IsSuccessStatusCode || !doc.RootElement.TryGetProperty("accessToken", out var t))
                throw new LoginException("The login server couldn't reach Unity (service account). Try again later.", 502);
            stateless = t.GetString();
            var until = DateTime.UtcNow.AddMinutes(30);
            try { if (JwtPayload(stateless!).TryGetProperty("exp", out var exp) && exp.TryGetInt64(out long e)) until = DateTimeOffset.FromUnixTimeSeconds(e).UtcDateTime.AddMinutes(-5); }
            catch (Exception) { }
            statelessUntil = until;
            return stateless!;
        }
        finally { tokenGate.Release(); }
    }

    async Task<(string Access, string Session, string? Player)> UnityCustomIdAsync(string externalId)
    {
        string token = await StatelessTokenAsync();
        using var req = new HttpRequestMessage(HttpMethod.Post,
            $"https://player-auth.services.api.unity.com/v1/projects/{Uri.EscapeDataString(ProjectId!)}/authentication/server/custom-id")
        {
            Content = new StringContent(JsonSerializer.Serialize(new { externalId, signInOnly = false }), Encoding.UTF8, "application/json"),
        };
        req.Headers.Add("UnityEnvironment", EnvironmentName);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var res = await http.SendAsync(req);
        using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync());
        var root = doc.RootElement;
        if (!res.IsSuccessStatusCode || !root.TryGetProperty("idToken", out var id) || !root.TryGetProperty("sessionToken", out var session))
        {
            if ((int)res.StatusCode == 401 || (int)res.StatusCode == 403) { stateless = null; statelessUntil = DateTime.MinValue; }
            throw new LoginException("Unity didn't accept the login. Try again later.", 502);
        }
        string? player = root.TryGetProperty("userId", out var u) ? u.GetString()
                       : root.TryGetProperty("user", out var user) && user.TryGetProperty("id", out var uid) ? uid.GetString() : null;
        return (id.GetString()!, session.GetString()!, player);
    }
}
