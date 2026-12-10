using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Tools > AniGame > Talent Balancer: runs <see cref="TalentBalancer"/> in the background (1v1 + 3v3, every rarity),
/// shows each talent's win rates before / after and the number it would change, then APPLY writes the ticked
/// changes into the talent assets (REVERT puts the old numbers back).
/// </summary>
public class TalentBalancerWindow : EditorWindow
{
    TalentBalancerSettings settings = new TalentBalancerSettings();
    string lockedText = "";
    Vector2 scroll;
    string message = "";
    string filter = "";
    bool onlyChanged = true;
    GUIStyle rich, small;

    [MenuItem("Tools/AniGame/Talent Balancer")]
    static void Open() => GetWindow<TalentBalancerWindow>("Talent Balancer").minSize = new Vector2(980, 600);

    void OnEnable()
    {
        TalentBalancer.Changed -= Repaint;
        TalentBalancer.Changed += Repaint;
        if (TalentBalancer.Last == null) TalentBalancer.Load();
    }

    void OnDisable() => TalentBalancer.Changed -= Repaint;

    void OnGUI()
    {
        if (rich == null) rich = new GUIStyle(EditorStyles.label) { richText = true, wordWrap = true };
        if (small == null) small = new GUIStyle(EditorStyles.miniLabel) { richText = true, wordWrap = false };
        EditorGUILayout.HelpBox(
            "Finds, for every talent outside the band, the one number of its own that moves its win rate most, and searches a value that puts it at 45-55% in 1v1 AND 3v3.\n" +
            "1v1: every talent against every other, both cards the same rarity (Common to God), Roll 0. 3v3: the talent on one card of a random team (random rarities) against a random team. " +
            "Battles have fixed seeds, so every value is tested on exactly the same battles.\n" +
            "A talent stuck with one number (limit reached, or 1v1 and 3v3 pulling apart) gets another of its numbers in the next pass. Runs in the background (about 15-25 min with the normal settings; QUICK about 8). The assets don't change until you press APPLY. " +
            "Recompiling or entering Play mode stops a run and puts every number back.", MessageType.None);

        using (new EditorGUI.DisabledScope(TalentBalancer.Running))
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                settings.target = EditorGUILayout.Slider("Target win rate", settings.target, 0.3f, 0.7f, GUILayout.Width(360));
                settings.tolerance1v1 = EditorGUILayout.Slider("1v1 band +-", settings.tolerance1v1, 0.01f, 0.2f, GUILayout.Width(300));
                settings.tolerance3v3 = EditorGUILayout.Slider("3v3 band +-", settings.tolerance3v3, 0.01f, 0.2f, GUILayout.Width(300));
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                settings.pairBattles = EditorGUILayout.IntField(new GUIContent("1v1 per opponent", "9 = one battle per rarity; 18 = two"), settings.pairBattles, GUILayout.Width(220));
                settings.teamBattles = EditorGUILayout.IntField("3v3 per talent", settings.teamBattles, GUILayout.Width(220));
                settings.rounds = EditorGUILayout.IntSlider("Passes", settings.rounds, 1, 5, GUILayout.Width(280));
                settings.maxSteps = EditorGUILayout.IntSlider("Steps per talent", settings.maxSteps, 1, 8, GUILayout.Width(280));
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                settings.minRatio = EditorGUILayout.Slider(new GUIContent("Lowest x", "A number may go down to this x its original value"), settings.minRatio, 0.1f, 1f, GUILayout.Width(300));
                settings.maxRatio = EditorGUILayout.Slider(new GUIContent("Highest x", "A number may go up to this x its original value"), settings.maxRatio, 1f, 5f, GUILayout.Width(300));
                lockedText = EditorGUILayout.TextField(new GUIContent("Locked talents", "Comma-separated names: measured, never changed"), lockedText);
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("QUICK preset", GUILayout.Width(120))) { var q = TalentBalancerSettings.Quick(); q.target = settings.target; q.tolerance1v1 = settings.tolerance1v1; q.tolerance3v3 = settings.tolerance3v3; settings = q; }
                if (GUILayout.Button("NORMAL preset", GUILayout.Width(120))) { var q = new TalentBalancerSettings { target = settings.target, tolerance1v1 = settings.tolerance1v1, tolerance3v3 = settings.tolerance3v3 }; settings = q; }
                if (GUILayout.Button("THOROUGH preset", GUILayout.Width(130)))
                    settings = new TalentBalancerSettings { target = settings.target, tolerance1v1 = settings.tolerance1v1, tolerance3v3 = settings.tolerance3v3, pairBattles = 27, teamBattles = 400, rounds = 4, maxSteps = 5 };
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("START", GUILayout.Width(160), GUILayout.Height(26)))
                {
                    settings.locked = lockedText.Split(',').Select(s => s.Trim()).Where(s => s.Length > 0).ToList();
                    message = TalentBalancer.Start(settings);
                }
            }
        }

        if (TalentBalancer.Running)
        {
            var r = GUILayoutUtility.GetRect(100, 22, GUILayout.ExpandWidth(true));
            EditorGUI.ProgressBar(r, TalentBalancer.PhaseProgress, TalentBalancer.Status());
            if (GUILayout.Button("STOP (puts every number back, keeps what was found)", GUILayout.Height(24))) message = TalentBalancer.Stop();
        }
        if (!string.IsNullOrEmpty(message)) EditorGUILayout.LabelField(message, rich);

        var res = TalentBalancer.Last;
        EditorGUILayout.Space(4);
        if (res == null) { EditorGUILayout.LabelField("No result yet."); return; }

        EditorGUILayout.LabelField(
            $"<b>{(res.complete ? "Last result" : "<color=#E0A030>Unfinished result</color>")}</b>  {res.started} -> {res.finished}   {res.battles:N0} battles, {res.minutes:0} min" +
            $"   In both bands: <b>{res.Balanced(false)} -> {res.Balanced(true)}</b> of {res.entries.Count}   Changes: <b>{res.ChangedCount}</b>{(res.applied ? "  <color=#7CFC6A>APPLIED</color>" : "  (not applied)")}", rich);
        using (new EditorGUILayout.HorizontalScope())
        {
            onlyChanged = GUILayout.Toggle(onlyChanged, "Only changed / stuck", GUILayout.Width(150));
            filter = EditorGUILayout.TextField(filter, EditorStyles.toolbarSearchField, GUILayout.Width(200));
            if (GUILayout.Button("Tick all", GUILayout.Width(70))) foreach (var e in res.entries) e.apply = e.Changed;
            if (GUILayout.Button("Untick all", GUILayout.Width(80))) foreach (var e in res.entries) e.apply = false;
            GUILayout.FlexibleSpace();
            using (new EditorGUI.DisabledScope(TalentBalancer.Running || res.ChangedCount == 0))
            {
                if (GUILayout.Button($"APPLY TICKED ({res.entries.Count(e => e.apply && e.Changed)})", GUILayout.Width(170), GUILayout.Height(24)))
                    if (EditorUtility.DisplayDialog("Talent Balancer", "Write the ticked numbers into the talent assets? (REVERT puts the old numbers back.)", "Apply", "Cancel"))
                        message = TalentBalancer.Apply();
                if (GUILayout.Button("REVERT", GUILayout.Width(90), GUILayout.Height(24))) message = TalentBalancer.Revert();
            }
            if (GUILayout.Button("Folder", GUILayout.Width(70), GUILayout.Height(24)))
            {
                Directory.CreateDirectory(TalentBalancer.Folder);
                EditorUtility.RevealInFinder(Path.Combine(TalentBalancer.Folder, "balance_result.csv"));
            }
        }

        using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
        {
            GUILayout.Label("", GUILayout.Width(20));
            GUILayout.Label("Talent", GUILayout.Width(160));
            GUILayout.Label("Changes (old -> new)", GUILayout.Width(270));
            GUILayout.Label("1v1 before -> after", GUILayout.Width(140));
            GUILayout.Label("3v3 before -> after", GUILayout.Width(140));
            GUILayout.Label("Status", GUILayout.Width(80));
            GUILayout.Label("Note");
        }
        scroll = EditorGUILayout.BeginScrollView(scroll);
        var rows = res.entries
            .Where(e => string.IsNullOrEmpty(filter) || e.talent.IndexOf(filter, System.StringComparison.OrdinalIgnoreCase) >= 0)
            .Where(e => !onlyChanged || e.Changed || e.status == "no knob" || e.status == "opposite" || e.status == "limit" || e.status == "stuck" || e.status == "worse")
            .OrderByDescending(e => e.Changed).ThenByDescending(e => Mathf.Abs(e.before1v1 - 0.5f) + Mathf.Abs(e.before3v3 - 0.5f));
        foreach (var e in rows)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(!e.Changed)) e.apply = EditorGUILayout.Toggle(e.apply && e.Changed, GUILayout.Width(20));
                GUILayout.Label($"{e.talent} <color=#888888>{(e.active ? "A" : "P")}</color>", small, GUILayout.Width(160));
                GUILayout.Label(new GUIContent(e.Changed ? e.ChangeText : (string.IsNullOrEmpty(e.knobs) ? "" : $"<color=#888888>tried {e.knobs}</color>"), e.knobs), small, GUILayout.Width(270));
                GUILayout.Label($"{Pct(e.before1v1, res.settings?.tolerance1v1 ?? 0.05f)} -> {Pct(e.after1v1, res.settings?.tolerance1v1 ?? 0.05f)}", small, GUILayout.Width(140));
                GUILayout.Label($"{Pct(e.before3v3, res.settings?.tolerance3v3 ?? 0.05f)} -> {Pct(e.after3v3, res.settings?.tolerance3v3 ?? 0.05f)}", small, GUILayout.Width(140));
                GUILayout.Label(StatusText(e.status), small, GUILayout.Width(80));
                GUILayout.Label(new GUIContent(e.note, e.note), small);
            }
        }
        EditorGUILayout.EndScrollView();
    }

    static string Pct(float v, float tol)
    {
        if (v < 0f) return "-";
        string col = Mathf.Abs(v - 0.5f) <= tol + 1e-4f ? "#7CFC6A" : v > 0.5f ? "#FF7A7A" : "#7AB4FF";
        return $"<color={col}>{v * 100f:0.0}%</color>";
    }

    static string StatusText(string s)
    {
        switch (s)
        {
            case "balanced": return "<color=#7CFC6A>balanced</color>";
            case "ok": return "<color=#7CFC6A>ok</color>";
            case "improved": return "<color=#C8E070>improved</color>";
            case "opposite": return "<color=#E0A030>opposite</color>";
            case "limit": return "<color=#E0A030>limit</color>";
            case "no knob": return "<color=#FF7A7A>no knob</color>";
            case "stuck": return "<color=#FF7A7A>stuck</color>";
            case "worse": return "<color=#FF7A7A>worse</color>";
            default: return s;
        }
    }

    void OnInspectorUpdate() { if (TalentBalancer.Running) Repaint(); }
}
