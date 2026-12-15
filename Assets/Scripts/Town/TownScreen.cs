using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

/// <summary>
/// The pixel-art town, the game's hub. Every module is a building: walk to its door and press E / Space, or click
/// it and the hero walks there and goes in. The Spire (the 100 LOCs) is the tall tower north of the plaza.
/// World = sprites from Resources/Pixel placed by town_layout.json; HUD = the usual overlay canvas.
/// </summary>
public class TownScreen : MonoBehaviour
{
    public static void BuildLayout(RectTransform canvas) => canvas.gameObject.AddComponent<TownScreen>();

    /// <summary>Reference resolution of the pixel camera: 640x360 = 3x at 1080p, 4x at 1440p.</summary>
    public const int RefWidth = 640, RefHeight = 360;
    const float InteractRange = 0.9f;  // from a door
    const float SideRange = 0.6f;      // from any wall of the building

    public class Spot
    {
        public TownObject obj;
        public SpriteRenderer sr;
        public Vector2 door;
        public bool hasArea;
        public Rect area;          // the building's collider: it can be used from any side
        public string action, label;
        public Text name, badge;
        public NpcInfo npc;        // world NPCs
    }

    WorldStreamer streamer;
    public bool HasHero => player != null;
    public Vector2 HeroFeet => player != null ? player.Feet : Vector2.zero;

    RectTransform root, labels;
    Camera cam;
    TownLayout layout;
    TownGrid grid;
    TownPlayer player;
    GameObject world;
    readonly List<Spot> spots = new List<Spot>();
    Spot near, hover;
    Image promptPanel, toastPanel;
    Text promptText, toastText;
    float toastUntil, badgeT;
    SpriteRenderer marker;
    Vector3 camPos;
    bool camInit, leaving;
    int sageLine;
    SpriteRenderer chestSr;
    Sprite[] chestFrames;
    Spot chestSpot;
    float chestT;
    Spot focus; // the tour shows this building: the camera looks at it instead of the hero
    RectTransform miniMap, miniDot, miniView;
    Text miniCoords;
    Spot teleportTarget;

    void Start()
    {
        root = (RectTransform)transform;
        if (!PlayerProfile.HasCharacter)
        {
            GameSession.LoadScene(SceneNames.Character);
            return;
        }
        SfxSynth.Volume = PlayerProfile.Data.sfxVolume;
        layout = PixelArt.Layout;
        if (layout == null || layout.objects == null || layout.grid == null || PixelArt.Get("ground") == null)
        {
            ShowMissingArt();
            return;
        }
        grid = new TownGrid(layout);
        SetupCamera();
        BuildWorld();
        BuildHud();
        SpawnPlayer();
        TestModePanel.AddButton(transform, RefreshBadges);
        RefreshBadges();
        TutorialRunner.WorldRect = SpotScreenRect;
        TutorialRunner.WorldFocus = FocusOn;
        LateUpdate();
        if (!string.IsNullOrEmpty(PlayerProfile.LoadWarning))
        {
            Toast($"<color=#FF6B6B>{PlayerProfile.LoadWarning}</color>", 9f);
            PlayerProfile.LoadWarning = null;
        }
        if (teleportTarget != null) StartCoroutine(TeleportIn(teleportTarget));
    }

    // ------------------------------------------------------------------ the hero's place in the save

    const float PositionSaveSeconds = 60f;
    float posSaveT;
    Vector2 lastSavedPos;

    /// <summary>Keeps where the hero stands in the save (in memory every frame, on disk when asked), so the game
    /// reopens at the same place after a restart.</summary>
    void RememberPosition(bool writeFile)
    {
        if (player == null || PlayerProfile.Data == null) return;
        var d = PlayerProfile.Data;
        Vector2 p = player.Feet;
        d.hasTownPos = true;
        d.townX = p.x;
        d.townY = p.y;
        if (!writeFile) return;
        lastSavedPos = p;
        posSaveT = 0f;
        PlayerProfile.Save();
    }

    void OnApplicationQuit() => RememberPosition(true);
    void OnApplicationPause(bool paused) { if (paused) RememberPosition(true); }

    void OnDestroy()
    {
        if (TutorialRunner.WorldFocus == (System.Action<string>)FocusOn) TutorialRunner.WorldFocus = null;
        if (TutorialRunner.WorldRect == (System.Func<string, Rect?>)SpotScreenRect) TutorialRunner.WorldRect = null;
    }

    // ------------------------------------------------------------------ guided tour (world targets)

    Spot SpotById(string id) => string.IsNullOrEmpty(id) ? null : spots.FirstOrDefault(s => s.obj.id == id);

    /// <summary>The tour points at a building: the camera glides there (null = back to the hero).</summary>
    void FocusOn(string id) => focus = SpotById(id);

    /// <summary>A building's visible part in screen pixels, for the tour's frame.</summary>
    Rect? SpotScreenRect(string id)
    {
        var s = SpotById(id);
        if (s == null || s.sr == null || cam == null) return null;
        var b = s.sr.bounds;
        float top = Mathf.Min(b.max.y, cam.transform.position.y + cam.orthographicSize - 0.2f);
        float bottom = Mathf.Min(b.min.y, s.door.y - 0.2f);
        Vector3 a = cam.WorldToScreenPoint(new Vector3(b.min.x, bottom, 0f));
        Vector3 c = cam.WorldToScreenPoint(new Vector3(b.max.x, top, 0f));
        return Rect.MinMaxRect(Mathf.Min(a.x, c.x), Mathf.Min(a.y, c.y), Mathf.Max(a.x, c.x), Mathf.Max(a.y, c.y));
    }

    // ------------------------------------------------------------------ world

    void SetupCamera()
    {
        cam = Camera.main;
        if (cam == null)
        {
            var go = new GameObject("Main Camera");
            go.tag = "MainCamera";
            cam = go.AddComponent<Camera>();
        }
        cam.orthographic = true;
        cam.orthographicSize = RefHeight / 2f / PixelArt.PPU;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color32(80, 155, 102, 255); // grass, for the world not built yet
        cam.allowHDR = false;
        cam.allowMSAA = false;
        cam.allowDynamicResolution = false;
        var ppc = cam.GetComponent<PixelPerfectCamera>();
        if (ppc == null) ppc = cam.gameObject.AddComponent<PixelPerfectCamera>();
        ppc.assetsPPU = (int)PixelArt.PPU;
        ppc.refResolutionX = RefWidth;
        ppc.refResolutionY = RefHeight;
        ppc.gridSnapping = PixelPerfectCamera.GridSnapping.PixelSnapping;
        ppc.cropFrame = PixelPerfectCamera.CropFrame.None;
    }

    SpriteRenderer NewSprite(string goName, string sprite, Vector2 pos, int order)
    {
        var s = PixelArt.Get(sprite);
        if (s == null) return null;
        var go = new GameObject(goName);
        go.transform.SetParent(world.transform, false);
        go.transform.position = PixelArt.Snap(pos);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = s;
        sr.sortingOrder = order;
        return sr;
    }

    void BuildWorld()
    {
        world = new GameObject("Town");
        NewSprite("Ground", "ground", Vector2.zero, -20000);
        foreach (var o in layout.objects)
        {
            if (o == null || string.IsNullOrEmpty(o.sprite)) continue;
            bool bossLocked = o.action == "boss" && !PlayerProfile.BossUnlocked;
            string spriteName = bossLocked && !string.IsNullOrEmpty(o.lockedSprite) ? o.lockedSprite : o.sprite;
            var sr = NewSprite(string.IsNullOrEmpty(o.id) ? o.sprite : o.id, spriteName, new Vector2(o.x, o.y), PixelArt.SortOrder(o.y));
            if (sr == null) continue;
            bool looped = o.frames != null && o.frames.Length > 1 && o.fps > 0f;
            if (looped) // the portal keeps spinning even while it is locked
                sr.gameObject.AddComponent<TownSpriteAnim>().Init(o.frames, o.fps, o.npc ? UnityEngine.Random.value : 0f);
            if (o.id == "chest" && o.frames != null && o.frames.Length > 1)
            {
                chestSr = sr;
                chestFrames = o.frames.Select(PixelArt.Get).ToArray();
            }
            if (bossLocked && string.IsNullOrEmpty(o.lockedSprite)) sr.color = new Color(0.6f, 0.56f, 0.6f);
            if (o.hasDoor && !string.IsNullOrEmpty(o.action)) AddSpot(o, sr, new Vector2(o.doorX, o.doorY), o.action, o.label);
            else if (o.npc && o.id == "sage") AddSpot(o, sr, new Vector2(o.x, o.y - 0.55f), "talk", "THE GUIDE");
        }
        marker = NewSprite("Marker", "ui_marker", Vector2.zero, -19000);
        if (marker != null) marker.gameObject.SetActive(false);
        chestSpot = spots.FirstOrDefault(s => s.obj.id == "chest");
        streamer = gameObject.AddComponent<WorldStreamer>();
        streamer.Init(this, grid, PlayerProfile.WorldSeed);
    }

    Spot AddSpot(TownObject o, SpriteRenderer sr, Vector2 door, string action, string label)
    {
        var spot = new Spot { obj = o, sr = sr, door = door, action = action, label = string.IsNullOrEmpty(label) ? action.ToUpper() : label };
        if (o.hasCol && o.col != null && o.col.Length == 4)
        {
            spot.hasArea = true;
            spot.area = Rect.MinMaxRect(o.col[0], o.col[1], o.col[2], o.col[3]);
        }
        spots.Add(spot);
        return spot;
    }

    /// <summary>NPCs and landmarks of a world chunk that was just built.</summary>
    public Spot AddWorldSpot(TownObject o, SpriteRenderer sr, Vector2 door, string action, string label)
    {
        var s = AddSpot(o, sr, door, action, label);
        if (labels != null) MakeLabels(s);
        return s;
    }

    /// <summary>The chunk was removed (too far away).</summary>
    public void RemoveWorldSpot(Spot s)
    {
        if (s == null) return;
        spots.Remove(s);
        if (s.name != null) Destroy(s.name.gameObject);
        if (s.badge != null) Destroy(s.badge.gameObject);
        if (near == s) near = null;
        if (hover == s) hover = null;
        if (focus == s) focus = null;
    }

    void MakeLabels(Spot s)
    {
        s.name = UIFactory.CreateText(labels, "Name " + s.label, s.label, 24, UIFactory.TextMain, TextAnchor.LowerCenter, FontStyle.Bold);
        s.name.rectTransform.pivot = new Vector2(0.5f, 0f);
        s.name.rectTransform.sizeDelta = new Vector2(420, 36);
        s.name.horizontalOverflow = HorizontalWrapMode.Overflow;
        UIFactory.AddOutline(s.name, new Color(0.08f, 0.05f, 0.12f, 1f), 2f);
        s.name.gameObject.SetActive(false);
        s.badge = UIFactory.CreateText(labels, "Badge " + s.label, BadgeFor(s), 20, UIFactory.Gold, TextAnchor.LowerCenter, FontStyle.Bold);
        s.badge.rectTransform.pivot = new Vector2(0.5f, 0f);
        s.badge.rectTransform.sizeDelta = new Vector2(320, 30);
        s.badge.horizontalOverflow = HorizontalWrapMode.Overflow;
        UIFactory.AddOutline(s.badge, new Color(0.08f, 0.05f, 0.12f, 1f), 2f);
    }

    void SpawnPlayer()
    {
        Vector2 start = new Vector2(layout.spawnX, layout.spawnY);
        var saved = PlayerProfile.Data;
        if (saved != null && saved.hasTownPos) start = new Vector2(saved.townX, saved.townY); // where the last session ended
        string tp = GameSession.TeleportTo;
        GameSession.TeleportTo = null;
        if (GameSession.TownFeet.HasValue) start = GameSession.TownFeet.Value; // back where the hero stood
        var back = string.IsNullOrEmpty(GameSession.TownSpawn) ? null : WorldGen.LandmarkPos(streamer.Seed, GameSession.TownSpawn);
        if (back.HasValue) start = back.Value;
        var lm = string.IsNullOrEmpty(tp) ? null : WorldGen.LandmarkPos(streamer.Seed, tp);
        if (lm.HasValue) start = lm.Value;
        streamer.LoadAround(start);                       // the world around the hero is there before they appear
        var from = SpotById(GameSession.TownSpawn);
        if (from != null) start = from.door + new Vector2(0f, -0.15f);
        teleportTarget = SpotById(tp);
        if (teleportTarget != null) { start = teleportTarget.door; from = null; }
        streamer.LoadAround(start);
        var go = new GameObject("Hero");
        go.transform.SetParent(world.transform, false);
        player = go.AddComponent<TownPlayer>();
        player.Init(grid, start, 0);
        lastSavedPos = player.Feet;
        if (from != null && from.action == "hidden") StartCoroutine(PortalArrive(from));
    }

    // ------------------------------------------------------------------ HUD

    void BuildHud()
    {
        labels = UIFactory.CreateRect("Labels", root);
        UIFactory.Stretch(labels);
        foreach (var s in spots) MakeLabels(s);

        UIFactory.CreateTopBarWithCurrency(root, "TOWN", out Button back, out Text title);
        UIFactory.ButtonLabel(back).text = "MENU";
        back.onClick.AddListener(() => Leave(SceneNames.MainMenu, null));
        title.text = "TOWN";
        TooltipTrigger.Add(back.image, "<b>Menu</b> (Escape)\nThe button screen (also in YOUR HOUSE): every building as a button that opens it right away (you stay where you are; only PLAY takes you to the Tower), SETTINGS, reset and quit.");

        var help = UIFactory.CreateText(root, "Help", "WASD / ARROWS  walk     SHIFT  run     E / SPACE  enter     CLICK  walk there", 20, UIFactory.TextMain, TextAnchor.LowerLeft, FontStyle.Bold);
        UIFactory.Place(help.rectTransform, new Vector2(0f, 0f), new Vector2(24f, 16f), new Vector2(1000f, 34f));
        UIFactory.AddOutline(help, new Color(0.08f, 0.05f, 0.12f, 0.9f), 2f);

        BuildMiniMap();

        var tut = UIFactory.CreateButton(root, "TownTutorialButton", "TUTORIAL", new Color(0.9f, 0.6f, 0.15f), 22);
        UIFactory.Place((RectTransform)tut.transform, new Vector2(1f, 0f), new Vector2(-140f, PlayerProfile.TestModeAvailable ? 110f : 40f), new Vector2(240f, 60f));
        tut.onClick.AddListener(() => TutorialMenu.Open(transform));
        TooltipTrigger.Add(tut.image, "<b>Tutorial</b>\nA guided tour of every building (a small reward the first time each) and the tutorial book.");

        promptPanel = UIFactory.CreatePanel(root, "Prompt", new Color(0.05f, 0.06f, 0.1f, 0.88f), true);
        UIFactory.Place(promptPanel.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 60f), new Vector2(640f, 64f));
        UIFactory.AddOutline(promptPanel, new Color(1f, 0.83f, 0.35f, 0.65f), 2f);
        var pb = promptPanel.gameObject.AddComponent<Button>();
        pb.targetGraphic = promptPanel;
        pb.onClick.AddListener(() => { if (near != null) Activate(near); });
        promptText = UIFactory.CreateText(promptPanel.transform, "Text", "", 28, UIFactory.TextMain, TextAnchor.MiddleCenter, FontStyle.Bold);
        UIFactory.Stretch(promptText.rectTransform, 12, 4, 12, 4);
        UIFactory.BestFit(promptText, 16);
        promptPanel.gameObject.SetActive(false);

        toastPanel = UIFactory.CreatePanel(root, "Toast", new Color(0.06f, 0.05f, 0.1f, 0.92f), false);
        UIFactory.Place(toastPanel.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 140f), new Vector2(1180f, 104f));
        UIFactory.AddOutline(toastPanel, new Color(0.75f, 0.6f, 1f, 0.6f), 2f);
        toastText = UIFactory.CreateText(toastPanel.transform, "Text", "", 24, UIFactory.TextMain, TextAnchor.MiddleCenter);
        UIFactory.Stretch(toastText.rectTransform, 20, 8, 20, 8);
        UIFactory.BestFit(toastText, 14);
        toastPanel.gameObject.SetActive(false);
    }

    void ShowMissingArt()
    {
        UIFactory.CreateBackground(root, new Color(0.2f, 0.45f, 0.3f, 0.9f), UIFactory.BgDark, out _);
        UIFactory.CreateTopBarWithCurrency(root, "TOWN", out Button back, out _);
        back.onClick.AddListener(() => GameSession.LoadScene(SceneNames.MainMenu));
        var t = UIFactory.CreateText(root, "Missing", "The town's pixel art is missing (Assets/Resources/Pixel).\nUse BACK to open the menu.", 32, UIFactory.TextMain);
        UIFactory.Place(t.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1400f, 300f));
    }

    void Toast(string text, float seconds = 4.5f)
    {
        if (toastPanel == null) return;
        toastText.text = text;
        toastPanel.gameObject.SetActive(true);
        toastPanel.transform.SetAsLastSibling();
        toastUntil = Time.unscaledTime + seconds;
    }

    // ------------------------------------------------------------------ frame

    bool IsModal()
    {
        if (TutorialRunner.IsRunning) return true;
        foreach (Transform t in transform)
            if (t.gameObject.activeSelf && (t.name == "TutorialMenu" || t.name == "TestModePanel" || t.name == "SettingsPanel" || t.name == "NpcDialog")) return true;
        return false;
    }

    void Update()
    {
        if (grid == null || player == null) return;
        bool modal = IsModal() || leaving;
        player.Locked = modal;

        // Space / Enter must not press the last clicked HUD button again
        var es = EventSystem.current;
        if (es != null && es.currentSelectedGameObject != null && es.currentSelectedGameObject.GetComponent<Button>() != null)
            es.SetSelectedGameObject(null);

        near = FindNear();
        hover = null;
        var mouse = Mouse.current;
        if (!modal && mouse != null && cam != null)
        {
            bool overUI = es != null && es.IsPointerOverGameObject();
            Vector2 sp = mouse.position.ReadValue();
            Vector2 wp = cam.ScreenToWorldPoint(new Vector3(sp.x, sp.y, 10f));
            if (!overUI)
            {
                hover = Pick(wp);
                if (mouse.leftButton.wasPressedThisFrame) OnClick(wp);
            }
        }
        var kb = Keyboard.current;
        if (!modal && kb != null && near != null &&
            (kb.eKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame))
            Activate(near);

        if (promptPanel != null)
        {
            bool show = near != null && !modal;
            if (promptPanel.gameObject.activeSelf != show) promptPanel.gameObject.SetActive(show);
            if (show) promptText.text = $"<color=#FFD54F>[E]</color>  {Verb(near)} {near.label}";
        }
        if (toastPanel != null && toastPanel.gameObject.activeSelf && Time.unscaledTime > toastUntil) toastPanel.gameObject.SetActive(false);
        if (marker != null)
        {
            bool m = player.HasPath;
            if (marker.gameObject.activeSelf != m) marker.gameObject.SetActive(m);
            if (m) marker.transform.position = PixelArt.Snap(player.PathTarget + new Vector2(0f, TownGrid.FootOffset));
        }
        if (chestSr != null && chestFrames.Length > 1)
        {
            // the card chest opens when the hero comes close and closes again when they leave
            bool open = chestSpot != null && Vector2.Distance(player.Feet, chestSpot.door) < 1.7f;
            chestT = Mathf.Clamp(chestT + (open ? 1f : -1f) * Time.deltaTime * 12f, 0f, chestFrames.Length - 1);
            var f = chestFrames[Mathf.RoundToInt(chestT)];
            if (f != null && chestSr.sprite != f) chestSr.sprite = f;
        }
        badgeT += Time.unscaledDeltaTime;
        if (badgeT > 2f) { badgeT = 0f; RefreshBadges(); }
    }

    void LateUpdate()
    {
        if (grid == null || player == null || cam == null) return;
        if (!leaving && !player.Frozen)
        {
            RememberPosition(false);
            posSaveT += Time.unscaledDeltaTime;
            if (posSaveT >= PositionSaveSeconds && (player.Feet - lastSavedPos).sqrMagnitude > 1f) RememberPosition(true); // a crash loses at most a minute of walking
        }
        Vector2 target = player.Feet + new Vector2(0f, 0.7f);
        if (focus != null && focus.sr != null)
        {
            var fb = focus.sr.bounds;
            target = new Vector2(fb.center.x, Mathf.Min(fb.center.y, focus.obj.y + 2.5f) - 1.4f); // building above the middle: the tour box fits under it
        }
        var goal = new Vector3(target.x, target.y, -10f); // the world goes on forever: no edges
        camPos = camInit ? Vector3.Lerp(camPos, goal, 1f - Mathf.Exp(-9f * Time.unscaledDeltaTime)) : goal;
        camInit = true;
        cam.transform.position = new Vector3(PixelArt.Snap(camPos.x), PixelArt.Snap(camPos.y), -10f);
        PlaceLabels();
        UpdateMiniMap();
    }

    void PlaceLabels()
    {
        foreach (var s in spots)
        {
            if (s.sr == null) continue;
            bool showName = s == near || s == hover;
            if (s.name.gameObject.activeSelf != showName) s.name.gameObject.SetActive(showName);
            bool showBadge = !string.IsNullOrEmpty(s.badge.text);
            if (s.badge.gameObject.activeSelf != showBadge) s.badge.gameObject.SetActive(showBadge);
            if (!showName && !showBadge) continue;
            var b = s.sr.bounds;
            float top = Mathf.Min(b.max.y, s.obj.y + 5f) + 0.12f;
            Vector3 screen = cam.WorldToScreenPoint(new Vector3(b.center.x, top, 0f));
            RectTransformUtility.ScreenPointToLocalPointInRectangle(labels, screen, null, out Vector2 local);
            s.badge.rectTransform.anchoredPosition = local;
            s.name.rectTransform.anchoredPosition = local + new Vector2(0f, showBadge ? 28f : 0f);
            s.name.color = s == hover ? UIFactory.Gold : UIFactory.TextMain;
        }
    }

    static string Verb(Spot s)
    {
        switch (s.action)
        {
            case "talk": case "npc": return "Talk to";
            case "collection": return s.obj.id == "chest" ? "Open the" : "Enter";
            default: return "Enter";
        }
    }

    /// <summary>How close the hero is to using a spot, 0..1 (lower = closer), or above 1 when out of reach.
    /// A building can be used from its door or from any of its walls.</summary>
    float Reach(Spot s)
    {
        float r = Vector2.Distance(player.Feet, s.door) / InteractRange;
        if (s.hasArea)
        {
            Vector2 c = player.Feet + new Vector2(0f, TownGrid.FootOffset);
            float dx = Mathf.Max(s.area.xMin - c.x, 0f, c.x - s.area.xMax);
            float dy = Mathf.Max(s.area.yMin - c.y, 0f, c.y - s.area.yMax);
            r = Mathf.Min(r, Mathf.Sqrt(dx * dx + dy * dy) / SideRange);
        }
        return r;
    }

    Spot FindNear()
    {
        Spot best = null;
        float bestR = 1f;
        foreach (var s in spots)
        {
            float r = Reach(s);
            if (r < bestR) { bestR = r; best = s; }
        }
        return best;
    }

    /// <summary>Where to walk to use a spot: its door or the nearest free place along any of its walls.</summary>
    List<Vector2> ApproachPoints(Spot s)
    {
        var pts = new List<(Vector2 p, float score)>();
        void Try(Vector2 p, float bonus)
        {
            if (grid.FeetFree(p)) pts.Add((p, Vector2.Distance(p, player.Feet) - bonus));
        }
        Try(s.door, 1.2f); // doors win unless a wall is much closer
        if (s.hasArea)
        {
            var a = s.area;
            for (float x = a.xMin + 0.2f; x <= a.xMax - 0.2f; x += 0.5f)
            {
                Try(new Vector2(x, a.yMin - 0.35f), 0f);
                Try(new Vector2(x, a.yMax + 0.05f), 0f);
            }
            for (float y = a.yMin; y <= a.yMax; y += 0.5f)
            {
                Try(new Vector2(a.xMin - 0.35f, y), 0f);
                Try(new Vector2(a.xMax + 0.35f, y), 0f);
            }
        }
        return pts.OrderBy(t => t.score).Select(t => t.p).ToList();
    }

    Spot Pick(Vector2 wp)
    {
        Spot best = null;
        foreach (var s in spots)
        {
            if (s.sr == null) continue;
            var b = s.sr.bounds;
            if (wp.x < b.min.x || wp.x > b.max.x || wp.y < b.min.y || wp.y > b.max.y) continue;
            if (best == null || s.sr.sortingOrder > best.sr.sortingOrder) best = s;
        }
        return best;
    }

    void OnClick(Vector2 wp)
    {
        var target = Pick(wp);
        if (target != null)
        {
            if (Reach(target) < 1f) { player.FaceToward(target.door); Activate(target); return; }
            bool ok = false;
            int tries = 0;
            foreach (var p in ApproachPoints(target))
            {
                if (++tries > 6) break;
                ok = player.GoTo(p, () =>
                {
                    if (leaving || Reach(target) > 1.4f) return;
                    player.FaceToward(target.hasArea ? target.area.center : target.door);
                    Activate(target);
                });
                if (ok) break;
            }
            if (!ok) Toast("You can't get there from here.", 2.5f);
            else SfxSynth.Play("click", 0.35f);
            return;
        }
        player.GoTo(grid.NearestFree(wp, 1.5f), null);
    }

    // ------------------------------------------------------------------ actions

    void Activate(Spot s)
    {
        if (leaving || s == null) return;
        switch (s.action)
        {
            case "tower":
                Leave(Application.CanStreamedLevelBeLoaded(SceneNames.Tower) ? SceneNames.Tower : SceneNames.LocationMap, s);
                break;
            case "character": Leave(SceneNames.Character, s); break;
            case "collection": Leave(SceneNames.Collection, s); break;
            case "library": Leave(SceneNames.Library, s); break;
            case "buffs": Leave(SceneNames.Buffs, s); break;
            case "shop": Leave(SceneNames.Shop, s); break;
            case "gacha": Leave(SceneNames.Gacha, s); break;
            case "farm": Leave(SceneNames.Farm, s); break;
            case "minigames": Leave(SceneNames.Minigames, s); break;
            case "boss":
                if (PlayerProfile.BossUnlocked) Leave(SceneNames.Boss, s);
                else
                {
                    SfxSynth.Play("fail", 0.6f);
                    Toast($"<color=#FF9E9E>The Old Mine is sealed.</color> Own {PlayerProfile.BossUnlockGodCards} God card to face the bosses inside (you have {PlayerProfile.GodCards}).");
                }
                break;
            case "hidden":
                if (PlayerProfile.HiddenUnlocked) StartCoroutine(EnterPortal(s));
                else
                {
                    SfxSynth.Play("fail", 0.6f);
                    Toast($"<color=#C9A2FF>The portal is asleep.</color> Own {GameRules.HiddenUnlockCards} cards of Mythic rarity or higher to wake it (you have {PlayerProfile.HighRarityCards}).");
                }
                break;
            case "tutorial":
                SfxSynth.Play("click", 0.5f);
                TutorialMenu.Open(transform);
                break;
            case "npc": if (s.npc != null) NpcDialog.Open(transform, s.npc, FightNpc); break;
            case "menu": Leave(SceneNames.MainMenu, s); break; // your house: the button screen
            case "settings":                                   // the storage: settings (export / import opens in the house)
                SfxSynth.Play("click", 0.5f);
                SettingsPanel.Open(transform, () => { GameSession.OpenSaveData = true; Leave(SceneNames.MainMenu, s); });
                break;
            case "talk": Talk(); break;
        }
    }

    /// <summary>Dev bridge (npctalk): opens the dialog of the traveller closest to the hero.</summary>
    public string TalkToNearestNpc()
    {
        if (player == null) return "no hero";
        Spot best = null;
        float bd = float.MaxValue;
        foreach (var s in spots)
        {
            if (s.npc == null) continue;
            float d = Vector2.Distance(s.door, player.Feet);
            if (d < bd) { bd = d; best = s; }
        }
        if (best == null) return "no NPC loaded";
        Activate(best);
        return $"{best.npc.name} (id {best.npc.id}, LOC {best.npc.power}{(best.npc.team ? ", 3v3" : "")}, {bd:0.0} tiles away)";
    }

    /// <summary>FIGHT in an NPC's dialog: off to the battle; coming back puts the hero where they stood.</summary>
    void FightNpc(NpcInfo npc)
    {
        if (leaving || npc == null) return;
        leaving = true;
        if (player != null) { player.Stop(); player.Locked = true; GameSession.TownFeet = player.Feet; RememberPosition(true); }
        GameSession.TownSpawn = null;
        GameSession.StartNpcBattle(npc);
    }

    void Leave(string scene, Spot from)
    {
        if (leaving) return;
        if (!Application.CanStreamedLevelBeLoaded(scene))
        {
            Toast($"The {scene} scene isn't built yet: Tools > AniGame > Steps > Build Scenes.");
            return;
        }
        leaving = true;
        if (player != null) { player.Stop(); player.Locked = true; GameSession.TownFeet = player.Feet; RememberPosition(true); }
        GameSession.TownSpawn = from != null ? from.obj.id : null;
        SfxSynth.Play("whoosh", 0.5f);
        GameSession.LoadScene(scene);
    }

    // ------------------------------------------------------------------ minimap

    const int MiniW = 64, MiniH = 48;     // tiles shown around the hero
    const float MiniScale = 3f;           // UI pixels per tile
    Texture2D miniTex;
    Color32[] miniPix;
    Vector2Int miniAt = new Vector2Int(int.MinValue, int.MinValue);
    float miniRedraw;
    RectTransform miniMarks;
    readonly List<Image> miniMarkPool = new List<Image>();
    List<WorldGen.Landmark> landmarks;
    static readonly Color MineColor = new Color(1f, 0.82f, 0.25f), PortalColor = new Color(0.78f, 0.5f, 1f), NpcColor = new Color(1f, 0.32f, 0.36f);

    /// <summary>The map in the top-left corner: the world around the hero (built as you walk), travellers (red),
    /// the Old Mine (gold) and the Hidden Portal (purple), pinned to the edge when they are far away, and the (x, y) tile.</summary>
    void BuildMiniMap()
    {
        float mw = MiniW * MiniScale, mh = MiniH * MiniScale;
        var box = UIFactory.CreatePanel(root, "MiniMap", new Color(0.05f, 0.06f, 0.1f, 0.88f), true);
        UIFactory.TopLeft(box.rectTransform, 24, 108, mw + 16, mh + 50);
        UIFactory.AddOutline(box, new Color(1f, 0.83f, 0.35f, 0.55f), 2f);
        miniTex = new Texture2D(MiniW, MiniH, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        miniPix = new Color32[MiniW * MiniH];
        var mapGo = new GameObject("Map", typeof(RectTransform));
        mapGo.transform.SetParent(box.transform, false);
        var raw = mapGo.AddComponent<RawImage>();
        raw.texture = miniTex;
        raw.raycastTarget = false;
        miniMap = (RectTransform)mapGo.transform;
        UIFactory.TopLeft(miniMap, 8, 8, mw, mh);
        mapGo.AddComponent<RectMask2D>();
        miniMarks = UIFactory.CreateRect("Marks", miniMap);
        UIFactory.Stretch(miniMarks);
        var view = UIFactory.CreateImage(miniMap, "View", new Color(1f, 1f, 1f, 0.10f));
        UIFactory.AddOutline(view, new Color(1f, 1f, 1f, 0.75f), 1.5f);
        miniView = view.rectTransform;
        miniView.anchorMin = miniView.anchorMax = Vector2.zero;
        miniView.pivot = new Vector2(0.5f, 0.5f);
        var dot = UIFactory.CreateImage(miniMap, "Hero", new Color(0.3f, 0.85f, 1f), UIFactory.Theme != null ? UIFactory.Theme.circle : null);
        UIFactory.AddOutline(dot, Color.white, 1.5f);
        miniDot = dot.rectTransform;
        miniDot.anchorMin = miniDot.anchorMax = Vector2.zero;
        miniDot.pivot = new Vector2(0.5f, 0.5f);
        miniDot.sizeDelta = new Vector2(12f, 12f);
        miniCoords = UIFactory.CreateText(box.transform, "Coords", "", 22, UIFactory.TextMain, TextAnchor.MiddleLeft, FontStyle.Bold);
        UIFactory.TopLeft(miniCoords.rectTransform, 12, mh + 12, mw - 8, 34);
        miniCoords.horizontalOverflow = HorizontalWrapMode.Overflow;
        landmarks = WorldGen.Landmarks(streamer.Seed);
        TooltipTrigger.Add(box, "<b>Map</b>\nThe blue dot is you, the white box is what you see. Red dots are travellers you can challenge. " +
            "<color=#FFD140>Gold</color> = the Old Mine (bosses), <color=#C680FF>purple</color> = the Hidden Portal: when they are far away they wait at the edge of the map, pointing the way.\n" +
            "(x, y) = your tile: x grows to the east, y to the north, (0, 0) is the south-west corner of the town.");
    }

    Image MiniMark(int i)
    {
        while (miniMarkPool.Count <= i)
        {
            var img = UIFactory.CreateImage(miniMarks, "Mark", Color.white);
            img.raycastTarget = false;
            UIFactory.AddOutline(img, new Color(0.05f, 0.05f, 0.08f, 0.9f), 1.5f);
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            rt.pivot = new Vector2(0.5f, 0.5f);
            miniMarkPool.Add(img);
        }
        var m = miniMarkPool[i];
        if (!m.gameObject.activeSelf) m.gameObject.SetActive(true);
        return m;
    }

    void UpdateMiniMap()
    {
        if (miniMap == null || player == null || streamer == null) return;
        Vector2 feet = player.Feet;
        var at = new Vector2Int(Mathf.FloorToInt(feet.x), Mathf.FloorToInt(feet.y));
        miniRedraw -= Time.unscaledDeltaTime;
        if (at != miniAt || miniRedraw <= 0f) // new tile, or new chunks may have been built
        {
            miniAt = at;
            miniRedraw = 0.5f;
            int x0 = at.x - MiniW / 2, y0 = at.y - MiniH / 2;
            for (int r = 0; r < MiniH; r++)
                for (int c = 0; c < MiniW; c++)
                    miniPix[r * MiniW + c] = streamer.TileColor(x0 + c, y0 + r);
            miniTex.SetPixels32(miniPix);
            miniTex.Apply(false);
        }
        Vector2 origin = new Vector2(miniAt.x - MiniW / 2, miniAt.y - MiniH / 2);
        Vector2 size = new Vector2(MiniW * MiniScale, MiniH * MiniScale);
        miniDot.anchoredPosition = (feet - origin) * MiniScale;
        float pulse = 12f + 3f * Mathf.Sin(Time.unscaledTime * 6f);
        miniDot.sizeDelta = new Vector2(pulse, pulse);
        if (cam != null)
        {
            float halfH = cam.orthographicSize, halfW = halfH * cam.aspect;
            miniView.anchoredPosition = ((Vector2)cam.transform.position - origin) * MiniScale;
            miniView.sizeDelta = new Vector2(halfW * 2f, halfH * 2f) * MiniScale;
        }

        int used = 0;
        foreach (var s in streamer.Spots())
        {
            if (s.npc == null) continue;
            Vector2 p = (new Vector2(s.obj.x, s.obj.y) - origin) * MiniScale;
            if (p.x < 0f || p.y < 0f || p.x > size.x || p.y > size.y) continue;
            var m = MiniMark(used++);
            m.sprite = UIFactory.Theme != null ? UIFactory.Theme.circle : null;
            m.color = NpcColor;
            m.rectTransform.localEulerAngles = Vector3.zero;
            m.rectTransform.sizeDelta = new Vector2(8f, 8f);
            m.rectTransform.anchoredPosition = p;
        }
        if (landmarks != null)
            foreach (var lm in landmarks)
            {
                Vector2 p = (lm.door - origin) * MiniScale;
                Vector2 c = new Vector2(Mathf.Clamp(p.x, 7f, size.x - 7f), Mathf.Clamp(p.y, 7f, size.y - 7f));
                bool edge = c != p;
                var m = MiniMark(used++);
                m.sprite = null;
                Color col = lm.action == "boss" ? MineColor : PortalColor;
                m.color = edge ? new Color(col.r, col.g, col.b, 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 3f))) : col;
                float sz = edge ? 9f : 12f;
                m.rectTransform.sizeDelta = new Vector2(sz, sz);
                m.rectTransform.anchoredPosition = c;
                m.rectTransform.localEulerAngles = new Vector3(0f, 0f, 45f);
            }
        for (int i = used; i < miniMarkPool.Count; i++)
            if (miniMarkPool[i].gameObject.activeSelf) miniMarkPool[i].gameObject.SetActive(false);
        miniCoords.text = $"<color=#FFD54F>(x, y)</color>  ({at.x}, {at.y})";
    }

    // ------------------------------------------------------------------ teleport (from the button screen)

    /// <summary>The hero appears at a building in a burst of light, then goes in.</summary>
    IEnumerator TeleportIn(Spot s)
    {
        player.Frozen = true;
        var psr = player.GetComponent<SpriteRenderer>();
        Vector3 at = player.transform.position;
        if (psr != null) psr.color = new Color(1f, 1f, 1f, 0f);
        yield return new WaitForSecondsRealtime(0.35f); // the screen fades in
        Vector3 screen = cam != null ? cam.WorldToScreenPoint(at + new Vector3(0f, 1f, 0f)) : Vector3.zero;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(root, screen, null, out Vector2 local);
        var light = new Color(0.55f, 0.85f, 1f);
        UIFx.GlowFlash(root, local, UIFactory.WithAlpha(light, 0.85f), 520f, 0.6f);
        UIFx.Ring(root, local, UIFactory.WithAlpha(Color.white, 0.9f), 40f, 360f, 0.45f);
        UIFx.Sparks(root, local, light, 18, 520f);
        SfxSynth.Play("sparkle", 0.8f);
        SfxSynth.Play("charge_up", 0.5f, 1.3f);
        const float time = 0.45f;
        for (float t = 0f; t < time; t += Time.unscaledDeltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / time);
            player.transform.position = at;
            player.transform.localScale = new Vector3(Mathf.Lerp(0.15f, 1f, k), Mathf.Lerp(2.6f, 1f, k), 1f);
            if (psr != null) psr.color = new Color(Mathf.Lerp(0.6f, 1f, k), Mathf.Lerp(0.9f, 1f, k), 1f, k);
            yield return null;
        }
        player.transform.localScale = Vector3.one;
        if (psr != null) psr.color = Color.white;
        player.Frozen = false;
        player.FaceToward(s.hasArea ? s.area.center : s.door);
        yield return new WaitForSecondsRealtime(0.3f);
        if (!leaving && !IsModal()) Activate(s);
    }

    // ------------------------------------------------------------------ portal

    /// <summary>The hero is pulled into the crystal: it spins faster, the knight shrinks into it, a flash, then the Hidden Location.</summary>
    IEnumerator EnterPortal(Spot s)
    {
        if (leaving) yield break;
        if (!Application.CanStreamedLevelBeLoaded(SceneNames.HiddenLocation)) { Leave(SceneNames.HiddenLocation, s); yield break; }
        leaving = true;
        player.Stop();
        player.Locked = true;
        player.Frozen = true;
        var anim = s.sr.GetComponent<TownSpriteAnim>();
        var psr = player.GetComponent<SpriteRenderer>();
        Vector3 from = player.transform.position;
        Vector3 core = s.sr.bounds.center;
        Vector3 crystalScale = s.sr.transform.localScale;
        SfxSynth.Play("charge_up", 0.9f);
        var flash = UIFactory.CreateImage(root, "PortalFlash", new Color(0.85f, 0.75f, 1f, 0f));
        UIFactory.Stretch(flash.rectTransform);
        const float time = 1.1f;
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            float k = t / time;
            if (anim != null) anim.speed = 1f + k * 5f;
            s.sr.transform.localScale = crystalScale * (1f + 0.15f * Mathf.Sin(k * Mathf.PI * 6f) * k);
            float pull = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((k - 0.15f) / 0.85f));
            player.transform.position = Vector3.Lerp(from, core - new Vector3(0f, 0.6f, 0f), pull);
            player.transform.localScale = Vector3.one * Mathf.Lerp(1f, 0.05f, pull);
            if (psr != null) { psr.color = new Color(1f, 1f, 1f, 1f - pull * 0.7f); psr.sortingOrder = s.sr.sortingOrder + 1; }
            flash.color = new Color(0.85f, 0.75f, 1f, Mathf.Clamp01((k - 0.6f) / 0.4f) * 0.9f);
            yield return null;
        }
        SfxSynth.Play("sparkle", 0.8f);
        GameSession.TownSpawn = s.obj.id;
        GameSession.LoadScene(SceneNames.HiddenLocation);
    }

    /// <summary>Coming back from the Hidden Location: the knight pops out of the crystal.</summary>
    IEnumerator PortalArrive(Spot s)
    {
        player.Frozen = true;
        var psr = player.GetComponent<SpriteRenderer>();
        Vector3 to = player.transform.position;
        Vector3 core = s.sr.bounds.center - new Vector3(0f, 0.6f, 0f);
        var anim = s.sr.GetComponent<TownSpriteAnim>();
        yield return null;
        SfxSynth.Play("sparkle", 0.6f);
        const float time = 0.6f;
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / time);
            if (anim != null) anim.speed = 4f - 3f * k;
            player.transform.position = Vector3.Lerp(core, to, k);
            player.transform.localScale = Vector3.one * Mathf.Lerp(0.05f, 1f, k);
            if (psr != null) psr.color = new Color(1f, 1f, 1f, Mathf.Lerp(0.3f, 1f, k));
            yield return null;
        }
        if (anim != null) anim.speed = 1f;
        player.transform.localScale = Vector3.one;
        if (psr != null) psr.color = Color.white;
        player.Frozen = false;
    }

    void Talk()
    {
        string[] lines =
        {
            "Welcome, knight! Walk up to a door and press E, or just click a building: you'll walk there by yourself.",
            "The Spire, the tall clock tower in the north, holds 100 floors, one LOC on each. Beat the last floor of a LOC to open the next one.",
            "Your house holds the button screen: every building as a button that teleports you there. The chest beside it opens your card collection.",
            "The Storage keeps the settings: sound, graphics and moving your save to another PC.",
            "The Adventurers' Guild keeps your hero's name and picture. Every card you own is that hero.",
            $"A fight costs {GameRules.StaminaCost} stamina. It comes back by itself, +{PlayerProfile.StaminaPerTick} every 5 minutes, and a new LOC refills it.",
            "Visit the farm often: it stops producing when its storage is full.",
            $"The Old Mine, where the bosses wait, is far to the east along the road; it opens for a hero with {PlayerProfile.BossUnlockGodCards} God card. The crystal portal stands far to the north and wakes up for {GameRules.HiddenUnlockCards} Mythic cards.",
            "Out past the town the world never ends. Travellers wait on every hill: the farther you go, the stronger they are. Beat one and they leave for good.",
            "The Merchant sells Fusion, Element and Talent Orbs. The Fortune Teller has the card packs, and the Wizard sells permanent buffs.",
            "The Toy Maker runs the minigames. Lost? The school next to me has a tour of every building and the whole tutorial book.",
        };
        Toast($"<color=#CDB3F5><b>GUIDE:</b></color> {lines[sageLine % lines.Length]}", 6f);
        sageLine++;
        SfxSynth.Play("click", 0.4f);
        player.Face(1);
    }

    void RefreshBadges()
    {
        toursLeftCache = -1;
        foreach (var s in spots)
            if (s.badge != null) s.badge.text = BadgeFor(s);
    }

    int toursLeftCache = -1;

    string BadgeFor(Spot s)
    {
        switch (s.action)
        {
            case "tower": return $"LOC {PlayerProfile.HighestUnlockedLocation}";
            case "farm": return PlayerProfile.FarmFull ? "<color=#FF8A80>FULL!</color>" : $"{Mathf.FloorToInt(PlayerProfile.FarmFill * 100f)}%";
            case "minigames":
                int left = PlayerProfile.MinigameCooldownLeft;
                return left <= 0 ? "<color=#7CFC6A>READY</color>" : $"<color=#C9C3D8>{PlayerProfile.CooldownText(left)}</color>";
            case "boss": return PlayerProfile.BossUnlocked ? "" : $"<color=#FF9E9E>{PlayerProfile.GodCards}/{PlayerProfile.BossUnlockGodCards} GOD</color>";
            case "hidden": return PlayerProfile.HiddenUnlocked ? "" : $"<color=#C9A2FF>{PlayerProfile.HighRarityCards}/{GameRules.HiddenUnlockCards} MYTHIC+</color>";
            case "tutorial":
                if (toursLeftCache < 0) toursLeftCache = TutorialContent.All.Count(t => !PlayerProfile.IsTutorialDone(t.id));
                return toursLeftCache > 0 ? $"{toursLeftCache} NEW" : "";
            case "npc":
                if (s.npc == null) return "";
                int you = PlayerProfile.HighestUnlockedLocation;
                string col = s.npc.power <= you - 10 ? "#7CFC6A" : s.npc.power <= you ? "#FFD54F" : s.npc.power <= you + 10 ? "#FFB23D" : "#FF6B6B";
                return $"<color={col}>LOC {s.npc.power}{(s.npc.team ? "  3v3" : "")}</color>";
        }
        return "";
    }
}
