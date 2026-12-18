using System.Collections.Concurrent;
using System.Security.Cryptography;

namespace BattleLogAnalyzer.Services;

/// <summary>
/// Short-lived, in-memory storage for logs the game sends with ANALYZE IN BROWSER: the game posts the log, gets an id,
/// and opens the page on "?log=&lt;id&gt;", which reads it back. Nothing is written to disk; a log is deleted after
/// <see cref="Lifetime"/> (or sooner when the free server restarts). Capped in count and size so it can't fill memory.
/// </summary>
public class LogInbox
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromHours(1);
    const int MaxEntries = 300;
    const long MaxTotalChars = 120L * 1024 * 1024; // ~240 MB of UTF-16 at most

    record Entry(string Text, DateTime Added);
    readonly ConcurrentDictionary<string, Entry> entries = new();
    long totalChars;

    /// <summary>Stores a log and returns its id.</summary>
    public string Add(string text)
    {
        Sweep();
        lock (entries)
        {
            // make room: oldest first
            while (entries.Count >= MaxEntries || (totalChars + text.Length > MaxTotalChars && !entries.IsEmpty))
            {
                var oldest = entries.OrderBy(e => e.Value.Added).First();
                if (entries.TryRemove(oldest.Key, out var gone)) totalChars -= gone.Text.Length;
            }
            string id = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
            entries[id] = new Entry(text, DateTime.UtcNow);
            totalChars += text.Length;
            return id;
        }
    }

    /// <summary>The log for an id, or null when it is unknown or expired.</summary>
    public string? Get(string id)
    {
        Sweep();
        return entries.TryGetValue(id, out var e) ? e.Text : null;
    }

    void Sweep()
    {
        var cutoff = DateTime.UtcNow - Lifetime;
        foreach (var kv in entries)
            if (kv.Value.Added < cutoff && entries.TryRemove(kv.Key, out var gone))
                Interlocked.Add(ref totalChars, -gone.Text.Length);
    }
}
