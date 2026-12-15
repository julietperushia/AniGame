using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Battle HUD for the talent series (Dec 2026), shared by the 1v1 and the 3v3 screens:
/// the battle's moon in the middle (only when a Lunar Phase talent is in the battle) and each side's Song Notes,
/// big, next to its HP (only for a side with a Song &amp; Chorus talent). Both follow the event snapshots
/// (<see cref="BattleEvent.moonStep"/>, <see cref="BattleEvent.playerNotes"/>), so they change with the replay.
/// Hovering them shows the series' rules.
/// </summary>
public class SeriesHud
{
    MoonWidget moon;
    NotesBadge playerNotes, enemyNotes;
    bool playerSong, enemySong;

    public static SeriesHud Build(RectTransform parent, Vector2 moonAnchor, Vector2 moonPos, float moonSize,
                                  Vector2 notesAnchor, Vector2 playerNotesPos, Vector2 enemyNotesPos, Vector2 notesSize)
    {
        var hud = new SeriesHud();
        hud.moon = MoonWidget.Build(parent, moonAnchor, moonPos, moonSize);
        hud.playerNotes = NotesBadge.Build(parent, "PlayerNotes", notesAnchor, playerNotesPos, notesSize);
        hud.enemyNotes = NotesBadge.Build(parent, "EnemyNotes", notesAnchor, enemyNotesPos, notesSize);
        hud.Hide();
        return hud;
    }

    public void Hide()
    {
        if (moon != null) moon.gameObject.SetActive(false);
        if (playerNotes != null) playerNotes.gameObject.SetActive(false);
        if (enemyNotes != null) enemyNotes.gameObject.SetActive(false);
    }

    /// <summary>Which pieces this battle needs (call after the runtimes exist, before the replay).</summary>
    public void Setup(CardRuntime player, CardRuntime enemy)
    {
        playerSong = HasSeries(player, TalentSeries.SongAndChorus);
        enemySong = HasSeries(enemy, TalentSeries.SongAndChorus);
        bool lunar = HasSeries(player, TalentSeries.LunarPhase) || HasSeries(enemy, TalentSeries.LunarPhase);
        moon.gameObject.SetActive(lunar);
        if (lunar) moon.SetStep(0, true);
        playerNotes.gameObject.SetActive(playerSong);
        enemyNotes.gameObject.SetActive(enemySong);
        playerNotes.SetCount(player != null ? player.notes : 0, true);
        enemyNotes.SetCount(enemy != null ? enemy.notes : 0, true);
    }

    public bool MoonShown => moon != null && moon.gameObject.activeSelf;

    public void Apply(BattleEvent e, bool instant)
    {
        if (e == null) return;
        if (e.moonStep >= 0)
        {
            if (!moon.gameObject.activeSelf) moon.gameObject.SetActive(true);
            moon.SetStep(e.moonStep, instant);
        }
        if (playerSong || e.playerNotes > 0) { playerNotes.gameObject.SetActive(true); playerNotes.SetCount(e.playerNotes, instant); }
        if (enemySong || e.enemyNotes > 0) { enemyNotes.gameObject.SetActive(true); enemyNotes.SetCount(e.enemyNotes, instant); }
    }

    static bool HasSeries(CardRuntime rt, TalentSeries s)
    {
        if (rt == null) return false;
        foreach (var t in rt.talents) if (t != null && t.Series == s) return true;
        return false;
    }
}

/// <summary>The battle's moon: a disk whose shadow slides across it (NEW MOON dark, CRESCENT a sliver, FULL MOON bright).</summary>
public class MoonWidget : MonoBehaviour
{
    RectTransform shadow;
    Image disk, glow;
    Text label;
    TooltipTrigger tip;
    float size, targetX, x;
    int step = -1;

    public static MoonWidget Build(RectTransform parent, Vector2 anchor, Vector2 pos, float size)
    {
        var theme = UITheme.Instance;
        var root = UIFactory.CreateRect("BattleMoon", parent);
        root.anchorMin = root.anchorMax = anchor;
        root.pivot = new Vector2(0.5f, 0.5f);
        root.anchoredPosition = pos;
        root.sizeDelta = new Vector2(size, size + 34f);

        var glow = UIFactory.CreateImage(root, "Glow", new Color(0.75f, 0.68f, 1f, 0.35f), theme != null ? theme.glow : null);
        glow.raycastTarget = false;
        UIFactory.Place(glow.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -size * 0.5f), new Vector2(size * 2f, size * 2f));
        glow.rectTransform.pivot = new Vector2(0.5f, 0.5f);

        var disk = UIFactory.CreateImage(root, "Disk", new Color(1f, 0.96f, 0.82f, 1f), theme != null ? theme.circle : null);
        UIFactory.Place(disk.rectTransform, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(size, size));
        disk.rectTransform.pivot = new Vector2(0.5f, 1f);
        disk.raycastTarget = true;
        var mask = disk.gameObject.AddComponent<Mask>();
        mask.showMaskGraphic = true;

        var sh = UIFactory.CreateImage(disk.transform, "Shadow", new Color(0.07f, 0.06f, 0.15f, 0.97f), theme != null ? theme.circle : null);
        sh.raycastTarget = false;
        UIFactory.Place(sh.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size * 1.02f, size * 1.02f));

        var rim = UIFactory.CreateImage(root, "Rim", new Color(0.8f, 0.72f, 1f, 0.9f), theme != null ? theme.circle : null);
        rim.raycastTarget = false;
        UIFactory.Place(rim.rectTransform, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(size + 6f, size + 6f));
        rim.rectTransform.pivot = new Vector2(0.5f, 1f);
        rim.rectTransform.anchoredPosition = new Vector2(0f, 3f);
        rim.transform.SetSiblingIndex(disk.transform.GetSiblingIndex()); // behind the disk: a thin lavender ring

        var label = UIFactory.CreateText(root, "Phase", "", 20, new Color(0.84f, 0.78f, 1f), TextAnchor.LowerCenter, FontStyle.Bold);
        UIFactory.Place(label.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 0f), new Vector2(size * 2.4f, 30f));
        label.rectTransform.pivot = new Vector2(0.5f, 0f);
        UIFactory.AddOutline(label, new Color(0f, 0f, 0f, 0.85f), 1.5f);

        var w = root.gameObject.AddComponent<MoonWidget>();
        w.shadow = sh.rectTransform;
        w.disk = disk;
        w.glow = glow;
        w.label = label;
        w.size = size;
        w.tip = TooltipTrigger.Add(disk, "");
        return w;
    }

    /// <summary>0 NEW MOON, 1 CRESCENT (waxing: lit on the right), 2 FULL MOON, 3 CRESCENT (waning: lit on the left).</summary>
    public void SetStep(int s, bool instant)
    {
        s = ((s % 4) + 4) % 4;
        if (s == step && !instant) return;
        bool changed = step >= 0 && s != step;
        step = s;
        var phase = LunarCycle.PhaseOf(s);
        targetX = s == 0 ? 0f : s == 1 ? -size * 0.62f : s == 2 ? size * 1.15f : size * 0.62f;
        if (instant) { x = targetX; shadow.anchoredPosition = new Vector2(x, 0f); }
        label.text = LunarCycle.Name(phase);
        glow.color = new Color(0.75f, 0.68f, 1f, phase == MoonPhase.FullMoon ? 0.6f : phase == MoonPhase.NewMoon ? 0.15f : 0.35f);
        tip.text = $"<b><color=#B39DDB>{LunarCycle.Name(phase)}</color></b>  (step {s + 1} of 4)\n\n{SeriesInfo.Detail(TalentSeries.LunarPhase)}";
        if (changed) UIFx.PopScale((RectTransform)transform, 1.25f, 0.3f);
    }

    void Update()
    {
        if (shadow == null || Mathf.Approximately(x, targetX)) return;
        x = Mathf.MoveTowards(x, targetX, Time.unscaledDeltaTime * size * 3f);
        shadow.anchoredPosition = new Vector2(x, 0f);
    }
}

/// <summary>A side's Song: a big Note counter next to its HP.</summary>
public class NotesBadge : MonoBehaviour
{
    Text count;
    int shown = -1;

    public static NotesBadge Build(RectTransform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        var panel = UIFactory.CreatePanel(parent, name, new Color(0.1f, 0.04f, 0.1f, 0.92f), true);
        var rt = panel.rectTransform;
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        UIFactory.AddOutline(panel, new Color(0.96f, 0.56f, 0.69f, 0.95f), 2f);
        var note = UIFactory.CreateText(panel.transform, "Note", "♪", Mathf.RoundToInt(size.y * 0.62f), new Color(0.96f, 0.56f, 0.69f), TextAnchor.MiddleLeft, FontStyle.Bold);
        UIFactory.Stretch(note.rectTransform, 8, 0, 0, 14);
        var c = UIFactory.CreateText(panel.transform, "Count", "0", Mathf.RoundToInt(size.y * 0.56f), Color.white, TextAnchor.MiddleRight, FontStyle.Bold);
        UIFactory.Stretch(c.rectTransform, 0, 10, 0, 12);
        UIFactory.AddOutline(c, new Color(0f, 0f, 0f, 0.85f), 1.5f);
        var cap = UIFactory.CreateText(panel.transform, "Caption", "NOTES", Mathf.Max(11, Mathf.RoundToInt(size.y * 0.17f)), new Color(0.96f, 0.7f, 0.8f), TextAnchor.LowerCenter, FontStyle.Bold);
        UIFactory.Stretch(cap.rectTransform, 0, 0, 0, 2);
        var b = panel.gameObject.AddComponent<NotesBadge>();
        b.count = c;
        TooltipTrigger.Add(panel, "<b><color=#F48FB1>SONG</color></b>  Notes of this side's Song (shared by the whole team).\n\n" + SeriesInfo.Detail(TalentSeries.SongAndChorus));
        return b;
    }

    public void SetCount(int n, bool instant)
    {
        if (n == shown) return;
        bool up = shown >= 0 && n > shown;
        shown = n;
        count.text = n.ToString();
        if (up && !instant && gameObject.activeInHierarchy) UIFx.PopScale((RectTransform)transform, 1.18f, 0.22f);
    }
}

/// <summary>Weather (Dec 2026): the weather's element flashes in the middle of the screen at 50% opacity, then fades away.</summary>
public class WeatherFlash : MonoBehaviour
{
    Image icon, glow;
    RectTransform rt;
    float t;
    const float Hold = 0.25f, Fade = 1.1f, Alpha = 0.5f;

    public static void Show(RectTransform layer, CardElement element)
    {
        var theme = UITheme.Instance;
        if (layer == null) return;
        var root = UIFactory.CreateRect("WeatherFlash", layer);
        UIFactory.Place(root, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(460f, 460f));
        root.pivot = new Vector2(0.5f, 0.5f);
        root.anchoredPosition = Vector2.zero;
        var col = ElementSystem.GetColor(element);
        var glow = UIFactory.CreateImage(root, "Glow", new Color(col.r, col.g, col.b, 0.3f), theme != null ? theme.glow : null);
        UIFactory.Stretch(glow.rectTransform, -260, -260, -260, -260);
        var icon = UIFactory.CreateImage(root, "Element", new Color(1f, 1f, 1f, Alpha), theme != null ? theme.ElementIcon(element) : null);
        icon.preserveAspect = true;
        UIFactory.Stretch(icon.rectTransform);
        if (icon.sprite == null) icon.color = new Color(col.r, col.g, col.b, Alpha);
        var f = root.gameObject.AddComponent<WeatherFlash>();
        f.icon = icon;
        f.glow = glow;
        f.rt = root;
        root.SetAsLastSibling();
    }

    void Update()
    {
        t += Time.unscaledDeltaTime;
        float k = t <= Hold ? 1f : Mathf.Clamp01(1f - (t - Hold) / Fade);
        var c = icon.color; c.a = Alpha * k; icon.color = c;
        var g = glow.color; g.a = 0.3f * k; glow.color = g;
        rt.localScale = Vector3.one * Mathf.Lerp(0.85f, 1.12f, Mathf.Clamp01(t / (Hold + Fade)));
        if (t >= Hold + Fade) Destroy(gameObject);
    }
}

/// <summary>Battle (Dec 2026): an area at the side of the screen for one team's buff / debuff pictures
/// (the player's on the left, the enemy's on the right). Give it to a CardView with <see cref="CardView.SetStatusArea"/>.</summary>
public static class SideStatusArea
{
    /// <param name="column">true: a column of <paramref name="lanes"/> icons per row (1v1, beside the card); false: one row (3v3, under the bars).</param>
    public static RectTransform Build(RectTransform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, bool leftSide, bool column, float cell, int lanes)
    {
        var area = UIFactory.CreateRect(name, parent);
        UIFactory.Place(area, anchor, pos, size);
        var grid = area.gameObject.AddComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(cell, cell);
        grid.spacing = new Vector2(6f, 6f);
        grid.startAxis = GridLayoutGroup.Axis.Horizontal;
        if (column)
        {
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = Mathf.Max(1, lanes);
            grid.startCorner = leftSide ? GridLayoutGroup.Corner.UpperRight : GridLayoutGroup.Corner.UpperLeft; // next to the card first
            grid.childAlignment = leftSide ? TextAnchor.UpperRight : TextAnchor.UpperLeft;
        }
        else
        {
            grid.constraint = GridLayoutGroup.Constraint.FixedRowCount;
            grid.constraintCount = Mathf.Max(1, lanes);
            grid.startCorner = leftSide ? GridLayoutGroup.Corner.UpperLeft : GridLayoutGroup.Corner.UpperRight;
            grid.childAlignment = leftSide ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight;
        }
        return area;
    }
}
