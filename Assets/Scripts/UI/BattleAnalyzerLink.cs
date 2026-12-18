using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

/// <summary>
/// ANALYZE IN BROWSER (Dec 2026): sends a battle log (<see cref="BattleLogFile"/>) to the online Battle Log Analyzer and
/// opens it in the player's browser. The log goes to the analyzer's short-lived inbox (POST /api/inbox, kept in memory
/// for 1 hour, then deleted) and the browser opens on "?log=&lt;id&gt;". No file is saved. If the analyzer can't be
/// reached, the log is saved to persistentDataPath/BattleLogs instead and the analyzer page opens so it can be dropped
/// there. Used by the 1v1 and 3v3 result screens.
/// </summary>
public static class BattleAnalyzerLink
{
    /// <summary>The online analyzer (Tools/BattleLogAnalyzer, hosted on Render's free plan).</summary>
    public const string Url = "https://anigame-battle-log-analyzer.onrender.com";

    /// <summary>The free server sleeps when unused and can take about a minute to wake up.</summary>
    const int TimeoutSeconds = 100;

    [Serializable] class InboxRequest { public string text; }
    [Serializable] class InboxReply { public string id; public string url; }

    /// <summary>Uploads <paramref name="logText"/> and opens the analysis. <paramref name="status"/> gets short messages
    /// for the button / hint (rich text). <paramref name="fallbackName"/> names the file saved when it can't be sent.</summary>
    public static IEnumerator Send(string logText, string fallbackName, Action<string> status)
    {
        if (string.IsNullOrEmpty(logText)) { status?.Invoke("<color=#FF6B6B>The log is empty.</color>"); yield break; }
        status?.Invoke("Sending to the analyzer... (it can take up to a minute to wake up)");
        byte[] body = Encoding.UTF8.GetBytes(JsonUtility.ToJson(new InboxRequest { text = logText }));
        using (var request = new UnityWebRequest(Url + "/api/inbox", UnityWebRequest.kHttpVerbPOST))
        {
            request.uploadHandler = new UploadHandlerRaw(body);
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("Content-Type", "application/json");
            request.timeout = TimeoutSeconds;
            yield return request.SendWebRequest();

            InboxReply reply = null;
            if (request.result == UnityWebRequest.Result.Success)
            {
                try { reply = JsonUtility.FromJson<InboxReply>(request.downloadHandler.text); }
                catch (Exception) { reply = null; }
            }
            if (reply != null && !string.IsNullOrEmpty(reply.id))
            {
                Application.OpenURL(Url + "/?log=" + UnityWebRequest.EscapeURL(reply.id));
                status?.Invoke("<color=#7CFC6A>Opened in your browser</color>");
                SfxSynth.Play("buff", 0.6f);
                yield break;
            }

            // Couldn't send it: keep the log as a file and open the page so it can be dropped there
            string why = request.result == UnityWebRequest.Result.Success ? "unexpected reply" : request.error;
            try
            {
                string dir = System.IO.Path.Combine(Application.persistentDataPath, "BattleLogs");
                System.IO.Directory.CreateDirectory(dir);
                string path = System.IO.Path.Combine(dir, fallbackName + ".txt");
                System.IO.File.WriteAllText(path, logText);
                Application.OpenURL(Url + "/");
                status?.Invoke($"<color=#FFB23D>Couldn't reach the analyzer ({why}). Saved {System.IO.Path.GetFileName(path)}: drop it on the page.</color>");
            }
            catch (Exception ex)
            {
                status?.Invoke($"<color=#FF6B6B>Couldn't reach the analyzer ({why}) or save the log: {ex.Message}</color>");
            }
        }
    }

    public const string Tooltip = "<b>Analyze in browser</b>\nSends this battle's log to the online Battle Log Analyzer and opens it in your browser: " +
                                  "why you won or lost, the HP race, counters and a replay. The log is kept for 1 hour, then deleted.";
}
