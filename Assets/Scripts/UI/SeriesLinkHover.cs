using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Hoverable words in descriptions (Dec 2026), on any UI Text without changing the screens:
/// - talent series names (<see cref="Talent.SeriesTag"/>): bold and coloured; the hover shows the series' full rules;
/// - keywords (<see cref="Talent.KeywordTag"/>, e.g. Combo Mark): coloured and UNDERLINED (legacy Text has no underline
///   tag, so thin lines are drawn under them); the hover shows the hidden rule.
/// This always-on helper finds every Text that shows one (Library, Collection, battle talent sheets, tooltips...) and reads
/// the character under the pointer from the Text's own layout.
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

    /// <summary>One hoverable word type: its exact markup, its hover text and whether it is underlined.</summary>
    struct LinkDef { public string markup; public int visibleLength; public System.Func<string> tip; public bool underline; public Color color; }

    /// <summary>One occurrence in a Text, in the Text generator's character indexes.</summary>
    struct Range { public int a, b; public int def; }

    static List<LinkDef> defs;

    static List<LinkDef> Defs()
    {
        if (defs != null) return defs;
        defs = new List<LinkDef>();
        foreach (TalentSeries s in System.Enum.GetValues(typeof(TalentSeries)))
        {
            if (s == TalentSeries.None) continue;
            var series = s;
            string tag = Talent.SeriesTag(s);
            defs.Add(new LinkDef { markup = tag, visibleLength = Talent.PlainText(tag).Length, tip = () => SeriesInfo.Detail(series), underline = false });
        }
        ColorUtility.TryParseHtmlString("#" + Talent.KeywordColor, out var kc);
        foreach (var k in Talent.Keywords)
        {
            string word = k, tag = Talent.KeywordTag(k);
            defs.Add(new LinkDef { markup = tag, visibleLength = word.Length, tip = () => Talent.KeywordInfo(word), underline = true, color = kc });
        }
        return defs;
    }

    const float ScanEvery = 0.4f;
    readonly List<Text> linked = new List<Text>();
    readonly List<RaycastResult> hits = new List<RaycastResult>();
    readonly Dictionary<Text, List<Image>> underlines = new Dictionary<Text, List<Image>>();
    float nextScan;
    Text shownOn;
    int shownDef = -1;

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
            if (!Hit(t, pos, cam, out int def, out var top, out var bottom) || !OnTop(t, pos)) continue;
            shownOn = t;
            shownDef = def;
            UITooltip.ShowSeries(Defs()[def].tip(), t.transform, top, bottom, this);
            return;
        }
        Clear();
    }

    void Clear()
    {
        if (shownOn == null && shownDef < 0) return;
        shownOn = null;
        shownDef = -1;
        UITooltip.HideSeries(this);
    }

    /// <summary>Every active Text that shows a hoverable word (a few hundred string checks every 0.4 s); keywords get their underlines.</summary>
    void Scan()
    {
        linked.Clear();
        foreach (var t in FindObjectsByType<Text>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            if (t != null && Talent.HasLink(t.text)) linked.Add(t);
        // underlines: rebuilt every scan (texts change, wrap and resize); texts that lost their keywords drop theirs
        var stale = new List<Text>();
        foreach (var kv in underlines) if (kv.Key == null || !linked.Contains(kv.Key)) stale.Add(kv.Key);
        foreach (var t in stale)
        {
            if (underlines.TryGetValue(t, out var lines)) foreach (var l in lines) if (l != null) l.gameObject.SetActive(false);
            if (t == null) underlines.Remove(t);
        }
        foreach (var t in linked) DrawUnderlines(t);
    }

    /// <summary>The hoverable words of a Text, in its generator's character indexes (Unity 2019+ leaves rich-text tags out).</summary>
    static List<Range> Ranges(Text t, out bool ok)
    {
        var list = new List<Range>();
        ok = false;
        var gen = t.cachedTextGenerator;
        if (gen == null || gen.characterCount == 0 || gen.lineCount == 0) return list;
        ok = true;
        string raw = t.text;
        bool rawSpace = gen.characterCount >= raw.Length && Talent.PlainText(raw).Length != raw.Length;
        var d = Defs();
        for (int i = 0; i < d.Count; i++)
        {
            string tag = d[i].markup;
            for (int at = raw.IndexOf(tag, System.StringComparison.Ordinal); at >= 0; at = raw.IndexOf(tag, at + tag.Length, System.StringComparison.Ordinal))
            {
                int a = rawSpace ? at : Talent.PlainText(raw.Substring(0, at)).Length;
                int len = rawSpace ? tag.Length : d[i].visibleLength;
                list.Add(new Range { a = a, b = a + len - 1, def = i });
            }
        }
        return list;
    }

    static int LineOf(IList<UILineInfo> lines, int charIndex)
    {
        int line = 0;
        for (int i = 0; i < lines.Count; i++) if (lines[i].startCharIdx <= charIndex) line = i; else break;
        return line;
    }

    /// <summary>The hoverable word under the pointer, and world points above / below it for the tooltip.</summary>
    static bool Hit(Text t, Vector2 screenPos, Camera cam, out int def, out Vector3 top, out Vector3 bottom)
    {
        def = -1;
        top = bottom = Vector3.zero;
        var ranges = Ranges(t, out bool ok);
        if (!ok || ranges.Count == 0) return false;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(t.rectTransform, screenPos, cam, out var local)) return false;
        var gen = t.cachedTextGenerator;
        float ppu = Mathf.Max(0.0001f, t.pixelsPerUnit);
        var chars = gen.characters;
        var lines = gen.lines;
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
        foreach (var r in ranges)
        {
            if (hit < r.a || hit > r.b) continue;
            int from = Mathf.Max(r.a, start), to = Mathf.Min(r.b, end);
            float left = chars[from].cursorPos.x / ppu, right = (chars[to].cursorPos.x + chars[to].charWidth) / ppu;
            float lt = lines[line].topY / ppu, lb = (lines[line].topY - lines[line].height) / ppu;
            top = t.rectTransform.TransformPoint(new Vector3((left + right) * 0.5f, lt, 0f));
            bottom = t.rectTransform.TransformPoint(new Vector3((left + right) * 0.5f, lb, 0f));
            def = r.def;
            return true;
        }
        return false;
    }

    /// <summary>Thin lines under the keywords of a Text (one per line the keyword spans), children of the Text so they move with it.</summary>
    void DrawUnderlines(Text t)
    {
        if (!underlines.TryGetValue(t, out var pool)) underlines[t] = pool = new List<Image>();
        int used = 0;
        var ranges = Ranges(t, out bool ok);
        if (ok)
        {
            var gen = t.cachedTextGenerator;
            float ppu = Mathf.Max(0.0001f, t.pixelsPerUnit);
            var chars = gen.characters;
            var lines = gen.lines;
            var d = Defs();
            foreach (var r in ranges)
            {
                if (!d[r.def].underline || r.a >= chars.Count) continue;
                int b = Mathf.Min(r.b, chars.Count - 1);
                for (int c = r.a; c <= b;)
                {
                    int line = LineOf(lines, c);
                    int lineEnd = (line + 1 < lines.Count ? lines[line + 1].startCharIdx : chars.Count) - 1;
                    int to = Mathf.Min(b, lineEnd);
                    float left = chars[c].cursorPos.x / ppu, right = (chars[to].cursorPos.x + chars[to].charWidth) / ppu;
                    float y = (lines[line].topY - lines[line].height) / ppu + 2f;
                    while (pool.Count <= used)
                    {
                        var img = UIFactory.CreateImage(t.transform, "Underline", Color.white);
                        img.raycastTarget = false;
                        pool.Add(img);
                    }
                    var u = pool[used++];
                    u.gameObject.SetActive(true);
                    u.color = d[r.def].color;
                    var rt = u.rectTransform;
                    rt.anchorMin = rt.anchorMax = t.rectTransform.pivot; // generator space is relative to the Text's pivot
                    rt.pivot = new Vector2(0f, 0.5f);
                    rt.anchoredPosition = new Vector2(left, y);
                    rt.sizeDelta = new Vector2(Mathf.Max(1f, right - left), Mathf.Max(1.5f, t.fontSize / 12f));
                    c = to + 1;
                }
            }
        }
        for (int i = used; i < pool.Count; i++) if (pool[i] != null) pool[i].gameObject.SetActive(false);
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
        return first == t.transform || t.transform.IsChildOf(first) || first.IsChildOf(t.transform);
    }
}
