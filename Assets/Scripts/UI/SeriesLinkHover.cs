using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Talent series names in descriptions (Dec 2026) are bold, coloured and hoverable: <see cref="Talent.SeriesTag"/> marks them,
/// and this always-on helper finds every Text that shows one (Library, Collection, battle talent sheets, tooltips...).
/// While the pointer rests on the series name, a second tooltip shows the series' full rules (<see cref="SeriesInfo.Detail"/>).
/// Works on any UI Text without changing the screens: the character under the pointer comes from the Text's own layout.
/// </summary>
public class SeriesLinkHover : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (FindAnyObjectByType<SeriesLinkHover>() != null) return;
        var go = new GameObject("SeriesLinkHover") { hideFlags = HideFlags.HideInHierarchy };
        DontDestroyOnLoad(go);
        go.AddComponent<SeriesLinkHover>();
    }

    const float ScanEvery = 0.4f;
    readonly List<Text> linked = new List<Text>();
    readonly List<RaycastResult> hits = new List<RaycastResult>();
    float nextScan;
    Text shownOn;
    TalentSeries shownSeries;

    void Update()
    {
        if (Time.unscaledTime >= nextScan)
        {
            nextScan = Time.unscaledTime + ScanEvery;
            Scan();
        }
        var pointer = UnityEngine.InputSystem.Pointer.current;
        if (pointer == null || linked.Count == 0) { Clear(); return; }
        Vector2 pos = pointer.position.ReadValue();
        foreach (var t in linked)
        {
            if (t == null || !t.isActiveAndEnabled || !t.canvas) continue;
            var cam = t.canvas.rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : t.canvas.rootCanvas.worldCamera;
            if (!RectTransformUtility.RectangleContainsScreenPoint(t.rectTransform, pos, cam)) continue;
            if (!Hit(t, pos, cam, out var series, out var top, out var bottom) || !OnTop(t, pos)) continue;
            if (shownOn != t || shownSeries != series)
            {
                shownOn = t;
                shownSeries = series;
            }
            UITooltip.ShowSeries(SeriesInfo.Detail(series), t.transform, top, bottom, this);
            return;
        }
        Clear();
    }

    void Clear()
    {
        if (shownOn == null && shownSeries == TalentSeries.None) return;
        shownOn = null;
        shownSeries = TalentSeries.None;
        UITooltip.HideSeries(this);
    }

    /// <summary>Every active Text that shows a series name (cheap: a few hundred string checks every 0.4 s).</summary>
    void Scan()
    {
        linked.Clear();
        foreach (var t in FindObjectsByType<Text>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            if (t != null && Talent.HasSeriesLink(t.text, out _)) linked.Add(t);
    }

    /// <summary>The series name under the pointer in this Text, and world points above / below it for the tooltip.</summary>
    static bool Hit(Text t, Vector2 screenPos, Camera cam, out TalentSeries series, out Vector3 top, out Vector3 bottom)
    {
        series = TalentSeries.None;
        top = bottom = Vector3.zero;
        var gen = t.cachedTextGenerator;
        if (gen == null || gen.characterCount == 0 || gen.lineCount == 0) return false;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(t.rectTransform, screenPos, cam, out var local)) return false;
        float ppu = Mathf.Max(0.0001f, t.pixelsPerUnit);
        var chars = gen.characters;
        var lines = gen.lines;

        // the line, then the character under the pointer (generator space = local x pixels per unit)
        int line = -1;
        for (int i = 0; i < lines.Count; i++)
        {
            float lt = lines[i].topY / ppu, lb = (lines[i].topY - lines[i].height) / ppu;
            if (local.y <= lt && local.y >= lb) { line = i; break; }
        }
        if (line < 0) return false;
        int start = lines[line].startCharIdx;
        int end = (line + 1 < lines.Count ? lines[line + 1].startCharIdx : chars.Count) - 1;
        int hit = -1;
        for (int c = start; c <= end && c < chars.Count; c++)
        {
            float x0 = chars[c].cursorPos.x / ppu, x1 = x0 + chars[c].charWidth / ppu;
            if (local.x >= x0 && local.x < x1) { hit = c; break; }
        }
        if (hit < 0) return false;

        // Unity 2019+ leaves rich-text tags out of the layout: map the series names to visible character indexes
        string raw = t.text;
        bool rawSpace = chars.Count >= raw.Length && Talent.PlainText(raw).Length != raw.Length;
        foreach (TalentSeries s in System.Enum.GetValues(typeof(TalentSeries)))
        {
            if (s == TalentSeries.None) continue;
            string tag = Talent.SeriesTag(s), name = Talent.SeriesName(s).ToUpperInvariant();
            int prefix = tag.IndexOf(name, System.StringComparison.Ordinal);
            for (int at = raw.IndexOf(tag, System.StringComparison.Ordinal); at >= 0; at = raw.IndexOf(tag, at + tag.Length, System.StringComparison.Ordinal))
            {
                int nameRaw = at + prefix;
                int a = rawSpace ? nameRaw : Talent.PlainText(raw.Substring(0, nameRaw)).Length;
                int b = a + name.Length - 1;
                if (hit < a || hit > b) continue;
                // bounds of the name on the hovered line
                int from = Mathf.Max(a, start), to = Mathf.Min(b, end);
                float left = chars[from].cursorPos.x / ppu, right = (chars[to].cursorPos.x + chars[to].charWidth) / ppu;
                float lt = lines[line].topY / ppu, lb = (lines[line].topY - lines[line].height) / ppu;
                top = t.rectTransform.TransformPoint(new Vector3((left + right) * 0.5f, lt, 0f));
                bottom = t.rectTransform.TransformPoint(new Vector3((left + right) * 0.5f, lb, 0f));
                series = s;
                return true;
            }
        }
        return false;
    }

    /// <summary>False when something else (a popup) covers the Text where the pointer is.</summary>
    bool OnTop(Text t, Vector2 pos)
    {
        var es = EventSystem.current;
        if (es == null) return true;
        hits.Clear();
        es.RaycastAll(new PointerEventData(es) { position = pos }, hits);
        if (hits.Count == 0) return true;
        var first = hits[0].gameObject.transform;
        return first == t.transform || t.transform.IsChildOf(first);
    }
}
