using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// LOC Talent Randomizer (Dec 2026): gives the campaign enemies of a LOC range (e.g. 80-100, both included) new random talents
/// from every talent an enemy can have (new talents included; reroll-only ones like Aura Farming are left out). God cards get
/// an active + a passive. Optionally every talent appears at least once in the range.
/// The result is saved in <see cref="OverridesPath"/>, so rebuilding the campaign (or campaigntalents) keeps it;
/// RESET puts a range back to the default talents (by character name).
/// Window: Tools > AniGame > LOC Talent Randomizer. Bridge: loctalents:FROM-TO[|seed=N][|apply][|reset][|noall].
/// </summary>
public static class LocTalentRandomizer
{
    public const string OverridesPath = "Assets/Data/loc_talent_overrides.json";

    [Serializable] class Entry { public int loc, floor; public string card, talent, talent2; }
    [Serializable] class OverrideFile { public List<Entry> entries = new List<Entry>(); }

    static OverrideFile LoadFile()
    {
        try
        {
            if (File.Exists(OverridesPath)) return JsonUtility.FromJson<OverrideFile>(File.ReadAllText(OverridesPath)) ?? new OverrideFile();
        }
        catch (Exception ex) { Debug.LogWarning("[AniGame] " + OverridesPath + ": " + ex.Message); }
        return new OverrideFile();
    }

    static void SaveFile(OverrideFile f)
    {
        f.entries = f.entries.OrderBy(e => e.loc).ThenBy(e => e.floor).ToList();
        Directory.CreateDirectory(Path.GetDirectoryName(OverridesPath));
        File.WriteAllText(OverridesPath, JsonUtility.ToJson(f, true));
        AssetDatabase.ImportAsset(OverridesPath);
    }

    static string Key(int loc, int floor, string card) => $"{loc}|{floor}|{(card ?? "").Trim().ToLowerInvariant()}";
    static string ClassOf(Talent t) => t != null ? t.GetType().Name : "";

    static Dictionary<string, Talent> TalentsByClass()
    {
        var d = new Dictionary<string, Talent>();
        foreach (string guid in AssetDatabase.FindAssets("t:Talent"))
        {
            var t = AssetDatabase.LoadAssetAtPath<Talent>(AssetDatabase.GUIDToAssetPath(guid));
            if (t != null && !d.ContainsKey(t.GetType().Name)) d[t.GetType().Name] = t;
        }
        return d;
    }

    /// <summary>The campaign cards (not Hidden Location ones), in LOC / floor order.</summary>
    public static List<Card> CampaignCards()
    {
        var cards = new List<Card>();
        foreach (string guid in AssetDatabase.FindAssets("t:Card", new[] { CampaignGenerator.CampaignFolder }))
        {
            var c = AssetDatabase.LoadAssetAtPath<Card>(AssetDatabase.GUIDToAssetPath(guid));
            if (c != null && !c.hidden && c.location > 0) cards.Add(c);
        }
        return cards.OrderBy(c => c.location).ThenBy(c => c.floor).ThenBy(c => c.cardName, StringComparer.Ordinal).ToList();
    }

    /// <summary>Puts the saved random talents back on the cards (the campaign generator calls this after its own assignment). Returns the cards changed.</summary>
    public static int ApplyOverrides(IEnumerable<Card> cards)
    {
        var f = LoadFile();
        if (f.entries.Count == 0) return 0;
        var byKey = new Dictionary<string, Entry>();
        foreach (var e in f.entries) byKey[Key(e.loc, e.floor, e.card)] = e;
        var talents = TalentsByClass();
        int changed = 0;
        foreach (var c in cards)
        {
            if (c == null || c.hidden || !byKey.TryGetValue(Key(c.location, c.floor, c.cardName), out var e)) continue;
            talents.TryGetValue(e.talent ?? "", out var t1);
            talents.TryGetValue(e.talent2 ?? "", out var t2);
            if (t1 == null) continue; // a talent that no longer exists: keep the default
            if (c.talent == t1 && c.talent2 == t2) continue;
            c.talent = t1;
            c.talent2 = t2;
            EditorUtility.SetDirty(c);
            changed++;
        }
        return changed;
    }

    /// <summary>Random talents for one card: one talent, or for God an active + a passive.</summary>
    static void AssignRandom(Card c, List<Talent> pool, System.Random rng)
    {
        c.talent = null;
        c.talent2 = null;
        if (pool.Count == 0) return;
        if (c.rarity != CardRarity.God) { c.talent = pool[rng.Next(pool.Count)]; return; }
        var act = pool.Where(t => t.IsActive).ToList();
        var pas = pool.Where(t => !t.IsActive).ToList();
        c.talent = act.Count > 0 ? act[rng.Next(act.Count)] : pool[rng.Next(pool.Count)];
        c.talent2 = pas.Count > 0 ? pas[rng.Next(pas.Count)] : null;
    }

    /// <summary>
    /// Randomizes LOC <paramref name="from"/> to <paramref name="to"/> (both included). seed 0 = a new random seed.
    /// apply = write the cards, the overrides file and the database; otherwise only report what would happen.
    /// </summary>
    public static string Run(int from, int to, int seed, bool apply, bool everyTalent = true)
    {
        if (from > to) { int x = from; from = to; to = x; }
        if (seed == 0) seed = new System.Random().Next(1, int.MaxValue);
        var pool = CampaignGenerator.TalentPool(); // every talent an enemy can have (no reroll-only ones)
        var range = CampaignCards().Where(c => c.location >= from && c.location <= to).ToList();
        if (range.Count == 0) return $"loctalents: no campaign cards in LOC {from}-{to}";
        var before = range.ToDictionary(c => c, c => (c.talent, c.talent2));
        var rng = new System.Random(seed);
        foreach (var c in range) AssignRandom(c, pool, rng);
        int fixes = everyTalent ? CampaignGenerator.EnsureEveryTalentIn(range, pool) : 0;
        string report = Report($"loctalents LOC {from}-{to} (seed {seed})", range, pool, before, fixes);
        if (!apply)
        {
            foreach (var kv in before) { kv.Key.talent = kv.Value.Item1; kv.Key.talent2 = kv.Value.Item2; } // in memory only
            return report + " (preview: nothing saved)";
        }
        var f = LoadFile();
        f.entries.RemoveAll(e => e.loc >= from && e.loc <= to);
        foreach (var c in range)
        {
            f.entries.Add(new Entry { loc = c.location, floor = c.floor, card = c.cardName, talent = ClassOf(c.talent), talent2 = ClassOf(c.talent2) });
            EditorUtility.SetDirty(c);
        }
        SaveFile(f);
        AssetDatabase.SaveAssets();
        return report + $"\nSaved in {OverridesPath} ({f.entries.Count} cards with random talents in total).\n" + CampaignGenerator.RebuildDatabaseFromAssets();
    }

    /// <summary>Puts LOC from-to back to the default talents (by character name, like a fresh campaign build) and forgets their random ones.</summary>
    public static string Reset(int from, int to, bool apply)
    {
        if (from > to) { int x = from; from = to; to = x; }
        var full = CampaignGenerator.TalentPool();
        var range = CampaignCards().Where(c => c.location >= from && c.location <= to).ToList();
        if (range.Count == 0) return $"loctalents reset: no campaign cards in LOC {from}-{to}";
        var before = range.ToDictionary(c => c, c => (c.talent, c.talent2));
        foreach (var c in range) CampaignGenerator.AssignTalents(c, c.cardName, CampaignGenerator.TalentPoolFor(c.location, full));
        int fixes = CampaignGenerator.EnsureEveryTalentIn(range.Where(c => c.location >= CampaignGenerator.Pack3FromLoc).ToList(), full);
        string report = Report($"loctalents reset LOC {from}-{to}", range, full, before, fixes);
        if (!apply)
        {
            foreach (var kv in before) { kv.Key.talent = kv.Value.Item1; kv.Key.talent2 = kv.Value.Item2; }
            return report + " (preview: nothing saved)";
        }
        var f = LoadFile();
        int dropped = f.entries.RemoveAll(e => e.loc >= from && e.loc <= to);
        SaveFile(f);
        foreach (var c in range) EditorUtility.SetDirty(c);
        AssetDatabase.SaveAssets();
        return report + $"\n{dropped} saved random talents forgotten.\n" + CampaignGenerator.RebuildDatabaseFromAssets();
    }

    static string Report(string title, List<Card> range, List<Talent> pool, Dictionary<Card, (Talent, Talent)> before, int fixes)
    {
        int changed = before.Count(kv => kv.Key.talent != kv.Value.Item1 || kv.Key.talent2 != kv.Value.Item2);
        var counts = pool.ToDictionary(t => t, t => 0);
        foreach (var c in range)
        {
            if (c.talent != null && counts.ContainsKey(c.talent)) counts[c.talent]++;
            if (c.talent2 != null && counts.ContainsKey(c.talent2)) counts[c.talent2]++;
        }
        int present = counts.Count(kv => kv.Value > 0);
        var missing = counts.Where(kv => kv.Value == 0).Select(kv => kv.Key.DisplayName).ToList();
        int locs = range.Select(c => c.location).Distinct().Count();
        string s = $"{title}: {range.Count} cards in {locs} LOC(s), {changed} changed, {present}/{pool.Count} talents present" +
                   (fixes > 0 ? $" ({fixes} swapped in so every talent appears)" : "") +
                   (counts.Count > 0 ? $", each talent on {counts.Values.Where(v => v > 0).DefaultIfEmpty(0).Min()}-{counts.Values.Max()} cards" : "");
        if (missing.Count > 12) s += $"; {missing.Count} talents missing (the range has too few cards for all of them)";
        else if (missing.Count > 0) s += "; missing: " + string.Join(", ", missing);
        return s;
    }
}

/// <summary>Tools > AniGame > LOC Talent Randomizer: two LOC numbers (the range, both included), PREVIEW / RANDOMIZE / RESET.</summary>
public class LocTalentRandomizerWindow : EditorWindow
{
    int fromLoc = 80, toLoc = 100, seed;
    bool everyTalent = true;
    string message = "";
    Vector2 scroll;

    [MenuItem("Tools/AniGame/LOC Talent Randomizer")]
    static void Open() => GetWindow<LocTalentRandomizerWindow>("LOC Talents").minSize = new Vector2(560, 300);

    void OnGUI()
    {
        EditorGUILayout.HelpBox(
            "Gives the campaign enemies of a LOC range new random talents from every talent (new ones included; Aura Farming is reroll-only and left out). " +
            "Both LOCs are included: 80 to 100 changes LOC 80, 81 ... 100 and nothing else. God enemies get an active + a passive.\n" +
            "The result is saved, so rebuilding the campaign keeps it. RESET puts the range back to the default talents.", MessageType.None);
        using (new EditorGUILayout.HorizontalScope())
        {
            fromLoc = Mathf.Clamp(EditorGUILayout.IntField("From LOC", fromLoc, GUILayout.Width(220)), 1, 999);
            toLoc = Mathf.Clamp(EditorGUILayout.IntField("To LOC", toLoc, GUILayout.Width(220)), 1, 999);
        }
        using (new EditorGUILayout.HorizontalScope())
        {
            seed = EditorGUILayout.IntField(new GUIContent("Seed", "0 = a new random result every time; the same seed gives the same talents"), seed, GUILayout.Width(220));
            everyTalent = EditorGUILayout.ToggleLeft("Every talent at least once in the range", everyTalent);
        }
        using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("PREVIEW", GUILayout.Height(28))) message = LocTalentRandomizer.Run(fromLoc, toLoc, seed, false, everyTalent);
            if (GUILayout.Button("RANDOMIZE", GUILayout.Height(28)) &&
                EditorUtility.DisplayDialog("LOC Talent Randomizer", $"Give LOC {Mathf.Min(fromLoc, toLoc)}-{Mathf.Max(fromLoc, toLoc)} new random talents?", "Randomize", "Cancel"))
                message = LocTalentRandomizer.Run(fromLoc, toLoc, seed, true, everyTalent);
            if (GUILayout.Button("RESET TO DEFAULT", GUILayout.Height(28)) &&
                EditorUtility.DisplayDialog("LOC Talent Randomizer", $"Put LOC {Mathf.Min(fromLoc, toLoc)}-{Mathf.Max(fromLoc, toLoc)} back to the default talents?", "Reset", "Cancel"))
                message = LocTalentRandomizer.Reset(fromLoc, toLoc, true);
        }
        if (EditorApplication.isPlayingOrWillChangePlaymode) EditorGUILayout.HelpBox("Stop Play mode first.", MessageType.Info);
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.SelectableLabel(message, EditorStyles.wordWrappedLabel, GUILayout.ExpandHeight(true));
        EditorGUILayout.EndScrollView();
    }
}
