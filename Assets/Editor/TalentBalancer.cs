using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>Settings of one balancing run (Tools > AniGame > Talent Balancer, bridge "balance").</summary>
[Serializable]
public class TalentBalancerSettings
{
    [Tooltip("Win rate every talent should have.")]
    public float target = 0.5f;
    [Tooltip("1v1: a talent counts as balanced within target +- this (0.05 = 45-55%).")]
    public float tolerance1v1 = 0.05f;
    [Tooltip("3v3: a talent counts as balanced within target +- this.")]
    public float tolerance3v3 = 0.05f;
    [Tooltip("1v1 battles per opponent: one per rarity (Common ... God = 9) per pass, sides swapped. 18 = every rarity twice.")]
    public int pairBattles = 18;
    [Tooltip("3v3 battles per talent: its team (the talent on one card) vs a random team; random rarities.")]
    public int teamBattles = 240;
    [Tooltip("Cheaper battle counts used to find which number of a talent matters most.")]
    public int probePairBattles = 9;
    public int probeTeamBattles = 120;
    [Tooltip("Passes over the talents (each pass measures everything again, then tunes the ones outside the band; a talent stuck with one number gets another one in the next pass).")]
    public int rounds = 3;
    [Tooltip("Most measurements per talent per pass while searching for its value.")]
    public int maxSteps = 4;
    [Tooltip("A number may go down to this x its original value...")]
    public float minRatio = 0.4f;
    [Tooltip("...and up to this x its original value.")]
    public float maxRatio = 2.5f;
    public int seed = 1;
    [Tooltip("Talents (names) that are measured but never changed.")]
    public List<string> locked = new List<string>();

    public static TalentBalancerSettings Quick() => new TalentBalancerSettings
    {
        pairBattles = 9, teamBattles = 150, probePairBattles = 9, probeTeamBattles = 90, rounds = 2, maxSteps = 3,
    };

    public string Text => $"1v1 {pairBattles}/opponent, 3v3 {teamBattles}/talent, {rounds} pass(es), band {(target - tolerance1v1) * 100f:0}-{(target + tolerance1v1) * 100f:0}% (1v1) / {(target - tolerance3v3) * 100f:0}-{(target + tolerance3v3) * 100f:0}% (3v3), numbers x{minRatio:0.##}-x{maxRatio:0.##}";
}

/// <summary>One number of a talent the balancer changed.</summary>
[Serializable]
public class BalancerChange
{
    public string field;
    public bool isInt;
    public double oldValue, newValue;

    public bool Changed => Math.Abs(newValue - oldValue) > 1e-6;
    public string OldText => Fmt(oldValue);
    public string NewText => Fmt(newValue);
    public string Text => $"{field} {OldText} -> {NewText}";
    string Fmt(double v) => isInt ? ((int)Math.Round(v)).ToString() : v.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture);
}

/// <summary>One talent in a balancing result.</summary>
[Serializable]
public class BalancerEntry
{
    public string talent;
    public bool active;
    public List<BalancerChange> changes = new List<BalancerChange>();
    public string knobs = "";          // the numbers it tried, in order
    public float before1v1 = -1f, before3v3 = -1f, after1v1 = -1f, after3v3 = -1f;
    public string status = "";         // ok, balanced, improved, opposite, limit, stuck, no knob, locked
    public string note = "";
    public bool apply = true;          // the window's tick box

    public bool Changed => changes != null && changes.Any(c => c.Changed);
    public string ChangeText => changes == null ? "" : string.Join("; ", changes.Where(c => c.Changed).Select(c => c.Text));
}

[Serializable]
public class BalancerResult
{
    public string started, finished;
    public bool complete;
    public bool applied;
    public int battles, errors;
    public float minutes;
    public TalentBalancerSettings settings;
    public List<BalancerEntry> entries = new List<BalancerEntry>();

    public int ChangedCount => entries.Count(e => e.Changed);
    public int Balanced(bool after) => entries.Count(e => InBand(e, after));

    public bool InBand(BalancerEntry e, bool after)
    {
        float r1 = after ? e.after1v1 : e.before1v1, r3 = after ? e.after3v3 : e.before3v3;
        if (r1 < 0f || r3 < 0f || settings == null) return false;
        return Mathf.Abs(r1 - settings.target) <= settings.tolerance1v1 + 1e-4f && Mathf.Abs(r3 - settings.target) <= settings.tolerance3v3 + 1e-4f;
    }
}

/// <summary>
/// Automatic talent balancing. Measures every talent in 1v1 (each against every other, every rarity) and 3v3
/// (the talent on one card of a random team against a random team, random rarities), then, for each talent outside
/// the band, finds which of its own numbers moves its win rate the most and searches a value that brings it into
/// 45-55% in both modes. Battles use fixed seeds (common random numbers), so a change in a number is measured
/// against exactly the same battles. Runs in the background (EditorApplication.update); the assets keep their
/// numbers until APPLY. Changes stay in memory only while it runs and are undone on recompile / Play / stop.
/// </summary>
public static class TalentBalancer
{
    const int Tiers = GameRules.MaxTier + 1; // Common ... God

    // ---- public state (window, bridge)
    public static BalancerResult Last;
    public static bool Running => job != null;
    public static string Phase = "";
    public static int Done, Total;
    public static float PhaseProgress => Total <= 0 ? 0f : Mathf.Clamp01(Done / (float)Total);
    public static int Battles => battles;
    public static double Elapsed => job == null ? 0 : (DateTime.Now - startTime).TotalSeconds;
    public static event Action Changed;

    public static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/TalentBalancer"));
    static string JsonPath => Path.Combine(Folder, "last_result.json");

    // ---- run state
    static IEnumerator job;
    static TalentBalancerSettings S;
    static List<Talent> talents;
    static List<Talent> allActives, allPassives;
    static readonly Dictionary<(Talent, FieldInfo), object> originals = new Dictionary<(Talent, FieldInfo), object>();
    static readonly Dictionary<Talent, FieldInfo> knobCache = new Dictionary<Talent, FieldInfo>();      // the number being tuned now
    static readonly Dictionary<Talent, List<FieldInfo>> tried = new Dictionary<Talent, List<FieldInfo>>(); // every number it has used
    static readonly HashSet<Talent> needNewKnob = new HashSet<Talent>();   // stuck with its number: the next pass picks another
    static readonly HashSet<Talent> noKnob = new HashSet<Talent>();
    static Dictionary<Talent, BalancerEntry> entries;
    static int battles, errors;
    static DateTime startTime;
    static string startedText;

    // =============================================================== start / stop

    public static string Start(TalentBalancerSettings settings)
    {
        if (job != null) return "balance: already running - " + Phase;
        if (EditorApplication.isPlayingOrWillChangePlaymode) return "balance: stop Play mode first";
        var db = CardDatabase.Instance;
        if (db == null || db.talents == null || db.talents.Count == 0) return "balance: no CardDatabase / talents";
        S = settings ?? new TalentBalancerSettings();
        S.pairBattles = Mathf.Clamp(S.pairBattles, 1, 200);
        S.teamBattles = Mathf.Clamp(S.teamBattles, 10, 5000);
        S.probePairBattles = Mathf.Clamp(S.probePairBattles, 1, 200);
        S.probeTeamBattles = Mathf.Clamp(S.probeTeamBattles, 10, 5000);
        S.rounds = Mathf.Clamp(S.rounds, 1, 10);
        S.maxSteps = Mathf.Clamp(S.maxSteps, 1, 10);
        talents = TeamSimulator.AllTalents();
        allActives = talents.Where(t => t.IsActive && Talent.InRandomPools(t)).ToList();   // random partners / enemies
        allPassives = talents.Where(t => !t.IsActive && Talent.InRandomPools(t)).ToList();
        originals.Clear();
        knobCache.Clear();
        tried.Clear();
        needNewKnob.Clear();
        noKnob.Clear();
        slopes.Clear();
        entries = talents.ToDictionary(t => t, t => new BalancerEntry { talent = t.DisplayName, active = t.IsActive });
        battles = 0; errors = 0;
        startTime = DateTime.Now;
        startedText = startTime.ToString("yyyy-MM-dd HH:mm");
        job = Run();
        EditorApplication.update -= Tick;
        EditorApplication.update += Tick;
        AssemblyReloadEvents.beforeAssemblyReload -= OnBeforeReload;
        AssemblyReloadEvents.beforeAssemblyReload += OnBeforeReload;
        EditorApplication.playModeStateChanged -= OnPlayMode;
        EditorApplication.playModeStateChanged += OnPlayMode;
        EditorApplication.quitting -= OnQuit;
        EditorApplication.quitting += OnQuit;
        Phase = "starting";
        return $"balance: started - {talents.Count} talents, {S.Text}. Progress: balancestatus (or the Talent Balancer window).";
    }

    /// <summary>Stops a run: every number goes back to its original value; what was found so far is kept as an unfinished result.</summary>
    public static string Stop(string reason = "stopped")
    {
        if (job == null) return "balance: not running";
        job = null;
        var r = BuildResult(false);
        RestoreAll();
        Unhook();
        r.finished = DateTime.Now.ToString("yyyy-MM-dd HH:mm") + $" ({reason})";
        Save(r);
        Last = r;
        Phase = $"{reason}: numbers restored, {r.ChangedCount} unfinished suggestion(s) kept";
        Log("balance: " + Phase);
        Changed?.Invoke();
        return "balance: " + Phase;
    }

    static void OnBeforeReload() { if (job != null) Stop("recompile"); }
    static void OnPlayMode(PlayModeStateChange s) { if (s == PlayModeStateChange.ExitingEditMode && job != null) Stop("Play mode"); }
    static void OnQuit() { if (job != null) { job = null; RestoreAll(); } }

    static void Unhook()
    {
        EditorApplication.update -= Tick;
        AssemblyReloadEvents.beforeAssemblyReload -= OnBeforeReload;
        EditorApplication.playModeStateChanged -= OnPlayMode;
        EditorApplication.quitting -= OnQuit;
    }

    static double lastLogTime;

    static void Tick()
    {
        if (job == null) { Unhook(); return; }
        // focused: short slices so the editor stays usable; in the background: long slices
        double budget = UnityEditorInternal.InternalEditorUtility.isApplicationActive ? 0.06 : 0.3;
        var sw = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            while (job != null && sw.Elapsed.TotalSeconds < budget)
                if (!job.MoveNext()) { job = null; Unhook(); }
        }
        catch (Exception ex)
        {
            Debug.LogException(ex);
            Stop("error: " + ex.Message);
            return;
        }
        if (EditorApplication.timeSinceStartup - lastLogTime > 60)
        {
            lastLogTime = EditorApplication.timeSinceStartup;
            if (job != null) Log("balance: " + Status());
        }
        Changed?.Invoke();
    }

    public static string Status()
    {
        if (job == null) return Last == null ? "idle" : $"idle - last run {Last.finished}: {Last.ChangedCount} talents changed, {Last.Balanced(false)} -> {Last.Balanced(true)} balanced of {Last.entries.Count}";
        double sec = Elapsed;
        return $"{Phase}  ({Done:N0}/{Total:N0})  {battles:N0} battles in {sec / 60:0.0} min ({(sec > 0 ? battles / sec : 0):0}/s)";
    }

    static void Log(string s)
    {
        try { AniGameDevBridge.Append(s); } catch { }
    }

    // =============================================================== the run

    static IEnumerator Run()
    {
        int n = talents.Count;
        var r1 = new float[n];
        var r3 = new float[n];
        for (int round = 1; round <= S.rounds; round++)
        {
            var m = MeasureAll(round, r1, r3, $"Pass {round}/{S.rounds}");
            while (m.MoveNext()) yield return null;
            if (round == 1)
                for (int i = 0; i < n; i++) { entries[talents[i]].before1v1 = r1[i]; entries[talents[i]].before3v3 = r3[i]; }

            var todo = Enumerable.Range(0, n)
                .Where(i => Penalty(r1[i], r3[i]) > 0f && !IsLocked(talents[i]) && !noKnob.Contains(talents[i]))
                .OrderByDescending(i => Penalty(r1[i], r3[i])).ToList();
            Log($"balance: pass {round}: {n - todo.Count}/{n} talents inside the band or skipped, tuning {todo.Count}");
            for (int q = 0; q < todo.Count; q++)
            {
                int x = todo[q];
                var tune = Tune(x, r1[x], r3[x], $"Pass {round}/{S.rounds} - tuning {q + 1}/{todo.Count}: {talents[x].DisplayName}");
                while (tune.MoveNext()) yield return null;
            }
            if (todo.Count == 0) break;
        }
        var fin = MeasureAll(0, r1, r3, "Final check");
        while (fin.MoveNext()) yield return null;
        for (int i = 0; i < n; i++) { entries[talents[i]].after1v1 = r1[i]; entries[talents[i]].after3v3 = r3[i]; }

        var result = BuildResult(true);
        RestoreAll();
        result.finished = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
        Save(result);
        Last = result;
        Phase = $"done: {result.ChangedCount} talents changed, balanced {result.Balanced(false)} -> {result.Balanced(true)} of {result.entries.Count} (not applied yet)";
        Log("balance: " + Phase + "\n" + Summary(result, 12) + "\nFiles: " + Folder);
        job = null;
        Unhook();
        Changed?.Invoke();
    }

    static bool IsLocked(Talent t) => S.locked != null && S.locked.Any(l => string.Equals(l?.Trim(), t.DisplayName, StringComparison.OrdinalIgnoreCase));

    static float Penalty(float r1, float r3)
    {
        float a = Mathf.Max(0f, Mathf.Abs(r1 - S.target) - S.tolerance1v1);
        float b = Mathf.Max(0f, Mathf.Abs(r3 - S.target) - S.tolerance3v3);
        return a * a + b * b;
    }

    /// <summary>Signed combined error: positive = too strong.</summary>
    static float Error(float r1, float r3) => (r1 - S.target) + (r3 - S.target);

    // =============================================================== measurements

    static IEnumerator MeasureAll(int round, float[] r1, float[] r3, string label)
    {
        int n = talents.Count;
        var wins = new double[n];
        var games = new int[n];
        Phase = label + " - 1v1 matrix";
        Done = 0;
        Total = n * (n - 1) / 2 * S.pairBattles;
        for (int i = 0; i < n; i++)
            for (int j = i + 1; j < n; j++)
                for (int k = 0; k < S.pairBattles; k++)
                {
                    double a = Battle1v1(i, j, k);
                    wins[i] += a; wins[j] += 1 - a;
                    games[i]++; games[j]++;
                    Done++;
                    yield return null;
                }
        for (int i = 0; i < n; i++) r1[i] = games[i] == 0 ? S.target : (float)(wins[i] / games[i]);

        Phase = label + " - 3v3";
        Done = 0;
        Total = n * S.teamBattles;
        var holder = new float[1];
        for (int x = 0; x < n; x++)
        {
            var e = Measure3v3(x, S.teamBattles, holder, false);
            while (e.MoveNext()) yield return null;
            r3[x] = holder[0];
        }
    }

    static IEnumerator Measure1v1Row(int x, int per, float[] result, bool counts)
    {
        double w = 0; int g = 0;
        for (int j = 0; j < talents.Count; j++)
        {
            if (j == x) continue;
            int i0 = Math.Min(x, j), j0 = Math.Max(x, j);
            for (int k = 0; k < per; k++)
            {
                double a = Battle1v1(i0, j0, k);
                w += x == i0 ? a : 1 - a;
                g++;
                if (counts) Done++;
                yield return null;
            }
        }
        result[0] = g == 0 ? S.target : (float)(w / g);
    }

    static IEnumerator Measure3v3(int x, int count, float[] result, bool counts)
    {
        var X = talents[x];
        var acts = allActives.Where(t => t != X).ToList();
        var pas = allPassives.Where(t => t != X).ToList();
        var all = talents.Where(t => t != X).ToList();
        double w = 0; int g = 0;
        for (int k = 0; k < count; k++)
        {
            w += Battle3v3(x, k, acts, pas, all);
            g++;
            Done++;
            yield return null;
        }
        result[0] = g == 0 ? S.target : (float)(w / g);
    }

    /// <summary>Talent i (A) vs talent j (B), battle k: rarity k % 9 for both cards, sides alternate. Returns A's score (1 / 0.5 / 0).</summary>
    static double Battle1v1(int i, int j, int k)
    {
        var rarity = (CardRarity)(k % Tiers);
        bool aFirst = (k + k / Tiers) % 2 == 0;
        var ra = Make(rarity, talents[i]);
        var rb = Make(rarity, talents[j]);
        int seed = S.seed * 100003 + i * 1009 + j * 31 + k;
        var engine = aFirst ? new BattleEngine(ra, rb, seed) : new BattleEngine(rb, ra, seed);
        BattleState st;
        try { st = engine.RunToEnd(); }
        catch (Exception ex) { errors++; if (errors < 5) Debug.LogException(ex); return 0.5; }
        battles++;
        bool aWon = aFirst ? st == BattleState.PlayerWon : st == BattleState.EnemyWon;
        bool bWon = aFirst ? st == BattleState.EnemyWon : st == BattleState.PlayerWon;
        return aWon ? 1 : bWon ? 0 : 0.5;
    }

    static CardRuntime Make(CardRarity rarity, Talent t)
    {
        var inst = new CardInstance { uid = 1, rarity = rarity, build = new BuildData { element = CardElement.Neutral, name = t.DisplayName } };
        var rt = CardRuntime.ForBuild(inst, inst.build);
        rt.talents.Clear();
        rt.talent = null;
        rt.AddTalent(t);
        rt.talent = t;
        return rt;
    }

    /// <summary>The talent on the first card of team X (random rarity; God cards get a random partner talent) vs a random
    /// team, battle k (fixed seed, so every value of a number is tested on the same teams). Returns X's score.</summary>
    static double Battle3v3(int x, int k, List<Talent> acts, List<Talent> pas, List<Talent> all)
    {
        var X = talents[x];
        int seed = S.seed * 7919 + x * 104729 + k * 13;
        var rng = new System.Random(seed);
        var a = new List<TeamMember>();
        var b = new List<TeamMember>();
        var slot = new TeamSimSlot { setRarity = true, rarity = (CardRarity)rng.Next(Tiers) };
        if (slot.IsGod && !X.IsActive) slot.talent2 = X.DisplayName; else slot.talent = X.DisplayName;
        a.Add(TeamSimulator.MakeMember(slot, rng, true, acts, pas, all));
        for (int m = 0; m < 2; m++) a.Add(TeamSimulator.MakeMember(new TeamSimSlot { setRarity = true, rarity = (CardRarity)rng.Next(Tiers) }, rng, true, acts, pas, all));
        for (int m = 0; m < 3; m++) b.Add(TeamSimulator.MakeMember(new TeamSimSlot { setRarity = true, rarity = (CardRarity)rng.Next(Tiers) }, rng, true, acts, pas, all));
        bool xPlayer = k % 2 == 0;
        var ta = CardRuntime.ForTeam("Team X", a);
        var tb = CardRuntime.ForTeam("Team R", b);
        var engine = xPlayer ? new BattleEngine(ta, tb, seed) : new BattleEngine(tb, ta, seed);
        BattleState st;
        try { st = engine.RunToEnd(); }
        catch (Exception ex) { errors++; if (errors < 5) Debug.LogException(ex); return 0.5; }
        battles++;
        bool xWon = xPlayer ? st == BattleState.PlayerWon : st == BattleState.EnemyWon;
        bool xLost = xPlayer ? st == BattleState.EnemyWon : st == BattleState.PlayerWon;
        return xWon ? 1 : xLost ? 0 : 0.5;
    }

    // =============================================================== tuning one talent

    struct Point { public double v; public float r1, r3; }

    /// <summary>What the search minimises: distance outside the bands, plus a small pull toward the target itself.</summary>
    static float Score(float r1, float r3)
    {
        float d1 = r1 - S.target, d3 = r3 - S.target;
        return Penalty(r1, r3) + 0.05f * (d1 * d1 + d3 * d3);
    }

    /// <summary>The value that a straight-line model of both win rates says is best, within [a, b].
    /// s1 / s3 = change of the 1v1 / 3v3 win rate per +100% of the original value.</summary>
    static double BestByModel(double vNow, float r1, float r3, float s1, float s3, double orig, double a, double b, out float predicted)
    {
        double best = vNow;
        predicted = Score(r1, r3);
        double scale = Math.Max(1e-9, Math.Abs(orig));
        for (int i = 0; i <= 240; i++)
        {
            double v = a + (b - a) * i / 240.0;
            double rel = (v - vNow) / scale;
            float p = Score(Mathf.Clamp01(r1 + s1 * (float)rel), Mathf.Clamp01(r3 + s3 * (float)rel)) + 0.002f * (float)Math.Abs(rel); // small moves first
            if (p < predicted - 1e-7f) { predicted = p; best = v; }
        }
        return best;
    }

    static IEnumerator Tune(int x, float base1, float base3, string label)
    {
        var t = talents[x];
        var entry = entries[t];
        var h1 = new float[1];
        var h3 = new float[1];

        // 1. Which number? Probe each candidate with cheaper measurements (the same battles before and after), and
        //    keep the one whose straight-line model can bring BOTH modes closest to the band.
        knobCache.TryGetValue(t, out var knob);
        if (knob == null || needNewKnob.Contains(t))
        {
            needNewKnob.Remove(t);
            if (!tried.TryGetValue(t, out var used)) tried[t] = used = new List<FieldInfo>();
            var candidates = Candidates(t).Where(f => !used.Contains(f)).ToList();
            if (candidates.Count == 0 && knob == null) { noKnob.Add(t); entry.status = "no knob"; entry.note = "no numbers to change"; yield break; }
            Phase = label + " - finding its key number";
            Done = 0;
            Total = (candidates.Count + 1) * ((talents.Count - 1) * S.probePairBattles + S.probeTeamBattles);
            var p1 = Measure1v1Row(x, S.probePairBattles, h1, true); while (p1.MoveNext()) yield return null;
            var p3 = Measure3v3(x, S.probeTeamBattles, h3, false); while (p3.MoveNext()) yield return null;
            float c1 = h1[0], c3 = h3[0];
            FieldInfo best = null;
            float bestPred = float.MaxValue, bestSens = 0f, bs1 = 0f, bs3 = 0f;
            var notes = new List<string>();
            foreach (var f in candidates)
            {
                double v = Get(t, f), orig = Original(t, f);
                var (lo, hi) = Bounds(f, orig);
                double step = f.FieldType == typeof(int) ? Math.Max(1, Math.Round(Math.Abs(v) * 0.3)) : Math.Abs(v) * 0.3;
                double up = Snap(f, v + step <= hi ? v + step : Math.Max(lo, v - step));
                if (Math.Abs(up - v) < 1e-9) continue;
                Set(t, f, up);
                var q1 = Measure1v1Row(x, S.probePairBattles, h1, true); while (q1.MoveNext()) yield return null;
                var q3 = Measure3v3(x, S.probeTeamBattles, h3, false); while (q3.MoveNext()) yield return null;
                Set(t, f, v);
                double rel = (up - v) / Math.Max(1e-9, Math.Abs(orig));
                float s1 = (float)((h1[0] - c1) / rel), s3 = (float)((h3[0] - c3) / rel);
                BestByModel(v, base1, base3, s1, s3, orig, lo, hi, out float pred);
                notes.Add($"{f.Name} 1v1 {s1 * 100f:+0;-0} / 3v3 {s3 * 100f:+0;-0}");
                float sens = Mathf.Abs(s1) + Mathf.Abs(s3);
                if (sens < 0.02f) continue;
                if (pred < bestPred - 1e-5f || (Mathf.Abs(pred - bestPred) <= 1e-5f && sens > bestSens))
                { bestPred = pred; bestSens = sens; best = f; bs1 = s1; bs3 = s3; }
            }
            string sensText = "win rate points per +100% of the number: " + string.Join(", ", notes);
            if (best == null && knob == null)
            {
                noKnob.Add(t);
                entry.status = "no knob";
                entry.note = "no number moves it enough (" + sensText + ")";
                yield break;
            }
            if (best != null)
            {
                knob = best;
                knobCache[t] = knob;
                used.Add(knob);
                slopes[(t, knob)] = (bs1, bs3);
                entry.knobs = string.Join(", ", used.Select(f => f.Name));
            }
            if (notes.Count > 0) entry.note = sensText;
        }

        // 2. Search the value: each step moves to where the straight-line models of both win rates say is best
        //    (slopes re-measured from the last two points), then measures it for real. The best real point wins.
        Phase = label + $" - searching {knob.Name}";
        Done = 0;
        Total = S.maxSteps * ((talents.Count - 1) * S.pairBattles + S.teamBattles);
        double orig0 = Original(t, knob);
        var (lo0, hi0) = Bounds(knob, orig0);
        double scale0 = Math.Max(1e-9, Math.Abs(orig0));
        var pts = new List<Point> { new Point { v = Get(t, knob), r1 = base1, r3 = base3 } };
        var (m1, m3) = slopes.TryGetValue((t, knob), out var sl) ? sl : (0.3f, 0.1f);
        for (int step = 0; step < S.maxSteps; step++)
        {
            var last = pts[pts.Count - 1];
            if (Penalty(last.r1, last.r3) <= 0f && step > 0) break;
            if (pts.Count >= 2)
            {
                var prev = pts[pts.Count - 2];
                double rel = (last.v - prev.v) / scale0;
                if (Math.Abs(rel) > 1e-6)
                {
                    float n1 = (float)((last.r1 - prev.r1) / rel), n3 = (float)((last.r3 - prev.r3) / rel);
                    // trust the new slope unless it is pure noise (keeps the old sign then)
                    if (Mathf.Abs(n1) > 0.01f || Mathf.Abs(m1) < 0.01f) m1 = n1;
                    if (Mathf.Abs(n3) > 0.01f || Mathf.Abs(m3) < 0.01f) m3 = n3;
                }
            }
            double a = Math.Max(lo0, Math.Min(last.v * 0.5, last.v * 2)), b = Math.Min(hi0, Math.Max(last.v * 0.5, last.v * 2));
            double next = Snap(knob, BestByModel(last.v, last.r1, last.r3, m1, m3, orig0, a, b, out _));
            if (pts.Any(p => Math.Abs(p.v - next) < 1e-9))
            {
                // the model wants a value already tried: try halfway toward it from the best point, else stop
                var bp = pts.OrderBy(p => Score(p.r1, p.r3)).First();
                next = Snap(knob, (bp.v + next) / 2);
                if (pts.Any(p => Math.Abs(p.v - next) < 1e-9)) break;
            }
            Set(t, knob, next);
            var s1 = Measure1v1Row(x, S.pairBattles, h1, true); while (s1.MoveNext()) yield return null;
            var s3 = Measure3v3(x, S.teamBattles, h3, false); while (s3.MoveNext()) yield return null;
            pts.Add(new Point { v = next, r1 = h1[0], r3 = h3[0] });
        }
        var bestPt = pts.OrderBy(p => Score(p.r1, p.r3)).ThenBy(p => Math.Abs(p.v - orig0)).First();
        Set(t, knob, bestPt.v);
        bool inBand = Penalty(bestPt.r1, bestPt.r3) <= 0f;
        bool atBound = Math.Abs(bestPt.v - lo0) < 1e-6 || Math.Abs(bestPt.v - hi0) < 1e-6;
        float d1 = bestPt.r1 - S.target, d3 = bestPt.r3 - S.target;
        bool opposite = !inBand && Mathf.Sign(m1) != Mathf.Sign(m3) ? true
                      : Mathf.Abs(d1) > S.tolerance1v1 && Mathf.Abs(d3) > S.tolerance3v3 && Mathf.Sign(d1) != Mathf.Sign(d3);
        entry.status = inBand ? "balanced" : Math.Abs(bestPt.v - pts[0].v) < 1e-9 ? "stuck" : opposite ? "opposite" : atBound ? "limit" : "improved";
        slopes[(t, knob)] = (m1, m3);
        if (entry.status == "stuck" || entry.status == "opposite" || entry.status == "limit") needNewKnob.Add(t); // next pass: another number
        if (!inBand && opposite) entry.note = $"1v1 and 3v3 pull opposite ways with this number ({bestPt.r1 * 100f:0}% / {bestPt.r3 * 100f:0}%). " + entry.note;
        Log($"balance: {t.DisplayName}.{knob.Name} {Fmt(knob, orig0)} -> {Fmt(knob, bestPt.v)}: 1v1 {base1 * 100f:0.0}% -> {bestPt.r1 * 100f:0.0}%, 3v3 {base3 * 100f:0.0}% -> {bestPt.r3 * 100f:0.0}% ({entry.status}, {pts.Count - 1} tries)");
    }

    static readonly Dictionary<(Talent, FieldInfo), (float, float)> slopes = new Dictionary<(Talent, FieldInfo), (float, float)>();

    /// <summary>Numbers a talent can be tuned with: its public int / float fields, except 0s (usually "off") and the mana cost.</summary>
    public static List<FieldInfo> Candidates(Talent t)
    {
        var list = new List<FieldInfo>();
        foreach (var f in t.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance))
        {
            if (f.FieldType != typeof(int) && f.FieldType != typeof(float)) continue;
            if (f.Name == "manaCost") continue; // a cliff: above the mana bar (100) a 1v1 card can never cast it
            if (f.IsDefined(typeof(NonSerializedAttribute), true) || f.IsDefined(typeof(HideInInspector), true)) continue;
            if (f.IsDefined(typeof(BalancerFixedAttribute), true)) continue; // a number that defines the talent (Flurry's hits...)
            if (Math.Abs(Convert.ToDouble(f.GetValue(t))) < 1e-9) continue;
            list.Add(f);
        }
        return list;
    }

    /// <summary>Allowed range of a number: x minRatio .. x maxRatio of its original value, whole numbers stay >= 1,
    /// chances stay within 0-100% (0-1 for fractions).</summary>
    static (double lo, double hi) Bounds(FieldInfo f, double orig)
    {
        double a = orig * S.minRatio, b = orig * S.maxRatio;
        double lo = Math.Min(a, b), hi = Math.Max(a, b);
        string name = f.Name.ToLowerInvariant();
        bool isInt = f.FieldType == typeof(int);
        if (isInt && orig >= 1) lo = Math.Max(1, Math.Floor(lo));
        if (isInt) hi = Math.Max(lo, Math.Ceiling(hi));
        bool chance = name.Contains("chance") || name.Contains("miss");
        if (isInt && chance && orig <= 100) hi = Math.Min(hi, 100);
        bool fraction = !isInt && orig > 0 && orig <= 1 && (chance || name.Contains("reduction") || name.Contains("reflect") || name.EndsWith("hp")
                        || name.Contains("hppercent") || name.Contains("cut") || name.Contains("share") || name.Contains("kept") || name.Contains("clear"));
        if (fraction) hi = Math.Min(hi, 1);
        if (name == "manacost") lo = Math.Max(lo, 20);
        return (lo, hi);
    }

    static double Snap(FieldInfo f, double v) => f.FieldType == typeof(int) ? Math.Round(v) : Math.Round(v, 4);
    static string Fmt(FieldInfo f, double v) => f.FieldType == typeof(int) ? ((int)Math.Round(v)).ToString() : v.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture);

    static double Get(Talent t, FieldInfo f) => Convert.ToDouble(f.GetValue(t));
    static double Original(Talent t, FieldInfo f) => originals.TryGetValue((t, f), out var o) ? Convert.ToDouble(o) : Get(t, f);

    /// <summary>Changes a number in memory (the original is remembered and put back at the end).</summary>
    static void Set(Talent t, FieldInfo f, double v)
    {
        var key = (t, f);
        if (!originals.ContainsKey(key)) originals[key] = f.GetValue(t);
        f.SetValue(t, f.FieldType == typeof(int) ? (object)(int)Math.Round(v) : (object)(float)v);
    }

    static void RestoreAll()
    {
        foreach (var kv in originals)
            if (kv.Key.Item1 != null) kv.Key.Item2.SetValue(kv.Key.Item1, kv.Value);
    }

    static BalancerResult BuildResult(bool complete)
    {
        var r = new BalancerResult
        {
            started = startedText, complete = complete, battles = battles, errors = errors,
            minutes = (float)((DateTime.Now - startTime).TotalMinutes), settings = S,
        };
        foreach (var t in talents)
        {
            var e = entries[t];
            e.changes = originals.Keys.Where(k => k.Item1 == t)
                .Select(k => new BalancerChange { field = k.Item2.Name, isInt = k.Item2.FieldType == typeof(int), oldValue = Convert.ToDouble(originals[k]), newValue = Get(t, k.Item2) })
                .Where(c => c.Changed).ToList();
            if (complete && e.after1v1 >= 0f && e.before1v1 >= 0f)
            {
                // the final check decides: other talents moved too since this one was tuned
                if (Penalty(e.after1v1, e.after3v3) <= 0f) e.status = e.Changed ? "balanced" : "ok";
                else if (e.Changed && (e.status == "stuck" || e.status == "balanced" || e.status == "improved"))
                    e.status = Score(e.after1v1, e.after3v3) < Score(e.before1v1, e.before3v3) ? "improved" : "worse";
            }
            if (IsLocked(t)) e.status = "locked";
            else if (string.IsNullOrEmpty(e.status)) e.status = r.settings != null && Penalty(e.before1v1, e.before3v3) <= 0f && e.before1v1 >= 0f ? "ok" : e.status;
            e.apply = e.Changed && e.status != "worse";
            r.entries.Add(e);
        }
        return r;
    }

    // =============================================================== results on disk, apply, revert

    public static void Save(BalancerResult r)
    {
        Directory.CreateDirectory(Folder);
        File.WriteAllText(JsonPath, JsonUtility.ToJson(r, true));
        File.WriteAllText(Path.Combine(Folder, "balance_result.csv"), Csv(r), new UTF8Encoding(true));
        CopyToAnalyzer(r);
    }

    /// <summary>Battle Log Analyzer (its Ranking's 3v3 tier list and the talent wiki): a copy of a finished run's
    /// results in Tools/BattleLogAnalyzer/data. Commit it to update the online copy.</summary>
    static void CopyToAnalyzer(BalancerResult r)
    {
        if (r == null || !r.complete) return;
        try
        {
            string data = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Tools", "BattleLogAnalyzer", "data"));
            if (!Directory.Exists(Path.GetDirectoryName(data))) return;
            Directory.CreateDirectory(data);
            File.Copy(Path.Combine(Folder, "balance_result.csv"), Path.Combine(data, "balance_result.csv"), true);
            var s = r.settings ?? new TalentBalancerSettings();
            File.WriteAllText(Path.Combine(data, "balance_result_meta.json"),
                $"{{\"teamBattles\": {s.teamBattles}, \"pairBattles\": {s.pairBattles}, \"finished\": \"{r.finished}\", \"generated\": \"{DateTime.UtcNow:yyyy-MM-ddTHH:mm:ssZ}\", \"game\": \"{Application.version}\"}}");
        }
        catch (Exception ex) { Debug.LogWarning("[AniGame] Balancer result not copied to the Battle Log Analyzer: " + ex.Message); }
    }

    public static BalancerResult Load()
    {
        try { if (File.Exists(JsonPath)) Last = JsonUtility.FromJson<BalancerResult>(File.ReadAllText(JsonPath)); }
        catch (Exception ex) { Debug.LogWarning("[AniGame] Talent balancer result could not be read: " + ex.Message); }
        return Last;
    }

    /// <summary>Writes the ticked changes into the talent assets (descriptions follow) and saves them.</summary>
    public static string Apply()
    {
        if (job != null) return "balance: wait for the run to finish (or stop it)";
        var r = Last ?? Load();
        if (r == null) return "balance: no result yet - run the balancer first";
        var db = CardDatabase.Instance;
        int done = 0;
        var skipped = new List<string>();
        foreach (var e in r.entries.Where(e => e.apply && e.Changed))
        {
            var t = db != null ? db.FindTalent(e.talent) : null;
            if (t == null) { skipped.Add(e.talent + " (not found)"); continue; }
            bool any = false;
            foreach (var c in e.changes.Where(c => c.Changed))
            {
                var f = t.GetType().GetField(c.field);
                if (f == null) { skipped.Add($"{e.talent}.{c.field} (not found)"); continue; }
                double cur = Get(t, f);
                if (Math.Abs(cur - c.newValue) < 1e-6) continue; // already applied
                if (Math.Abs(cur - c.oldValue) > 1e-4) { skipped.Add($"{e.talent}.{c.field} (changed since the run: {cur})"); continue; }
                if (!any) Undo.RecordObject(t, "Talent Balancer");
                f.SetValue(t, c.isInt ? (object)(int)Math.Round(c.newValue) : (object)(float)c.newValue);
                any = true;
            }
            if (!any) continue;
            t.SyncDescription();
            EditorUtility.SetDirty(t);
            done++;
        }
        AssetDatabase.SaveAssets();
        r.applied = true;
        Save(r);
        Changed?.Invoke();
        return $"balance: applied {done} change(s) to the talent assets" + (skipped.Count > 0 ? "; skipped: " + string.Join(", ", skipped) : "");
    }

    /// <summary>Puts the original numbers of the last applied result back into the assets.</summary>
    public static string Revert()
    {
        if (job != null) return "balance: wait for the run to finish (or stop it)";
        var r = Last ?? Load();
        if (r == null) return "balance: no result";
        var db = CardDatabase.Instance;
        int done = 0;
        foreach (var e in r.entries.Where(e => e.Changed))
        {
            var t = db != null ? db.FindTalent(e.talent) : null;
            if (t == null) continue;
            bool any = false;
            foreach (var c in e.changes.Where(c => c.Changed))
            {
                var f = t.GetType().GetField(c.field);
                if (f == null || Math.Abs(Get(t, f) - c.newValue) > 1e-4) continue; // not ours (never applied, or edited since)
                if (!any) Undo.RecordObject(t, "Talent Balancer revert");
                f.SetValue(t, c.isInt ? (object)(int)Math.Round(c.oldValue) : (object)(float)c.oldValue);
                any = true;
            }
            if (!any) continue;
            t.SyncDescription();
            EditorUtility.SetDirty(t);
            done++;
        }
        AssetDatabase.SaveAssets();
        r.applied = false;
        Save(r);
        Changed?.Invoke();
        return $"balance: reverted {done} talent(s) to their old numbers";
    }

    public static string Summary(BalancerResult r, int max = 100)
    {
        if (r == null) return "no result";
        var sb = new StringBuilder();
        sb.AppendLine($"Talent balancer {(r.complete ? "result" : "UNFINISHED result")} ({r.started} -> {r.finished}, {r.battles:N0} battles, {r.minutes:0} min{(r.errors > 0 ? $", {r.errors} errors" : "")})");
        if (r.settings != null) sb.AppendLine("  " + r.settings.Text);
        sb.AppendLine($"  In both bands: {r.Balanced(false)} before -> {r.Balanced(true)} after, of {r.entries.Count}. Changes: {r.ChangedCount}{(r.applied ? " (APPLIED)" : " (not applied)")}");
        foreach (var e in r.entries.Where(e => e.Changed).OrderByDescending(e => Mathf.Abs(e.before1v1 - 0.5f) + Mathf.Abs(e.before3v3 - 0.5f)).Take(max))
            sb.AppendLine($"  {e.talent}: {e.ChangeText}   1v1 {e.before1v1 * 100f:0.0} -> {e.after1v1 * 100f:0.0}%   3v3 {e.before3v3 * 100f:0.0} -> {e.after3v3 * 100f:0.0}%   [{e.status}]");
        var stuck = r.entries.Where(e => e.status == "no knob" || e.status == "opposite" || e.status == "limit" || e.status == "stuck").ToList();
        if (stuck.Count > 0) sb.AppendLine("  Needs a hand: " + string.Join(", ", stuck.Select(e => $"{e.talent} ({e.status})")));
        return sb.ToString().TrimEnd();
    }

    static string Csv(BalancerResult r)
    {
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        string P(float v) => v < 0f ? "" : (v * 100f).ToString("0.0", inv);
        string Q(string s) => (s ?? "").IndexOfAny(new[] { ',', '"', '\n' }) >= 0 ? "\"" + s.Replace("\"", "\"\"") + "\"" : s ?? "";
        var sb = new StringBuilder("Talent,Type,Changes,Numbers tried,1v1 before %,1v1 after %,3v3 before %,3v3 after %,Status,Note\n");
        foreach (var e in r.entries.OrderByDescending(e => e.Changed).ThenBy(e => e.talent))
            sb.Append(Q(e.talent)).Append(',').Append(e.active ? "Active" : "Passive").Append(',').Append(Q(e.ChangeText)).Append(',')
              .Append(Q(e.knobs)).Append(',')
              .Append(P(e.before1v1)).Append(',').Append(P(e.after1v1)).Append(',').Append(P(e.before3v3)).Append(',').Append(P(e.after3v3)).Append(',')
              .Append(Q(e.status)).Append(',').Append(Q(e.note)).AppendLine();
        return sb.ToString();
    }
}
