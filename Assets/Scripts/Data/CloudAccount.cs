using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.CloudSave;
using Unity.Services.Core;
using UnityEngine;
using UnityEngine.Networking;

/// <summary>
/// Cloud save (Dec 2026): an optional online account that keeps a copy of the save. Playing never needs it: the save
/// always lives on this PC (anonymous play), and only SAVE TO CLOUD / LOAD FROM CLOUD in Settings > Save data >
/// CLOUD SAVE copy it, by hand. Nothing is uploaded or downloaded by itself.
/// <para>Accounts: Unity Authentication with a username + password, or Google / Discord through the login broker on
/// the Battle Log Analyzer server (<c>/auth</c>: the server holds the OAuth secrets, the game gets Unity tokens for a
/// Custom ID back through a one-time code on 127.0.0.1, checked with a PKCE verifier).</para>
/// <para>One account can have several logins: while logged in, LINK GOOGLE / LINK DISCORD (the broker adds the Custom
/// ID to the current account) and ADD USERNAME (Unity's AddUsernamePasswordAsync). Logging in with a login that isn't
/// linked yet makes a new account.</para>
/// <para>The cloud copy is a Cloud Save player file (<see cref="SaveFileKey"/>) holding the same signed .anisave text
/// as EXPORT SAVE FILE (<see cref="SaveTransfer.BuildExportText"/>), plus a small player data item
/// (<see cref="InfoKey"/>) with the summary shown before loading. Only the signed-in player can read or write them.</para>
/// </summary>
public static class CloudAccount
{
    public const string SaveFileKey = "anigame_save";
    public const string InfoKey = "save_info";
    /// <summary>The login broker (the Battle Log Analyzer server). Its free plan sleeps and takes up to a minute to wake up.</summary>
    public static string Server => BattleAnalyzerLink.Url;
    const string PrefMethod = "AniGame.CloudMethod", PrefName = "AniGame.CloudName", PrefPlayer = "AniGame.CloudPlayer";
    const int LoginMinutes = 5;

    static Task initTask;

    /// <summary>The summary stored next to the cloud copy.</summary>
    [Serializable]
    public class CloudInfo
    {
        public string savedAt;        // UTC, ISO 8601
        public string characterName;
        public int cardCount;
        public int highestLocation;
        public long gold, diamonds;
        public string gameVersion;
        public int bytes;
    }

    [Serializable] class RedeemRequest { public string code; public string verifier; public string linkToken; }

    /// <summary>The logins of the signed-in account.</summary>
    public class Links
    {
        public string username;   // empty = no username + password yet
        public bool google, discord;
        public string Text()
        {
            var parts = new List<string>();
            if (!string.IsNullOrEmpty(username)) parts.Add("username " + username);
            if (google) parts.Add("Google");
            if (discord) parts.Add("Discord");
            return parts.Count == 0 ? "" : string.Join(", ", parts);
        }
    }
    [Serializable] class RedeemReply { public string accessToken; public string sessionToken; public string provider; public string displayName; public string detail; public string title; }

    public static bool Ready => UnityServices.State == ServicesInitializationState.Initialized;
    public static bool SignedIn => Ready && AuthenticationService.Instance.IsSignedIn;
    /// <summary>"password", "google" or "discord" (empty when no account is remembered).</summary>
    public static string Method => PlayerPrefs.GetString(PrefMethod, "");
    public static string DisplayName => PlayerPrefs.GetString(PrefName, "");
    public static bool Remembered => PlayerPrefs.GetString(PrefPlayer, "").Length > 0;

    public static string MethodName(string method) =>
        method == "google" ? "Google" : method == "discord" ? "Discord" : method == "password" ? "username" : "an account";

    public static async Task InitAsync()
    {
        if (Ready) return;
        if (initTask == null || initTask.IsFaulted || initTask.IsCanceled) initTask = UnityServices.InitializeAsync();
        await initTask;
    }

    /// <summary>Signs the remembered account back in without a password (Unity keeps a session token). False when
    /// there is no remembered account or its session ended.</summary>
    public static async Task<bool> ResumeAsync()
    {
        if (!Remembered) return false;
        await InitAsync();
        var auth = AuthenticationService.Instance;
        string expected = PlayerPrefs.GetString(PrefPlayer, "");
        if (auth.IsSignedIn) return auth.PlayerId == expected;
        if (!auth.SessionTokenExists) { Forget(); return false; }
        try { await auth.SignInAnonymouslyAsync(); } // with a session token this signs the cached player in
        catch (Exception) { Forget(); return false; }
        if (auth.PlayerId != expected) { auth.SignOut(true); Forget(); return false; }
        return true;
    }

    /// <summary>Username + password: logs in, or creates the account when <paramref name="create"/>.</summary>
    public static async Task SignInWithPasswordAsync(string username, string password, bool create)
    {
        await InitAsync();
        var auth = AuthenticationService.Instance;
        PrepareForNewLogin(auth);
        if (create) await auth.SignUpWithUsernamePasswordAsync(username, password);
        else await auth.SignInWithUsernamePasswordAsync(username, password);
        Remember("password", username.Trim());
    }

    /// <summary>Google or Discord: opens the browser on the login broker and waits for it to hand the login back.
    /// With <paramref name="link"/> the login is added to the account that is signed in now (it stays signed in).</summary>
    public static async Task SignInWithBrowserAsync(string provider, Action<string> status, CancellationToken cancel, bool link = false)
    {
        await InitAsync();
        if (link && !SignedIn) throw new Exception("Log in first, then link.");
        string verifier = RandomUrlSafe(32), state = RandomUrlSafe(16);
        string challenge;
        using (var sha = SHA256.Create()) challenge = UrlSafe(sha.ComputeHash(Encoding.ASCII.GetBytes(verifier)));

        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        try
        {
            int port = ((IPEndPoint)listener.LocalEndpoint).Port;
            status?.Invoke("Connecting to the login server...");
            await BattleAnalyzerLink.WakeAsync(status, cancel); // the free server sleeps: wake it first, so the browser never gets "Bad Gateway"
            Application.OpenURL($"{Server}/auth/{provider}/start?port={port}&state={state}&challenge={challenge}");
            status?.Invoke($"Log in with {MethodName(provider)} in your browser, then come back here.");
            string code = await Task.Run(() => WaitForCode(listener, state, cancel));
            status?.Invoke("Finishing the login...");
            var reply = await Redeem(code, verifier, link ? AuthenticationService.Instance.AccessToken : null);
            if (link) return; // the same account, now with one more way to log in
            var auth = AuthenticationService.Instance;
            PrepareForNewLogin(auth);
            auth.ProcessAuthenticationTokens(reply.accessToken, reply.sessionToken);
            Remember(provider, string.IsNullOrEmpty(reply.displayName) ? MethodName(provider) + " player" : reply.displayName);
        }
        finally
        {
            listener.Stop();
        }
    }

    /// <summary>ADD USERNAME: gives the signed-in account (e.g. made with Discord) a username + password too.</summary>
    public static async Task AddPasswordAsync(string username, string password)
    {
        if (!SignedIn) throw new Exception("Log in first.");
        await AuthenticationService.Instance.AddUsernamePasswordAsync(username, password);
    }

    /// <summary>The ways to log in to the signed-in account.</summary>
    public static async Task<Links> GetLinksAsync()
    {
        var info = await AuthenticationService.Instance.GetPlayerInfoAsync();
        var links = new Links { username = info?.Username ?? "" };
        if (info?.Identities != null)
            foreach (var id in info.Identities)
            {
                string user = id?.UserId ?? "";
                if (user.StartsWith("google-", StringComparison.Ordinal)) links.google = true;
                if (user.StartsWith("discord-", StringComparison.Ordinal)) links.discord = true;
            }
        if (Method == "google") links.google = true;
        if (Method == "discord") links.discord = true;
        return links;
    }

    public static void SignOut()
    {
        if (Ready && AuthenticationService.Instance.IsSignedIn) AuthenticationService.Instance.SignOut(true);
        else if (Ready && AuthenticationService.Instance.SessionTokenExists) AuthenticationService.Instance.ClearSessionToken();
        Forget();
    }

    /// <summary>The summary of the cloud copy, or null when there is none yet.</summary>
    public static async Task<CloudInfo> GetInfoAsync()
    {
        var items = await CloudSaveService.Instance.Data.Player.LoadAsync(new HashSet<string> { InfoKey });
        if (items == null || !items.TryGetValue(InfoKey, out var item) || item == null) return null;
        string json = item.Value.GetAsString();
        return string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<CloudInfo>(json);
    }

    /// <summary>SAVE TO CLOUD: uploads this PC's save (replacing the cloud copy).</summary>
    public static async Task<CloudInfo> UploadAsync()
    {
        string err = SaveTransfer.BuildExportText(out string text, out SaveExport export);
        if (err != null) throw new Exception("Could not read your save: " + err);
        byte[] bytes = Encoding.UTF8.GetBytes(text);
        await CloudSaveService.Instance.Files.Player.SaveAsync(SaveFileKey, bytes);
        var info = new CloudInfo
        {
            savedAt = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ"),
            characterName = export.characterName, cardCount = export.cardCount, highestLocation = export.highestLocation,
            gold = export.save.gold, diamonds = export.save.diamonds, gameVersion = Application.version, bytes = bytes.Length,
        };
        await CloudSaveService.Instance.Data.Player.SaveAsync(new Dictionary<string, object> { { InfoKey, JsonUtility.ToJson(info) } });
        return info;
    }

    /// <summary>LOAD FROM CLOUD, step 1: downloads and checks the cloud copy (nothing changes yet).</summary>
    public static async Task<string> DownloadAsync()
    {
        byte[] bytes = await CloudSaveService.Instance.Files.Player.LoadBytesAsync(SaveFileKey);
        if (bytes == null || bytes.Length == 0) throw new Exception("No cloud save yet.");
        string text = Encoding.UTF8.GetString(bytes);
        string err = SaveTransfer.PeekText(text, out _);
        if (err != null) throw new Exception("The cloud save can't be loaded: " + err + ".");
        return text;
    }

    public static string Describe(CloudInfo i)
    {
        if (i == null) return "No cloud save yet.";
        string when = DateTime.TryParse(i.savedAt, null, System.Globalization.DateTimeStyles.RoundtripKind, out var dt)
            ? dt.ToLocalTime().ToString("dd MMM yyyy HH:mm") : i.savedAt;
        return $"<b>{i.characterName}</b>  |  {i.cardCount} cards  |  LOC {i.highestLocation}  |  {i.gold:N0} gold, {i.diamonds:N0} diamonds  |  saved {when} (v{i.gameVersion})";
    }

    /// <summary>A short, player-friendly reason for a failed cloud action.</summary>
    public static string Explain(Exception ex)
    {
        while (ex is AggregateException ag && ag.InnerException != null) ex = ag.InnerException;
        if (ex is OperationCanceledException) return "Login cancelled.";
        if (ex is TimeoutException) return ex.Message;
        string m = ex.Message ?? "";
        string low = m.ToLowerInvariant();
        if (ex is RequestFailedException rf && rf.ErrorCode == CommonErrorCodes.TransportError)
            return "Can't reach the cloud. Check your internet connection and try again.";
        if (low.Contains("wrong_username_password") || low.Contains("invalid username or password") || low.Contains("wrong username"))
            return "Wrong username or password.";
        if (low.Contains("already has its own anigame account")) return m;
        if (low.Contains("already has") && low.Contains("username"))
            return "This account already has a username and password.";
        if (low.Contains("already exists") || low.Contains("username_exists") || low.Contains("conflict"))
            return "That username is taken. Pick another one, or LOG IN if it's yours.";
        if (low.Contains("password") && (low.Contains("invalid") || low.Contains("requirement")))
            return "That password doesn't fit the rules: 8-30 characters with an upper-case letter, a lower-case letter, a number and a symbol.";
        if (low.Contains("username") && low.Contains("invalid"))
            return "That username doesn't fit the rules: 3-20 letters, numbers or . - @ _";
        if (low.Contains("not configured") || low.Contains("provider") && low.Contains("disabled"))
            return "This kind of login isn't switched on for the game yet.";
        if (ex is RequestFailedException) return "The cloud refused that: " + m;
        return m;
    }

    // ---------------------------------------------------------------- helpers

    static void PrepareForNewLogin(IAuthenticationService auth)
    {
        if (auth.IsSignedIn) auth.SignOut(true);
        else if (auth.SessionTokenExists) auth.ClearSessionToken();
    }

    static void Remember(string method, string name)
    {
        PlayerPrefs.SetString(PrefMethod, method);
        PlayerPrefs.SetString(PrefName, name ?? "");
        PlayerPrefs.SetString(PrefPlayer, AuthenticationService.Instance.PlayerId ?? "");
        PlayerPrefs.Save();
    }

    static void Forget()
    {
        PlayerPrefs.DeleteKey(PrefMethod);
        PlayerPrefs.DeleteKey(PrefName);
        PlayerPrefs.DeleteKey(PrefPlayer);
        PlayerPrefs.Save();
    }

    static string RandomUrlSafe(int bytes)
    {
        var b = new byte[bytes];
        using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(b);
        return UrlSafe(b);
    }

    static string UrlSafe(byte[] b) => Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    /// <summary>Runs on a worker thread: waits for the browser to come back to http://127.0.0.1:port/anigame-login.</summary>
    static string WaitForCode(TcpListener listener, string state, CancellationToken cancel)
    {
        var deadline = DateTime.UtcNow.AddMinutes(LoginMinutes);
        while (true)
        {
            cancel.ThrowIfCancellationRequested();
            if (DateTime.UtcNow > deadline) throw new TimeoutException("The login took too long. Try again.");
            if (!listener.Pending()) { Thread.Sleep(100); continue; }
            using (var client = listener.AcceptTcpClient())
            {
                client.ReceiveTimeout = 5000;
                client.SendTimeout = 5000;
                var stream = client.GetStream();
                string target = ReadRequestTarget(stream);
                if (target == null || !target.StartsWith("/anigame-login", StringComparison.Ordinal))
                {
                    Respond(stream, 404, "Not found", "");
                    continue;
                }
                var q = ParseQuery(target);
                if (!q.TryGetValue("state", out string gotState) || gotState != state)
                {
                    Respond(stream, 400, "Old login", "This login page belongs to an older login attempt. Go back to AniGame and try again.");
                    continue;
                }
                if (q.TryGetValue("error", out string error) && error.Length > 0)
                {
                    Respond(stream, 200, "Login failed", error + " Go back to AniGame and try again.");
                    throw new Exception(error);
                }
                if (!q.TryGetValue("code", out string code) || code.Length == 0)
                {
                    Respond(stream, 400, "Login failed", "No login code came back. Go back to AniGame and try again.");
                    throw new Exception("No login code came back from the browser.");
                }
                Respond(stream, 200, "Logged in", "You're logged in to AniGame. You can close this tab and go back to the game.");
                return code;
            }
        }
    }

    static string ReadRequestTarget(Stream stream)
    {
        var buffer = new byte[8192];
        int total = 0;
        try
        {
            while (total < buffer.Length)
            {
                int n = stream.Read(buffer, total, buffer.Length - total);
                if (n <= 0) break;
                total += n;
                if (Encoding.ASCII.GetString(buffer, 0, total).Contains("\r\n")) break;
            }
        }
        catch (IOException) { }
        string head = Encoding.ASCII.GetString(buffer, 0, total);
        int eol = head.IndexOf("\r\n", StringComparison.Ordinal);
        string line = eol >= 0 ? head.Substring(0, eol) : head;
        var parts = line.Split(' ');
        return parts.Length >= 2 && parts[0] == "GET" ? parts[1] : null;
    }

    static Dictionary<string, string> ParseQuery(string target)
    {
        var q = new Dictionary<string, string>();
        int i = target.IndexOf('?');
        if (i < 0) return q;
        foreach (var pair in target.Substring(i + 1).Split('&'))
        {
            int eq = pair.IndexOf('=');
            string k = eq >= 0 ? pair.Substring(0, eq) : pair, v = eq >= 0 ? pair.Substring(eq + 1) : "";
            q[Uri.UnescapeDataString(k.Replace('+', ' '))] = Uri.UnescapeDataString(v.Replace('+', ' '));
        }
        return q;
    }

    static void Respond(Stream stream, int code, string title, string text)
    {
        string html = "<!doctype html><html><head><meta charset=\"utf-8\"><title>AniGame - " + WebUtility.HtmlEncode(title) + "</title></head>" +
                      "<body style=\"font-family:'Segoe UI',system-ui,sans-serif;background:#12151c;color:#e6e9ef;text-align:center;padding-top:15vh\">" +
                      "<h1 style=\"color:#ffd54f\">" + WebUtility.HtmlEncode(title) + "</h1><p style=\"font-size:18px\">" + WebUtility.HtmlEncode(text) + "</p></body></html>";
        byte[] body = Encoding.UTF8.GetBytes(html);
        string reason = code == 200 ? "OK" : code == 404 ? "Not Found" : "Bad Request";
        byte[] headBytes = Encoding.ASCII.GetBytes($"HTTP/1.1 {code} {reason}\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: {body.Length}\r\nCache-Control: no-store\r\nConnection: close\r\n\r\n");
        try { stream.Write(headBytes, 0, headBytes.Length); stream.Write(body, 0, body.Length); stream.Flush(); }
        catch (IOException) { }
    }

    static async Task<RedeemReply> Redeem(string code, string verifier, string linkToken)
    {
        byte[] body = Encoding.UTF8.GetBytes(JsonUtility.ToJson(new RedeemRequest { code = code, verifier = verifier, linkToken = linkToken ?? "" }));
        using (var request = new UnityWebRequest(Server + "/auth/redeem", UnityWebRequest.kHttpVerbPOST))
        {
            request.uploadHandler = new UploadHandlerRaw(body);
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("Content-Type", "application/json");
            request.timeout = 100;
            var done = new TaskCompletionSource<bool>();
            request.SendWebRequest().completed += _ => done.TrySetResult(true);
            await done.Task;
            RedeemReply reply = null;
            try { reply = JsonUtility.FromJson<RedeemReply>(request.downloadHandler.text ?? ""); }
            catch (Exception) { reply = null; }
            if (request.result == UnityWebRequest.Result.Success && reply != null && !string.IsNullOrEmpty(reply.accessToken)) return reply;
            if (reply != null && !string.IsNullOrEmpty(reply.detail)) throw new Exception(reply.detail);
            if (request.result == UnityWebRequest.Result.ConnectionError) throw new Exception("Can't reach the login server. Check your internet connection and try again.");
            throw new Exception("The login server refused the login (" + request.responseCode + "). Try again.");
        }
    }
}
