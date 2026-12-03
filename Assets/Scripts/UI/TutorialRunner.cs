using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Guided tours: on the real screen, dims everything but one object (found by name), frames it and explains it in a box
/// (BACK / NEXT / SKIP TOUR). Also offers a screen's tour the first time the player opens it, and gives the one-time
/// reward when a tour is finished. Lives on its own overlay canvas that survives scene loads.
/// </summary>
public class TutorialRunner : MonoBehaviour
{
    static TutorialRunner instance;
    static string pendingTour;
    static bool pendingPreview;
    /// <summary>The battle tour was asked for in the menu: it starts in the next battle (fights cost stamina).</summary>
    public static bool BattleTourQueued;
    public static bool IsRunning => instance != null && instance.def != null;

    /// <summary>
    /// True while a battle must wait: a tour is running on the battle screen, the battle tour is about to start,
    /// or the first-battle tour offer is up (or about to appear). Battle playback checks this between events.
    /// </summary>
    public static bool HoldBattle
    {
        get
        {
            string scene = SceneManager.GetActiveScene().name;
            if (scene != SceneNames.Battle && scene != SceneNames.TeamBattle) return false;
            if (IsRunning) return true;
            if (instance == null) return false;
            if (instance.offerDef != null && instance.offerBox != null && instance.offerBox.activeSelf) return true;
            if (scene == SceneNames.Battle && (BattleTourQueued || pendingTour == "battle" || instance.awaitOffer)) return true;
            return false;
        }
    }
    bool awaitOffer; // the first-battle offer will appear in a moment

    /// <summary>World objects as tour targets ("world:id" in a step): the town gives their screen rectangle
    /// (pixels) and pans its camera to them.</summary>
    public static System.Func<string, Rect?> WorldRect;
    public static System.Action<string> WorldFocus;
    static bool IsWorld(string target) => target != null && target.StartsWith("world:");

    const float PanelWidth = 640f;
    RectTransform root;
    readonly Image[] dims = new Image[4];
    readonly Image[] frameBars = new Image[4];
    Image holeBlocker;
    RectTransform panel;
    Image panelImage, panelStripe;
    Text titleText, bodyText, counterText;
    Button backButton, nextButton, skipButton;
    GameObject offerBox, donePanel;
    Text offerText, doneText;
    TutorialDef offerDef;

    TutorialDef def;
    int index;
    RectTransform target;
    float findUntil;
    Button hookedButton;
    bool preview;
    bool pausedTime;
    float savedTimeScale = 1f;

    // ------------------------------------------------------------------ start up

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        SceneManager.sceneLoaded += (s, m) => OnSceneLoaded(s.name);
        OnSceneLoaded(SceneManager.GetActiveScene().name);
    }

    static TutorialRunner Instance
    {
        get
        {
            if (instance == null)
            {
                var go = new GameObject("Tutorial Overlay", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                DontDestroyOnLoad(go);
                var canvas = go.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 500;
                var scaler = go.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920, 1080);
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                scaler.matchWidthOrHeight = 0.5f;
                go.AddComponent<AdaptiveCanvasScaler>();
                instance = go.AddComponent<TutorialRunner>();
                instance.root = (RectTransform)go.transform;
                instance.BuildUI();
            }
            return instance;
        }
    }

    static void OnSceneLoaded(string scene)
    {
        var r = Instance;
        if (r.def != null) r.End(false, true); // a tour belongs to the screen it started on
        r.HideOffer();
        if (r.donePanel != null) r.donePanel.SetActive(false);
        r.StopAllCoroutines();
        r.awaitOffer = scene == SceneNames.Battle && TutorialConfig.Current.offerOnFirstVisit
                       && !PlayerProfile.WasTutorialOffered("battle") && !PlayerProfile.IsTutorialDone("battle");
        r.StartCoroutine(r.AfterLoad(scene));
    }

    IEnumerator AfterLoad(string scene)
    {
        try
        {
            yield return new WaitForSecondsRealtime(0.75f); // the scene builds its UI and slides its panels in
            yield return AfterLoadSteps(scene);
        }
        finally { awaitOffer = false; }
    }

    IEnumerator AfterLoadSteps(string scene)
    {
        if (SceneManager.GetActiveScene().name != scene || def != null) yield break;
        if ((scene == SceneNames.MainMenu || scene == SceneNames.Town) && !PlayerProfile.HasCharacter) yield break; // about to open character creation

        if (!string.IsNullOrEmpty(pendingTour))
        {
            var p = TutorialContent.Find(pendingTour);
            bool asPreview = pendingPreview;
            pendingTour = null;
            pendingPreview = false;
            if (p != null && p.scene == scene) { Begin(p, asPreview); yield break; }
        }
        if (scene == SceneNames.Battle && BattleTourQueued)
        {
            BattleTourQueued = false;
            Begin(TutorialContent.Find("battle"));
            yield break;
        }
        if (!TutorialConfig.Current.offerOnFirstVisit) yield break;
        var d = TutorialContent.ForScene(scene);
        if (d == null || PlayerProfile.WasTutorialOffered(d.id) || PlayerProfile.IsTutorialDone(d.id)) yield break;
        ShowOffer(d, true);
    }

    // ------------------------------------------------------------------ public API

    /// <summary>Starts a tour: right here if its screen is open, else after loading its screen. Returns a message for the player (or null).</summary>
    public static string StartTour(string id)
    {
        var d = TutorialContent.Find(id);
        if (d == null) return "Unknown tutorial";
        if (!d.startFromMenu && SceneManager.GetActiveScene().name != d.scene)
        {
            BattleTourQueued = true;
            return $"The {d.title} tour will start in your next battle.";
        }
        if (SceneManager.GetActiveScene().name == d.scene) Instance.Begin(d);
        else { pendingTour = id; pendingPreview = false; GameSession.LoadScene(d.scene); }
        return null;
    }

    /// <summary>Test Mode: plays a tour without marking it or giving its reward.</summary>
    public static void StartPreview(string id)
    {
        var d = TutorialContent.Find(id);
        if (d == null) return;
        if (!d.startFromMenu || SceneManager.GetActiveScene().name == d.scene) Instance.Begin(d, true);
        else { pendingTour = id; pendingPreview = true; GameSession.LoadScene(d.scene); }
    }

    public static string RewardLabel(string id)
    {
        if (PlayerProfile.IsTutorialDone(id)) return "reward claimed";
        var p = TutorialConfig.Current.RewardFor(id);
        return p != null ? "reward: " + p.Label : "no reward";
    }

    // ------------------------------------------------------------------ tour

    void Begin(TutorialDef d, bool previewOnly = false)
    {
        if (d == null || d.steps.Count == 0) return;
        HideOffer();
        if (donePanel != null) donePanel.SetActive(false);
        def = d;
        preview = previewOnly;
        index = 0;
        var scene = SceneManager.GetActiveScene().name;
        if (!pausedTime && (scene == SceneNames.Battle || scene == SceneNames.TeamBattle))
        {
            savedTimeScale = Time.timeScale;
            Time.timeScale = 0f;
            pausedTime = true;
        }
        SetOverlay(true);
        panelStripe.color = d.color;
        ShowStep();
        SfxSynth.Play("click", 0.5f);
    }

    void ShowStep()
    {
        Unhook();
        var st = def.steps[index];
        WorldFocus?.Invoke(IsWorld(st.target) ? st.target.Substring(6) : null);
        titleText.text = st.title.ToUpperInvariant();
        bodyText.text = st.text;
        counterText.text = $"{def.title.ToUpperInvariant()}   {index + 1} / {def.steps.Count}";
        backButton.interactable = index > 0;
        bool last = index == def.steps.Count - 1;
        UIFactory.ButtonLabel(nextButton).text = last ? "DONE" : "NEXT >";
        target = null;
        findUntil = Time.realtimeSinceStartup + 2f;
        holeBlocker.gameObject.SetActive(!st.click);
        nextButton.gameObject.SetActive(!st.click);
        Layout();
    }

    void Next()
    {
        if (def == null) return;
        if (index >= def.steps.Count - 1) { End(true); return; }
        index++;
        ShowStep();
        SfxSynth.Play("click", 0.4f);
    }

    void Back()
    {
        if (def == null || index == 0) return;
        index--;
        ShowStep();
    }

    void End(bool completed, bool silent = false)
    {
        if (def == null) return;
        var d = def;
        bool wasPreview = preview;
        Unhook();
        def = null;
        preview = false;
        target = null;
        WorldFocus?.Invoke(null);
        SetOverlay(false);
        if (pausedTime) { Time.timeScale = savedTimeScale; pausedTime = false; }
        if (wasPreview || silent) return;
        if (completed)
        {
            var reward = PlayerProfile.CompleteTutorial(d.id);
            string text = $"<size=34><b>{d.title.ToUpperInvariant()}</b></size>\n\n";
            if (reward != null && reward.amount > 0)
            {
                text += $"Reward: <color=#FFD54F><b>{reward.Label}</b></color>";
                if (reward.type == PrizeType.Pack && PlayerProfile.LastPackItems.Count > 0)
                    text += $"\n<size=20><color=#C9CEDA>Inside: {PlayerProfile.DescribePackItems(PlayerProfile.LastPackItems)}</color></size>";
                UIFx.BurstAtPointer(UIFactory.Gold, 1f);
                SfxSynth.Play("win", 0.7f);
            }
            else
            {
                text += "<color=#9AA4B5>Tour finished (its reward was already claimed).</color>";
                SfxSynth.Play("buff", 0.5f);
            }
            text += "\n\n<size=20><color=#9AA4B5>Read everything again any time: main menu > TUTORIAL.</color></size>";
            doneText.text = text;
            donePanel.SetActive(true);
            donePanel.transform.SetAsLastSibling();
        }
        else PlayerProfile.MarkTutorialOffered(d.id);
    }

    void Unhook()
    {
        if (hookedButton != null) hookedButton.onClick.RemoveListener(OnTargetClicked);
        hookedButton = null;
    }

    void OnTargetClicked()
    {
        Unhook();
        StartCoroutine(NextSoon());
    }

    IEnumerator NextSoon()
    {
        yield return new WaitForSecondsRealtime(0.35f); // the opened panel builds itself
        Next();
    }

    // ------------------------------------------------------------------ per frame

    void Update()
    {
        if (def == null) return;
        var kb = Keyboard.current;
        if (kb != null)
        {
            if (kb.escapeKey.wasPressedThisFrame) { End(false); return; }
            if ((kb.enterKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame) && nextButton.gameObject.activeSelf) Next();
            else if (kb.leftArrowKey.wasPressedThisFrame) Back();
        }
        var st = def.steps[index];
        if (target != null && !target.gameObject.activeInHierarchy) target = null;
        if (target == null && !string.IsNullOrEmpty(st.target) && !IsWorld(st.target) && Time.realtimeSinceStartup < findUntil)
        {
            target = Resolve(st.target);
            if (target != null && st.click)
            {
                hookedButton = target.GetComponent<Button>();
                if (hookedButton != null) hookedButton.onClick.AddListener(OnTargetClicked);
                else { holeBlocker.gameObject.SetActive(true); nextButton.gameObject.SetActive(true); }
            }
        }
        if (target == null && st.click && Time.realtimeSinceStartup >= findUntil && !nextButton.gameObject.activeSelf)
            nextButton.gameObject.SetActive(true); // the object isn't there: let the player go on
        Layout();
        float a = 0.65f + 0.35f * Mathf.Sin(Time.unscaledTime * 5f);
        foreach (var b in frameBars) b.color = new Color(1f, 0.84f, 0.31f, a);
    }

    /// <summary>Finds an active UI object by name; "A/B" = a B somewhere inside an A. The overlay itself is skipped.</summary>
    static RectTransform Resolve(string path)
    {
        var parts = path.Split('/');
        string last = parts[parts.Length - 1];
        RectTransform best = null;
        float bestArea = -1f;
        foreach (var rt in Object.FindObjectsByType<RectTransform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (rt.name != last || !rt.gameObject.activeInHierarchy) continue;
            if (instance != null && rt.IsChildOf(instance.root)) continue;
            int want = parts.Length - 2;
            for (var p = rt.parent; p != null && want >= 0; p = p.parent)
                if (p.name == parts[want]) want--;
            if (want >= 0) continue;
            var size = rt.rect.size;
            float area = Mathf.Abs(size.x * size.y * rt.lossyScale.x * rt.lossyScale.y);
            if (area > bestArea) { best = rt; bestArea = area; }
        }
        return best;
    }

    /// <summary>The target's corners in the overlay's local space (centre origin).</summary>
    bool TargetRect(out Rect r)
    {
        r = default;
        if (def != null && index < def.steps.Count && IsWorld(def.steps[index].target))
        {
            var px = WorldRect?.Invoke(def.steps[index].target.Substring(6));
            if (px == null) return false;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(root, px.Value.min, null, out Vector2 a);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(root, px.Value.max, null, out Vector2 b);
            r = Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
            return r.width > 2f && r.height > 2f;
        }
        if (target == null) return false;
        var corners = new Vector3[4];
        target.GetWorldCorners(corners);
        var canvas = target.GetComponentInParent<Canvas>();
        Camera cam = canvas != null && canvas.rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.rootCanvas.worldCamera : null;
        Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = new Vector2(float.MinValue, float.MinValue);
        foreach (var c in corners)
        {
            Vector2 screen = RectTransformUtility.WorldToScreenPoint(cam, c);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(root, screen, null, out Vector2 local);
            min = Vector2.Min(min, local);
            max = Vector2.Max(max, local);
        }
        r = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        return r.width > 2f && r.height > 2f;
    }

    void Layout()
    {
        if (def == null) return;
        var size = root.rect.size;
        float W = size.x, H = size.y;
        bool has = TargetRect(out Rect hole);
        if (has)
        {
            const float pad = 10f;
            hole = Rect.MinMaxRect(Mathf.Max(-W / 2, hole.xMin - pad), Mathf.Max(-H / 2, hole.yMin - pad), Mathf.Min(W / 2, hole.xMax + pad), Mathf.Min(H / 2, hole.yMax + pad));
        }
        else hole = new Rect(0, 0, 0, 0);

        // four dims around the hole (one covers everything when there is no target)
        Place(dims[0], new Rect(-W / 2, hole.yMax, W, H / 2 - hole.yMax));           // top
        Place(dims[1], new Rect(-W / 2, -H / 2, W, hole.yMin + H / 2));              // bottom
        Place(dims[2], new Rect(-W / 2, hole.yMin, hole.xMin + W / 2, hole.height)); // left
        Place(dims[3], new Rect(hole.xMax, hole.yMin, W / 2 - hole.xMax, hole.height)); // right
        Place(holeBlocker, hole);
        foreach (var b in frameBars) b.gameObject.SetActive(has);
        if (has)
        {
            const float t = 4f;
            Place(frameBars[0], new Rect(hole.xMin - t, hole.yMax, hole.width + 2 * t, t));
            Place(frameBars[1], new Rect(hole.xMin - t, hole.yMin - t, hole.width + 2 * t, t));
            Place(frameBars[2], new Rect(hole.xMin - t, hole.yMin, t, hole.height));
            Place(frameBars[3], new Rect(hole.xMax, hole.yMin, t, hole.height));
        }

        // the explanation box: below, above, right or left of the hole, else centred
        float w = has ? PanelWidth : PanelWidth + 160f;
        bodyText.rectTransform.sizeDelta = new Vector2(w - 48f, bodyText.rectTransform.sizeDelta.y);
        float textH = Mathf.Min(460f, bodyText.preferredHeight + 6f);
        float h = 172f + textH; // header 92 + text + gap + buttons
        panel.sizeDelta = new Vector2(w, h);
        bodyText.rectTransform.sizeDelta = new Vector2(w - 48f, textH);
        Vector2 pos = Vector2.zero;
        const float m = 22f, edge = 12f;
        if (has)
        {
            float cx = Mathf.Clamp(hole.center.x, -W / 2 + w / 2 + edge, W / 2 - w / 2 - edge);
            float cy = Mathf.Clamp(hole.center.y, -H / 2 + h / 2 + edge, H / 2 - h / 2 - edge);
            if (hole.yMin - m - h > -H / 2 + edge) pos = new Vector2(cx, hole.yMin - m - h / 2);
            else if (hole.yMax + m + h < H / 2 - edge) pos = new Vector2(cx, hole.yMax + m + h / 2);
            else if (hole.xMax + m + w < W / 2 - edge) pos = new Vector2(hole.xMax + m + w / 2, cy);
            else if (hole.xMin - m - w > -W / 2 + edge) pos = new Vector2(hole.xMin - m - w / 2, cy);
            else pos = new Vector2(W / 2 - w / 2 - edge, -H / 2 + h / 2 + edge);
        }
        panel.anchoredPosition = pos;
    }

    static void Place(Graphic g, Rect r)
    {
        var rt = g.rectTransform;
        rt.anchoredPosition = r.center;
        rt.sizeDelta = new Vector2(Mathf.Max(0f, r.width), Mathf.Max(0f, r.height));
    }

    // ------------------------------------------------------------------ offers

    void ShowOffer(TutorialDef d, bool markOffered)
    {
        offerDef = d;
        if (markOffered) PlayerProfile.MarkTutorialOffered(d.id); // kept with the next save
        offerText.text = $"<b>NEW HERE?</b>  Take the <color=#FFD54F>{d.title}</color> tour.\n<size=18><color=#9AA4B5>{d.summary}  ({RewardLabel(d.id)})</color></size>";
        offerBox.SetActive(true);
        offerBox.transform.SetAsLastSibling();
        UIFx.PopIn((RectTransform)offerBox.transform, 0f, 0.25f);
    }

    void HideOffer()
    {
        if (offerBox != null) offerBox.SetActive(false);
        offerDef = null;
    }

    // ------------------------------------------------------------------ dev bridge (renders without touching the save)

    void DevPreview(string arg)
    {
        var parts = (arg ?? "").Split(':');
        var d = TutorialContent.Find(parts[0]);
        if (d == null) return;
        if (def == null || def != d) Begin(d, true);
        preview = true;
        if (parts.Length > 1 && int.TryParse(parts[1], out int i)) { index = Mathf.Clamp(i, 0, d.steps.Count - 1); ShowStep(); }
    }

    void DevOffer(string id) { var d = TutorialContent.Find(id); if (d != null) ShowOffer(d, false); }
    void DevEnd() => End(false, true);

    // ------------------------------------------------------------------ UI

    void BuildUI()
    {
        for (int i = 0; i < 4; i++)
        {
            dims[i] = UIFactory.CreateImage(root, "Dim" + i, new Color(0.02f, 0.01f, 0.06f, 0.74f), null, false, true);
            dims[i].rectTransform.anchorMin = dims[i].rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        }
        holeBlocker = UIFactory.CreateImage(root, "HoleBlocker", new Color(0, 0, 0, 0), null, false, true);
        holeBlocker.rectTransform.anchorMin = holeBlocker.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        for (int i = 0; i < 4; i++)
        {
            frameBars[i] = UIFactory.CreateImage(root, "Frame" + i, UIFactory.Gold, null, false, false);
            frameBars[i].rectTransform.anchorMin = frameBars[i].rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        }

        panelImage = UIFactory.CreatePanel(root, "TourPanel", new Color(0.07f, 0.06f, 0.14f, 0.98f), true);
        panel = panelImage.rectTransform;
        panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0.5f, 0.5f);
        UIFactory.AddOutline(panelImage, UIFactory.WithAlpha(UIFactory.Gold, 0.8f), 2f);
        panelStripe = UIFactory.CreateImage(panel, "Stripe", UIFactory.Accent);
        panelStripe.rectTransform.anchorMin = new Vector2(0f, 1f); panelStripe.rectTransform.anchorMax = new Vector2(1f, 1f);
        panelStripe.rectTransform.pivot = new Vector2(0.5f, 1f);
        panelStripe.rectTransform.sizeDelta = new Vector2(0f, 6f);
        panelStripe.rectTransform.anchoredPosition = Vector2.zero;
        counterText = UIFactory.CreateText(panel, "Counter", "", 16, UIFactory.TextDim, TextAnchor.MiddleLeft, FontStyle.Bold);
        TopAnchored(counterText.rectTransform, 24, 14, 440, 24);
        skipButton = UIFactory.CreateButton(panel, "SkipTour", "SKIP TOUR", new Color(0.35f, 0.3f, 0.45f), 16);
        var sk = (RectTransform)skipButton.transform;
        sk.anchorMin = sk.anchorMax = sk.pivot = new Vector2(1f, 1f);
        sk.anchoredPosition = new Vector2(-16, -12);
        sk.sizeDelta = new Vector2(130, 34);
        skipButton.onClick.AddListener(() => End(false));
        titleText = UIFactory.CreateText(panel, "Title", "", 28, UIFactory.Gold, TextAnchor.MiddleLeft, FontStyle.Bold);
        TopAnchored(titleText.rectTransform, 24, 46, PanelWidth - 48, 40);
        bodyText = UIFactory.CreateText(panel, "Body", "", 21, UIFactory.TextMain, TextAnchor.UpperLeft);
        bodyText.horizontalOverflow = HorizontalWrapMode.Wrap;
        bodyText.verticalOverflow = VerticalWrapMode.Overflow;
        TopAnchored(bodyText.rectTransform, 24, 92, PanelWidth - 48, 100);
        backButton = UIFactory.CreateButton(panel, "TourBack", "< BACK", UIFactory.PanelLight, 20);
        BottomAnchored((RectTransform)backButton.transform, 24, 16, 150, 46, false);
        backButton.onClick.AddListener(Back);
        nextButton = UIFactory.CreateButton(panel, "TourNext", "NEXT >", new Color(1f, 0.35f, 0.62f), 22);
        BottomAnchored((RectTransform)nextButton.transform, 24, 16, 190, 46, true);
        nextButton.onClick.AddListener(Next);

        // first-visit offer
        var ob = UIFactory.CreatePanel(root, "TourOffer", new Color(0.07f, 0.06f, 0.14f, 0.97f), true);
        offerBox = ob.gameObject;
        var ort = ob.rectTransform;
        ort.anchorMin = ort.anchorMax = ort.pivot = new Vector2(0.5f, 1f);
        ort.anchoredPosition = new Vector2(0, -120);
        ort.sizeDelta = new Vector2(980, 120);
        UIFactory.AddOutline(ob, UIFactory.WithAlpha(UIFactory.Gold, 0.8f), 2f);
        offerText = UIFactory.CreateText(ort, "Text", "", 22, UIFactory.TextMain, TextAnchor.MiddleLeft);
        offerText.horizontalOverflow = HorizontalWrapMode.Wrap;
        UIFactory.Stretch(offerText.rectTransform, 24, 10, 330, 10);
        var start = UIFactory.CreateButton(ort, "StartTour", "START TOUR", new Color(1f, 0.35f, 0.62f), 20);
        var srt = (RectTransform)start.transform;
        srt.anchorMin = srt.anchorMax = srt.pivot = new Vector2(1f, 0.5f);
        srt.anchoredPosition = new Vector2(-150, 0); srt.sizeDelta = new Vector2(170, 56);
        start.onClick.AddListener(() => { var d = offerDef; HideOffer(); if (d != null) Begin(d); });
        var later = UIFactory.CreateButton(ort, "NotNow", "NOT NOW", UIFactory.PanelLight, 18);
        var lrt = (RectTransform)later.transform;
        lrt.anchorMin = lrt.anchorMax = lrt.pivot = new Vector2(1f, 0.5f);
        lrt.anchoredPosition = new Vector2(-16, 0); lrt.sizeDelta = new Vector2(124, 56);
        later.onClick.AddListener(HideOffer);
        offerBox.SetActive(false);

        // tour finished
        var dim = UIFactory.CreateImage(root, "TourDone", new Color(0f, 0f, 0f, 0.7f), null, false, true);
        UIFactory.Stretch(dim.rectTransform);
        donePanel = dim.gameObject;
        var dp = UIFactory.CreatePanel(dim.transform, "Panel", new Color(0.07f, 0.06f, 0.14f, 1f), true);
        UIFactory.Place(dp.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(760, 420));
        UIFactory.AddOutline(dp, UIFactory.WithAlpha(UIFactory.Gold, 0.9f), 3f);
        var head = UIFactory.CreateText(dp.transform, "Head", "TOUR COMPLETE!", 40, UIFactory.Gold, TextAnchor.MiddleCenter, FontStyle.Bold);
        UIFactory.TopStrip(head.rectTransform, 22, 56, 20, 20);
        doneText = UIFactory.CreateText(dp.transform, "Text", "", 24, UIFactory.TextMain, TextAnchor.UpperCenter);
        doneText.horizontalOverflow = HorizontalWrapMode.Wrap;
        UIFactory.Stretch(doneText.rectTransform, 40, 90, 40, 100);
        var ok = UIFactory.CreateButton(dp.transform, "Ok", "OK", new Color(0.2f, 0.65f, 0.4f), 26);
        UIFactory.Place((RectTransform)ok.transform, new Vector2(0.5f, 0f), new Vector2(0, 26), new Vector2(240, 62));
        ok.onClick.AddListener(() => donePanel.SetActive(false));
        donePanel.SetActive(false);

        SetOverlay(false);
    }

    void SetOverlay(bool on)
    {
        foreach (var d in dims) d.gameObject.SetActive(on);
        foreach (var b in frameBars) b.gameObject.SetActive(on);
        holeBlocker.gameObject.SetActive(on);
        panel.gameObject.SetActive(on);
        if (on) panel.SetAsLastSibling();
    }

    static void TopAnchored(RectTransform rt, float x, float y, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x, -y);
        rt.sizeDelta = new Vector2(w, h);
    }

    static void BottomAnchored(RectTransform rt, float x, float y, float w, float h, bool right)
    {
        var a = new Vector2(right ? 1f : 0f, 0f);
        rt.anchorMin = rt.anchorMax = rt.pivot = a;
        rt.anchoredPosition = new Vector2(right ? -x : x, y);
        rt.sizeDelta = new Vector2(w, h);
    }
}
