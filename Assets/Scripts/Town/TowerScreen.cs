using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The Spire: the 100 LOCs as the floors of one tall pixel-art tower, LOC 1 at the bottom. Click a floor to open
/// it on the location map (its stages, enemies and FIGHT). Locked floors are dark; the hero stands on the current one.
/// </summary>
public class TowerScreen : MonoBehaviour
{
    public static void BuildLayout(RectTransform canvas) => canvas.gameObject.AddComponent<TowerScreen>();

    const float Scale = 6f;          // the 16 px clock-tower art drawn at 6x
    const float ShaftCenter = 15.5f; // x of the tower shaft inside the 64 px wide pieces
    const float GroundH = 90f;
    const float TowerX = -260f, PlateX = 370f;
    float RowH = 84f, TopH = 204f, BaseH = 276f; // read from the sprites in Start

    RectTransform root, content;
    ScrollRect scroll;
    Text toastText;
    Image toastPanel;
    float toastUntil;
    int current, count;

    void Start()
    {
        root = (RectTransform)transform;
        var db = CardDatabase.Instance;
        if (db == null || db.LocationCount == 0 || PixelArt.Get("tower_floor_a") == null)
        {
            GameSession.LoadScene(SceneNames.LocationMap);
            return;
        }
        SfxSynth.Volume = PlayerProfile.Data.sfxVolume;
        count = db.LocationCount;
        current = Mathf.Clamp(PlayerProfile.HighestUnlockedLocation, 1, count);
        RowH = PixelArt.Get("tower_floor_a").rect.height * Scale;
        var topSpr = PixelArt.Get("tower_top"); if (topSpr != null) TopH = topSpr.rect.height * Scale;
        var baseSpr = PixelArt.Get("tower_base"); if (baseSpr != null) BaseH = baseSpr.rect.height * Scale;

        BuildSky();
        UIFactory.CreateTopBarWithCurrency(root, "THE SPIRE", out Button back, out Text title);
        back.onClick.AddListener(() => GameSession.Back());
        title.text = "THE SPIRE";

        scroll = UIFactory.CreateScroll(root, "TowerScroll", true, out content);
        UIFactory.Stretch((RectTransform)scroll.transform, 0, 96, 0, 0);
        scroll.scrollSensitivity = 70f;
        var v = UIFactory.AddVertical(content, 0f, 0);
        v.childForceExpandWidth = true;

        AddPicture("Top", "tower_top", TopH, null);
        for (int n = count; n >= 1; n--) AddFloor(n, db.GetLocation(n));
        AddPicture("Base", "tower_base", BaseH, null);
        var ground = UIFactory.CreateImage(content, "Ground", new Color32(0x59, 0xa6, 0x50, 255));
        UIFactory.SetLayoutSize(ground, -1, GroundH);
        var dirt = UIFactory.CreateImage(ground.transform, "Edge", new Color32(0x3f, 0x8a, 0x46, 255));
        UIFactory.TopStrip(dirt.rectTransform, 0, 8);

        var hint = UIFactory.CreateText(root, "Hint", "Every floor of the Spire is one LOC. Click a floor to see its stages and fight.", 22, UIFactory.TextMain, TextAnchor.LowerLeft, FontStyle.Bold);
        UIFactory.Place(hint.rectTransform, new Vector2(0f, 0f), new Vector2(24f, 16f), new Vector2(1100f, 34f));
        UIFactory.AddOutline(hint, new Color(0.08f, 0.05f, 0.12f, 0.9f), 2f);

        var jump = UIFactory.CreateButton(root, "CurrentButton", $"GO TO LOC {current}", new Color(0.85f, 0.3f, 0.55f), 22);
        UIFactory.Place((RectTransform)jump.transform, new Vector2(1f, 1f), new Vector2(-24f, -116f), new Vector2(260f, 60f));
        jump.onClick.AddListener(() => StartCoroutine(ScrollTo(current, 0.35f)));

        toastPanel = UIFactory.CreatePanel(root, "Toast", new Color(0.06f, 0.05f, 0.1f, 0.92f), false);
        UIFactory.Place(toastPanel.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 70f), new Vector2(1000f, 84f));
        toastText = UIFactory.CreateText(toastPanel.transform, "Text", "", 24, UIFactory.TextMain);
        UIFactory.Stretch(toastText.rectTransform, 16, 6, 16, 6);
        toastPanel.gameObject.SetActive(false);

        TestModePanel.AddButton(transform, () => GameSession.LoadScene(SceneNames.Tower));
        StartCoroutine(ScrollTo(current, 0f));
    }

    void BuildSky()
    {
        var sky = UIFactory.CreateImage(root, "Sky", new Color(0.45f, 0.68f, 0.95f), null, false, false);
        UIFactory.Stretch(sky.rectTransform);
        var theme = UIFactory.Theme;
        if (theme != null && theme.gradient != null)
        {
            var g = UIFactory.CreateImage(sky.transform, "Gradient", new Color(0.2f, 0.36f, 0.75f, 0.85f), theme.gradient, false, false);
            UIFactory.Stretch(g.rectTransform);
        }
    }

    RectTransform AddPicture(string name, string sprite, float h, Color? tint)
    {
        var row = UIFactory.CreateRect(name, content);
        UIFactory.SetLayoutSize(row, -1, h);
        var spr = PixelArt.Get(sprite);
        if (spr != null)
        {
            var img = UIFactory.CreateImage(row, "Picture", tint ?? Color.white, spr, false, false);
            float cx = TowerX + (spr.rect.width / 2f - ShaftCenter) * Scale; // line the shaft up on TowerX
            UIFactory.Place(img.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(cx, 0f), new Vector2(spr.rect.width * Scale, spr.rect.height * Scale));
        }
        return row;
    }

    void AddFloor(int n, CardDatabase.LocationData loc)
    {
        bool unlocked = PlayerProfile.IsLocationUnlocked(n);
        bool cleared = PlayerProfile.IsLocationCleared(n);
        int done = PlayerProfile.ClearedFloors(n);
        int floors = loc != null ? loc.FloorCount : 0;
        string sprite = n % 10 == 0 ? "tower_ring" : (n * 7) % 3 == 0 ? "tower_floor_b" : "tower_floor_a";
        var row = AddPicture($"LOC {n}", sprite, RowH, unlocked ? Color.white : new Color(0.38f, 0.4f, 0.5f));

        var number = UIFactory.CreateText(row, "Number", n.ToString(), 44, unlocked ? UIFactory.TextMain : UIFactory.TextDim, TextAnchor.MiddleRight, FontStyle.Bold);
        UIFactory.Place(number.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(TowerX - 190f, 0f), new Vector2(150f, 60f));
        UIFactory.AddOutline(number, new Color(0.08f, 0.05f, 0.12f, 1f), 2.5f);

        Color plateColor = n == current && !cleared ? new Color(0.85f, 0.3f, 0.55f, 0.95f)
                         : cleared ? new Color(0.16f, 0.45f, 0.32f, 0.92f)
                         : unlocked ? new Color(0.35f, 0.25f, 0.6f, 0.92f)
                         : new Color(0.12f, 0.12f, 0.18f, 0.85f);
        var plate = UIFactory.CreatePanel(row, n == current ? "CurrentFloor" : "Plate", plateColor, true);
        UIFactory.Place(plate.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(PlateX, 0f), new Vector2(640f, RowH - 10f));
        UIFactory.AddOutline(plate, n == current ? UIFactory.Gold : new Color(0.08f, 0.05f, 0.12f, 0.9f), 2f);
        var btn = plate.gameObject.AddComponent<Button>();
        btn.targetGraphic = plate;
        btn.gameObject.AddComponent<UIButtonFx>();
        int number_ = n;
        btn.onClick.AddListener(() => OnFloor(number_));

        string state = cleared ? "<color=#7CFC6A>CLEARED</color>" : unlocked ? $"<color=#FFD54F>{done}/{floors} STAGES</color>" : "<color=#9A93B5>LOCKED</color>";
        string title = loc != null ? loc.Title : $"LOC {n}";
        string anime = loc != null && !string.IsNullOrEmpty(loc.anime) ? loc.anime : "";
        var t = UIFactory.CreateText(plate.transform, "Text", $"<b>{title}</b>   <size=20>{state}</size>" + (anime.Length > 0 ? $"\n<size=20><color=#E6DDF5>{anime}</color></size>" : ""), 28, UIFactory.TextMain, TextAnchor.MiddleLeft);
        UIFactory.Stretch(t.rectTransform, 24, 6, 16, 6);
        UIFactory.BestFit(t, 14);

        if (n == current)
        {
            var hero = PixelArt.Get("knight_idle_0");
            if (hero != null)
            {
                var h = UIFactory.CreateImage(row, "Hero", Color.white, hero, false, false);
                float hs = 2f; // the knight is drawn at 1x in town: 2x here
                UIFactory.Place(h.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(-110f, hero.rect.height * hs / 2f - RowH / 2f), new Vector2(hero.rect.width * hs, hero.rect.height * hs));
                UIFx.Bob(h.rectTransform, 4f, 2f);
            }
            var here = UIFactory.CreateText(row, "Here", "YOU ARE HERE", 18, UIFactory.Gold, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIFactory.Place(here.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(PlateX + 230f, RowH / 2f - 6f), new Vector2(200f, 26f));
            UIFactory.AddOutline(here, new Color(0.08f, 0.05f, 0.12f, 1f), 2f);
        }
    }

    void OnFloor(int n)
    {
        if (!PlayerProfile.IsLocationUnlocked(n))
        {
            SfxSynth.Play("fail", 0.6f);
            Toast($"LOC {n} opens when you beat the last stage of LOC {n - 1}.");
            return;
        }
        SfxSynth.Play("click", 0.6f);
        GameSession.SelectedLocation = n;
        GameSession.LoadScene(SceneNames.LocationMap);
    }

    void Toast(string text)
    {
        toastText.text = text;
        toastPanel.gameObject.SetActive(true);
        toastPanel.transform.SetAsLastSibling();
        toastUntil = Time.unscaledTime + 3.5f;
    }

    IEnumerator ScrollTo(int n, float duration)
    {
        yield return null;
        Canvas.ForceUpdateCanvases();
        var viewport = scroll.viewport != null ? scroll.viewport : (RectTransform)scroll.transform;
        float viewH = viewport.rect.height;
        float total = content.rect.height;
        float rowCenter = TopH + (count - n) * RowH + RowH * 0.5f;
        float goal = Mathf.Clamp(rowCenter - viewH * 0.5f, 0f, Mathf.Max(0f, total - viewH));
        float from = content.anchoredPosition.y;
        scroll.velocity = Vector2.zero;
        for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / duration);
            content.anchoredPosition = new Vector2(content.anchoredPosition.x, Mathf.Lerp(from, goal, k));
            yield return null;
        }
        content.anchoredPosition = new Vector2(content.anchoredPosition.x, goal);
    }

    void Update()
    {
        if (toastPanel != null && toastPanel.gameObject.activeSelf && Time.unscaledTime > toastUntil) toastPanel.gameObject.SetActive(false);
    }
}
