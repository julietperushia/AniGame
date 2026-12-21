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
    readonly ILogger? log;
    readonly ConcurrentDictionary<string, Pending> pending = new();
    readonly ConcurrentDictionary<string, Done> done = new();
    readonly SemaphoreSlim tokenGate = new(1, 1);
    string? stateless;
    DateTime statelessUntil = DateTime.MinValue;

    public LoginBroker(IConfiguration config, GameDataService data, HttpClient http, ILogger? log = null)
    {
        this.config = config;
        this.data = data;
        this.http = http;
        this.log = log;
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

    /// <summary>Settings that are optional but help (shown by /auth/providers).</summary>
    public List<string> Recommended()
    {
        var list = new List<string>();
        if (Setting("Unity:EnvironmentId") == null) list.Add("Unity__EnvironmentId");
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

    /// <summary>A Unity access token the game sends to link a login to its current account: a JWT, nothing else.</summary>
    public static bool LooksLikeToken(string? s) =>
        s != null && s.Length is > 20 and < 8192 && s.Count(c => c == '.') == 2 && s.All(c => c is (>= 'a' and <= 'z') or (>= 'A' and <= 'Z') or (>= '0' and <= '9') or '-' or '_' or '.');

    /// <summary>Step 3: the game trades the one-time code (and its verifier) for Unity Authentication tokens. With
    /// <paramref name="linkToken"/> (the game's current Unity access token) the Google / Discord login is added to that
    /// existing account instead, so later either login opens the same account and cloud save.</summary>
    public async Task<Tokens> RedeemAsync(string code, string verifier, string? linkToken = null)
    {
        Sweep();
        if (!done.TryRemove(code, out var d)) throw new LoginException("This login expired. Try again.", 410);
        if (!CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(Challenge(verifier)), Encoding.ASCII.GetBytes(d.Challenge)))
            throw new LoginException("This login belongs to another game window. Try again.", 400);
        var (access, session, player) = await UnityCustomIdAsync(d.ExternalId, linkToken, DisplayName(d.Provider));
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

    /// <summary>A short, safe summary of an error reply from Unity (its status, title and detail: no tokens).</summary>
    public record UnityError(int Status, string Title, string Detail)
    {
        public override string ToString() => $"{Status} {Title}{(Detail.Length > 0 ? ": " + Detail : "")}";
    }

    static async Task<UnityError> ReadErrorAsync(HttpResponseMessage res)
    {
        string title = res.ReasonPhrase ?? "", detail = "";
        try
        {
            using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync());
            var r = doc.RootElement;
            if (r.TryGetProperty("title", out var t) && t.ValueKind == JsonValueKind.String) title = t.GetString() ?? title;
            if (r.TryGetProperty("detail", out var d) && d.ValueKind == JsonValueKind.String) detail = d.GetString() ?? "";
            else if (r.TryGetProperty("message", out var m) && m.ValueKind == JsonValueKind.String) detail = m.GetString() ?? "";
        }
        catch (Exception) { }
        if (detail.Length > 300) detail = detail[..300];
        return new UnityError((int)res.StatusCode, title, detail);
    }

    /// <summary>Unity's answer when the login already belongs to another player.</summary>
    public static bool LinkConflict(UnityError e)
    {
        string t = (e.Title + " " + e.Detail).ToLowerInvariant();
        return e.Status == 409 || t.Contains("already linked") || t.Contains("entity_exists") || t.Contains("link_limit") || t.Contains("already exists");
    }

    /// <summary>What to change when Unity refuses (shown by /auth/check and in the server log).</summary>
    public static string Hint(string step, UnityError e)
    {
        string text = (e.Title + " " + e.Detail).ToLowerInvariant();
        if (step == "token-exchange")
            return e.Status is 401 or 403
                ? "Unity refused the service account key: check Unity__ServiceAccountKeyId (the Key ID, like xxxxxxxx-xxxx-...) and Unity__ServiceAccountSecret (its secret key)."
                : "Unity couldn't make a token for the service account: check Unity__ProjectId / Unity__EnvironmentId.";
        if (text.Contains("custom") || text.Contains("provider") || text.Contains("idp"))
            return "Turn on the Custom ID identity provider: Unity Cloud > Player Authentication > Identity providers > Add > Custom ID.";
        if (e.Status == 403)
            return "Give the service account the project role \"Player Authentication Token Issuer\" for this project (Unity Cloud > Administration > Service accounts > your account > project roles).";
        if (e.Status == 401)
            return "Unity didn't accept the service account's token here: set Unity__EnvironmentId to the production environment's ID (Unity Cloud > Projects > AniGame > Environments) and check the role \"Player Authentication Token Issuer\".";
        return "Unity said: " + e;
    }

    async Task<string> StatelessTokenAsync(bool fresh = false)
    {
        await tokenGate.WaitAsync();
        try
        {
            if (!fresh && stateless != null && DateTime.UtcNow < statelessUntil) return stateless;
            string url = $"https://services.api.unity.com/auth/v2/token-exchange?projectId={Uri.EscapeDataString(ProjectId!)}" +
                         (Setting("Unity:EnvironmentId") is { } env ? "&environmentId=" + Uri.EscapeDataString(env) : "");
            using var req = new HttpRequestMessage(HttpMethod.Post, url);
            req.Headers.Authorization = new AuthenticationHeaderValue("Basic",
                Convert.ToBase64String(Encoding.UTF8.GetBytes($"{Setting("Unity:ServiceAccountKeyId")}:{Setting("Unity:ServiceAccountSecret")}")));
            using var res = await http.SendAsync(req);
            if (!res.IsSuccessStatusCode)
            {
                var e = await ReadErrorAsync(res);
                log?.LogWarning("Unity token exchange refused: {Error}", e.ToString());
                throw new UnityRefusedException("token-exchange", e);
            }
            using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync());
            if (!doc.RootElement.TryGetProperty("accessToken", out var t))
                throw new UnityRefusedException("token-exchange", new UnityError((int)res.StatusCode, "No token", "the token exchange reply had no accessToken"));
            stateless = t.GetString();
            var until = DateTime.UtcNow.AddMinutes(30);
            try { if (JwtPayload(stateless!).TryGetProperty("exp", out var exp) && exp.TryGetInt64(out long e2)) until = DateTimeOffset.FromUnixTimeSeconds(e2).UtcDateTime.AddMinutes(-5); }
            catch (Exception) { }
            statelessUntil = until;
            return stateless!;
        }
        finally { tokenGate.Release(); }
    }

    /// <summary>Unity's server-side Custom ID sign-in (creates the player the first time unless <paramref name="signInOnly"/>).</summary>
    async Task<(string Access, string Session, string? Player)> CustomIdAsync(string externalId, bool signInOnly, bool freshToken = false, string? linkToken = null)
    {
        string token = await StatelessTokenAsync(freshToken);
        using var req = new HttpRequestMessage(HttpMethod.Post,
            $"https://player-auth.services.api.unity.com/v1/projects/{Uri.EscapeDataString(ProjectId!)}/authentication/server/custom-id")
        {
            Content = new StringContent(linkToken == null
                ? JsonSerializer.Serialize(new { externalId, signInOnly })
                : JsonSerializer.Serialize(new { externalId, signInOnly, accessToken = linkToken }), Encoding.UTF8, "application/json"),
        };
        req.Headers.Add("UnityEnvironment", EnvironmentName);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var res = await http.SendAsync(req);
        if (!res.IsSuccessStatusCode)
        {
            if ((int)res.StatusCode is 401 or 403) { stateless = null; statelessUntil = DateTime.MinValue; }
            var e = await ReadErrorAsync(res);
            log?.LogWarning("Unity Custom ID sign-in refused: {Error}", e.ToString());
            throw new UnityRefusedException("custom-id", e);
        }
        using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync());
        var root = doc.RootElement;
        if (!root.TryGetProperty("idToken", out var id) || !root.TryGetProperty("sessionToken", out var session))
            throw new UnityRefusedException("custom-id", new UnityError((int)res.StatusCode, "No tokens", "the sign-in reply had no idToken / sessionToken"));
        string? player = root.TryGetProperty("userId", out var u) ? u.GetString()
                       : root.TryGetProperty("user", out var user) && user.TryGetProperty("id", out var uid) ? uid.GetString() : null;
        return (id.GetString()!, session.GetString()!, player);
    }

    async Task<(string Access, string Session, string? Player)> UnityCustomIdAsync(string externalId, string? linkToken, string providerName)
    {
        try { return await CustomIdAsync(externalId, signInOnly: false, linkToken: linkToken); }
        catch (UnityRefusedException ex) when (linkToken != null && ex.Step == "custom-id" && LinkConflict(ex.Error))
        {
            throw new LoginException($"This {providerName} account already has its own AniGame account, so it can't be linked to this one. " +
                                     $"Log out and log in with {providerName} to use that account.", 409);
        }
        catch (UnityRefusedException ex)
        {
            throw new LoginException($"Unity didn't accept the login ({ex.Error.Status} {ex.Error.Title}). {Hint(ex.Step, ex.Error)}", 502);
        }
    }

    /// <summary>GET /auth/check: tries the Unity side with a test id (sign in only, so no player is made) and says
    /// what to fix. A "player not found" answer means everything works.</summary>
    public async Task<object> CheckAsync()
    {
        if (!UnityReady) return new { ok = false, step = "settings", message = "Missing settings: " + string.Join(", ", Missing()) };
        try
        {
            await CustomIdAsync("anigame-setup-check", signInOnly: true, freshToken: true);
            return new { ok = true, step = "custom-id", message = "Unity accepts the login server: Google / Discord logins can work." };
        }
        catch (UnityRefusedException ex) when (ex.Step == "custom-id" && ex.Error.Status == 404)
        {
            return new { ok = true, step = "custom-id", message = "Unity accepts the login server (the test player doesn't exist, as expected): Google / Discord logins can work." };
        }
        catch (UnityRefusedException ex)
        {
            return new { ok = false, step = ex.Step, status = ex.Error.Status, unity = ex.Error.ToString(), fix = Hint(ex.Step, ex.Error) };
        }
        catch (Exception ex)
        {
            return new { ok = false, step = "network", message = "Couldn't reach Unity: " + ex.GetType().Name };
        }
    }
}

/// <summary>Unity refused a step of the login (token exchange or Custom ID sign-in).</summary>
public class UnityRefusedException : Exception
{
    public string Step { get; }
    public LoginBroker.UnityError Error { get; }
    public UnityRefusedException(string step, LoginBroker.UnityError error) : base($"{step}: {error}") { Step = step; Error = error; }
}
