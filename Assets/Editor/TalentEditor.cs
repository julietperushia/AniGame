using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Inspector for every talent asset: the numbers first, then the description with its sync status
/// (green = generated from the numbers and updating live, orange = custom text that doesn't follow them).
/// </summary>
[CustomEditor(typeof(Talent), true)]
[CanEditMultipleObjects]
public class TalentEditor : Editor
{
    static readonly string[] Hidden = { "m_Script", "talentName", "autoDescription", "description" };
    GUIStyle wrapped, rich;
    bool showGenerated;
    static CardRarity previewRarity = CardRarity.God;

    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        var t = (Talent)target;
        if (wrapped == null) wrapped = new GUIStyle(EditorStyles.textArea) { wordWrap = true, fontSize = 12 };
        if (rich == null) rich = new GUIStyle(wrapped) { richText = true }; // the series name is bold and coloured

        // ---- header
        using (new EditorGUILayout.HorizontalScope())
        {
            GUILayout.Label(t.DisplayName, EditorStyles.boldLabel);
            GUILayout.FlexibleSpace();
            GUILayout.Label(t.IsActive ? "ACTIVE" : "PASSIVE", EditorStyles.miniBoldLabel);
            GUILayout.Label(TalentCatalog.Name(t.Category), EditorStyles.miniLabel);
        }
        EditorGUILayout.PropertyField(serializedObject.FindProperty("talentName"), new GUIContent("Name"));

        // ---- series (Dec 2026)
        if (t.Series != TalentSeries.None)
        {
            var shared = TalentSeriesSync.SharedFields(t.GetType());
            EditorGUILayout.HelpBox($"{Talent.SeriesName(t.Series).ToUpperInvariant()} series ({string.Join(", ", TalentSeriesSync.Members(t.Series, true).Select(x => x.DisplayName))})." +
                (shared.Length > 0 ? $"\nShared numbers ({string.Join(", ", shared.Select(f => ObjectNames.NicifyVariableName(f.Name)))}): changing one here changes it on every talent of the series." : ""),
                MessageType.None);
        }

        // ---- numbers
        EditorGUILayout.Space(6);
        EditorGUILayout.LabelField("Numbers", EditorStyles.boldLabel);
        var it = serializedObject.GetIterator();
        bool any = false;
        EditorGUI.BeginChangeCheck();
        for (bool enter = true; it.NextVisible(enter); enter = false)
        {
            if (Hidden.Contains(it.name)) continue;
            EditorGUILayout.PropertyField(it, true);
            any = true;
        }
        bool numbersChanged = EditorGUI.EndChangeCheck();
        if (!any) EditorGUILayout.LabelField("This talent has no numbers.", EditorStyles.miniLabel);
        EditorGUILayout.LabelField("Some numbers grow with the card's rarity (x1.00 at Common up to x1.20 at God): the description shows them as \"base (Max God value)\". The others never change.",
                                   EditorStyles.wordWrappedMiniLabel);

        // ---- description
        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("Description", EditorStyles.boldLabel);
        var auto = serializedObject.FindProperty("autoDescription");
        var desc = serializedObject.FindProperty("description");
        EditorGUILayout.PropertyField(auto, new GUIContent("Auto description", auto.tooltip));
        bool applied = serializedObject.ApplyModifiedProperties(); // OnValidate rewrites the text from the numbers
        if (applied) serializedObject.Update();
        if (numbersChanged && t.Series != TalentSeries.None) // the series' shared numbers follow this talent
            foreach (var obj in targets)
                if (obj is Talent tt)
                {
                    var changed = TalentSeriesSync.Push(tt);
                    if (changed.Count > 0) Debug.Log($"[AniGame] {Talent.SeriesName(tt.Series)} series: {tt.DisplayName}'s shared numbers copied to {string.Join(", ", changed)}");
                }

        if (targets.Length > 1)
        {
            EditorGUILayout.HelpBox("Several talents selected: select one to see its description.", MessageType.None);
            return;
        }

        if (t.autoDescription)
        {
            var old = GUI.backgroundColor;
            EditorGUILayout.HelpBox(t.DescriptionInSync
                ? "SYNCED - this text is written from the numbers above and changes as soon as you edit one. The Library shows exactly this; a card shows the same text with its own numbers for its rarity (preview below)."
                : "Will sync on the next change or save (the text below is the live version).", MessageType.Info);
            GUI.backgroundColor = new Color(0.75f, 1f, 0.78f);
            EditorGUILayout.SelectableLabel(t.GeneratedDescription, rich, GUILayout.MinHeight(70), GUILayout.ExpandHeight(false),
                                            GUILayout.Height(rich.CalcHeight(new GUIContent(t.GeneratedDescription), EditorGUIUtility.currentViewWidth - 40) + 8));
            GUI.backgroundColor = old;
            previewRarity = (CardRarity)EditorGUILayout.EnumPopup("Card of rarity", previewRarity);
            EditorGUILayout.HelpBox(Talent.PlainText(t.DescriptionFor(previewRarity)), MessageType.None);
            if (!t.DescriptionInSync && GUILayout.Button("Sync now"))
            {
                Undo.RecordObject(t, "Sync talent description");
                t.SyncDescription();
                EditorUtility.SetDirty(t);
            }
        }
        else
        {
            EditorGUILayout.HelpBox("CUSTOM TEXT - NOT synced. Changing the numbers above will NOT change this text, and cards show it as it is at every rarity. Turn Auto description on to make it follow the numbers again.",
                                    MessageType.Warning);
            EditorGUI.BeginChangeCheck();
            string text = EditorGUILayout.TextArea(desc.stringValue, wrapped, GUILayout.MinHeight(70));
            if (EditorGUI.EndChangeCheck()) { desc.stringValue = text; serializedObject.ApplyModifiedProperties(); }
            showGenerated = EditorGUILayout.Foldout(showGenerated, "What the automatic text would say", true);
            if (showGenerated) EditorGUILayout.HelpBox(Talent.PlainText(t.GeneratedDescription), MessageType.None);
            if (GUILayout.Button("Use the automatic description"))
            {
                Undo.RecordObject(t, "Auto talent description");
                t.autoDescription = true;
                t.SyncDescription();
                EditorUtility.SetDirty(t);
            }
        }
    }
}

/// <summary>
/// Talent series (Dec 2026): the numbers marked [SeriesShared] are the same on every talent of a series. Editing one in the Inspector
/// copies it to the others (<see cref="Push"/>); talentsync reports series whose shared numbers differ.
/// </summary>
public static class TalentSeriesSync
{
    public static FieldInfo[] SharedFields(System.Type type) =>
        type.GetFields(BindingFlags.Public | BindingFlags.Instance).Where(f => f.IsDefined(typeof(SeriesSharedAttribute), true)).ToArray();

    static readonly Dictionary<TalentSeries, (double time, List<Talent> list)> cache = new Dictionary<TalentSeries, (double, List<Talent>)>();

    /// <summary>Every talent asset of a series. cached: reuse a list a few seconds old (the Inspector repaints often).</summary>
    public static List<Talent> Members(TalentSeries s, bool cached = false)
    {
        double now = EditorApplication.timeSinceStartup;
        if (cached && cache.TryGetValue(s, out var c) && now - c.time < 5.0 && c.list.All(x => x != null)) return c.list;
        var list = Find(s);
        cache[s] = (now, list);
        return list;
    }

    static List<Talent> Find(TalentSeries s)
    {
        var list = new List<Talent>();
        if (s == TalentSeries.None) return list;
        foreach (string guid in AssetDatabase.FindAssets("t:Talent"))
        {
            var t = AssetDatabase.LoadAssetAtPath<Talent>(AssetDatabase.GUIDToAssetPath(guid));
            if (t != null && t.Series == s) list.Add(t);
        }
        return list.OrderBy(x => x.DisplayName).ToList();
    }

    /// <summary>Copies <paramref name="from"/>'s shared numbers to every other talent of its series. Returns the talents changed.</summary>
    public static List<string> Push(Talent from)
    {
        var changed = new List<string>();
        var fields = SharedFields(from.GetType());
        if (fields.Length == 0) return changed;
        foreach (var other in Members(from.Series))
        {
            if (other == from) continue;
            bool dirty = false;
            foreach (var f in fields)
            {
                var g = other.GetType().GetField(f.Name, BindingFlags.Public | BindingFlags.Instance);
                if (g == null || g.FieldType != f.FieldType || !g.IsDefined(typeof(SeriesSharedAttribute), true)) continue;
                object v = f.GetValue(from);
                if (Equals(g.GetValue(other), v)) continue;
                if (!dirty) Undo.RecordObject(other, "Series shared numbers");
                g.SetValue(other, v);
                dirty = true;
            }
            if (!dirty) continue;
            other.SyncDescription();
            EditorUtility.SetDirty(other);
            changed.Add(other.DisplayName);
        }
        return changed;
    }

    /// <summary>Series whose talents disagree on a shared number (nothing is changed).</summary>
    public static string Check()
    {
        var notes = new List<string>();
        foreach (TalentSeries s in System.Enum.GetValues(typeof(TalentSeries)))
        {
            var members = Members(s);
            if (members.Count < 2) continue;
            foreach (var f in SharedFields(members[0].GetType()))
            {
                var values = members.Select(m => m.GetType().GetField(f.Name)?.GetValue(m)).Where(v => v != null).Distinct().ToList();
                if (values.Count > 1) notes.Add($"{Talent.SeriesName(s)}: {f.Name} differs ({string.Join(" / ", values)})");
            }
        }
        return notes.Count == 0 ? "Series: shared numbers agree." : "Series: " + string.Join("; ", notes) + ".";
    }
}

/// <summary>Tools > AniGame > Sync Talent Descriptions: writes the automatic text into every talent asset and reports any that aren't synced.</summary>
public static class TalentDescriptionSync
{
    [MenuItem("Tools/AniGame/Sync Talent Descriptions")]
    static void Menu() => Debug.Log(SyncAll());

    public static string SyncAll()
    {
        int total = 0, auto = 0, custom = 0;
        var customNames = new System.Collections.Generic.List<string>();
        foreach (string guid in AssetDatabase.FindAssets("t:Talent"))
        {
            var t = AssetDatabase.LoadAssetAtPath<Talent>(AssetDatabase.GUIDToAssetPath(guid));
            if (t == null) continue;
            total++;
            if (!t.autoDescription) { custom++; customNames.Add(t.DisplayName); continue; }
            t.SyncDescription();
            EditorUtility.SetDirty(t); // always save: text changed in memory on load isn't marked dirty by Unity
            auto++;
        }
        AssetDatabase.SaveAssets();
        return $"Talent descriptions: {total} talents, {auto} synced with their numbers, {custom} with custom text" +
               (custom > 0 ? $" ({string.Join(", ", customNames)})" : "") + ". " + TalentSeriesSync.Check();
    }
}
