using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// TERMS &amp; INFO (Dec 2026): Terms of Service, Rules, Privacy, Credits and Contact on its own overlay canvas.
/// Opened from SETTINGS and the button screen. On the first launch (and after <see cref="Legal.Version"/> changes)
/// it opens as a gate over whatever scene starts: I AGREE to play, QUIT to leave; the game is paused meanwhile.
/// </summary>
public class TermsPanel : MonoBehaviour
{
    static TermsPanel current;

    bool gate;
    float timeScaleBefore = 1f;
    RectTransform content;
    ScrollRect scroll;
    readonly List<Button> tabs = new List<Button>();
    int tab = -1;

    public static bool IsOpen => current != null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void GateOnLaunch()
    {
        if (!Legal.Accepted) Show(true);
    }

    /// <summary>Opens the panel (gate = must agree before playing).</summary>
    public static TermsPanel Show(bool asGate = false)
    {
        if (current != null) { if (asGate) current.MakeGate(); current.Select(0); return current; }
        var go = new GameObject("Terms Overlay", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        DontDestroyOnLoad(go);
        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 900; // above the tutorial overlay (500) and every screen
        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        go.AddComponent<AdaptiveCanvasScaler>();
        current = go.AddComponent<TermsPanel>();
        current.gate = asGate;
        current.Build();
        if (asGate) current.Pause();
        current.Select(0);
        return current;
    }

    void MakeGate()
    {
        if (gate) return;
        Destroy(gameObject);
        current = null;
        Show(true);
    }

    void Pause()
    {
        timeScaleBefore = Time.timeScale > 0f ? Time.timeScale : 1f;
        Time.timeScale = 0f; // the town / a battle waits behind the gate
    }

    void Build()
    {
        var root = (RectTransform)transform;
        var dim = UIFactory.CreateImage(root, "Dim", new Color(0f, 0f, 0f, gate ? 0.92f : 0.82f), null, false, true);
        UIFactory.Stretch(dim.rectTransform);
        // Escape: closes the reader; does nothing on the gate (and stops the screen below from reacting)
        dim.gameObject.AddComponent<PromptKeys>().onEscape = gate ? (System.Action)(() => { }) : Close;

        var panel = UIFactory.CreatePanel(dim.transform, "Panel", new Color(0.07f, 0.08f, 0.15f, 1f), true);
        UIFactory.Place(panel.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1500, 960));
        UIFactory.AddOutline(panel, UIFactory.WithAlpha(UIFactory.Accent, 0.8f), 3f);
        var pt = panel.transform;

        var title = UIFactory.CreateText(pt, "Title", gate ? "BEFORE YOU PLAY" : "TERMS & INFO", 46, UIFactory.Gold, TextAnchor.MiddleLeft, FontStyle.Bold);
        UIFactory.TopStrip(title.rectTransform, 20, 60, 40, 120);
        UIFactory.AddShadow(title, UIFactory.ShadowColor, 3f);
        var sub = UIFactory.CreateText(pt, "Subtitle",
            "AniGame is a free, unofficial fan game made for learning. It is not affiliated with Anigame, its team or Discord. " +
            "Nothing in it costs money." + (gate ? " Please read the Terms, the Rules and the Privacy notice." : ""),
            19, UIFactory.TextDim, TextAnchor.UpperLeft);
        UIFactory.TopStrip(sub.rectTransform, 82, 52, 40, 40);
        sub.horizontalOverflow = HorizontalWrapMode.Wrap;

        if (!gate)
        {
            var x = UIFactory.CreateButton(pt, "CloseX", "X", new Color(0.75f, 0.2f, 0.3f), 30);
            UIFactory.Place((RectTransform)x.transform, new Vector2(1f, 1f), new Vector2(-28, -28), new Vector2(64, 64));
            x.onClick.AddListener(Close);
        }

        // ---- tabs
        var labels = new List<string>(Legal.Titles) { "CONTACT" };
        float tw = (1500f - 80f - 12f * (labels.Count - 1)) / labels.Count;
        for (int i = 0; i < labels.Count; i++)
        {
            int k = i;
            var b = UIFactory.CreateButton(pt, "Tab" + labels[i].Replace(" ", ""), labels[i], UIFactory.PanelLight, 19);
            UIFactory.TopLeft((RectTransform)b.transform, 40 + i * (tw + 12f), 146, tw, 54);
            b.onClick.AddListener(() => { Select(k); SfxSynth.Play("click", 0.4f); });
            tabs.Add(b);
        }

        // ---- page
        var box = UIFactory.CreatePanel(pt, "PageBox", new Color(0.03f, 0.035f, 0.08f, 1f), true);
        UIFactory.TopLeft(box.rectTransform, 40, 214, 1420, gate ? 590 : 630);
        scroll = UIFactory.CreateScroll(box.transform, "Page", true, out content);
        UIFactory.Stretch((RectTransform)scroll.transform, 10, 10, 10, 10);
        var v = UIFactory.AddVertical(content, 8, 18);
        v.childAlignment = TextAnchor.UpperLeft;

        // ---- bottom
        if (gate)
        {
            var note = UIFactory.CreateText(pt, "AgreeNote",
                "By pressing I AGREE you accept the Terms of Service, the Rules and the Privacy notice. You can read them again any time in SETTINGS > TERMS & INFO.",
                18, UIFactory.TextDim, TextAnchor.MiddleLeft);
            UIFactory.TopLeft(note.rectTransform, 40, 816, 1420, 44);
            note.horizontalOverflow = HorizontalWrapMode.Wrap;
            var agree = UIFactory.CreateButton(pt, "Agree", "I AGREE", new Color(0.2f, 0.6f, 0.35f), 28);
            UIFactory.TopLeft((RectTransform)agree.transform, 1500 - 40 - 360, 870, 360, 70);
            agree.onClick.AddListener(Agree);
            var quit = UIFactory.CreateButton(pt, "Quit", "QUIT", UIFactory.PanelLight, 24);
            UIFactory.TopLeft((RectTransform)quit.transform, 40, 870, 240, 70);
            quit.onClick.AddListener(Quit);
        }
        else
        {
            var close = UIFactory.CreateButton(pt, "Close", "CLOSE", UIFactory.Accent, 24);
            UIFactory.Place((RectTransform)close.transform, new Vector2(0.5f, 0f), new Vector2(0, 40), new Vector2(300, 62));
            close.onClick.AddListener(Close);
            var agreed = UIFactory.CreateText(pt, "Agreed",
                Legal.Accepted ? $"You agreed to the Terms of {Legal.Version} on this PC." : "", 16, UIFactory.TextDim, TextAnchor.MiddleLeft);
            UIFactory.TopLeft(agreed.rectTransform, 40, 880, 520, 40);
        }
    }

    void Select(int index)
    {
        if (index == tab) return;
        tab = index;
        for (int i = 0; i < tabs.Count; i++) tabs[i].image.color = i == tab ? UIFactory.Accent : UIFactory.PanelLight;
        UIFactory.Clear(content);
        if (tab < Legal.Pages.Length) Render(Legal.Text(Legal.Pages[tab]));
        else RenderContact();
        scroll.verticalNormalizedPosition = 1f;
        content.anchoredPosition = Vector2.zero;
    }

    /// <summary>"# " title, "## " heading, "- " bullet, anything else a paragraph; blank lines are skipped.</summary>
    void Render(string text)
    {
        foreach (var raw in text.Replace("\r", "").Split('\n'))
        {
            string line = raw.TrimEnd();
            if (line.Length == 0) continue;
            if (line.StartsWith("# ")) Line(line.Substring(2), 30, UIFactory.Gold, FontStyle.Bold);
            else if (line.StartsWith("## ")) { Spacer(10); Line(line.Substring(3), 24, new Color(0.6f, 0.75f, 1f), FontStyle.Bold); }
            else if (line.StartsWith("- ")) Line("•  " + line.Substring(2), 20, UIFactory.TextMain, FontStyle.Normal);
            else Line(line, 20, UIFactory.TextMain, FontStyle.Normal);
        }
    }

    void Spacer(float h)
    {
        var s = UIFactory.CreateRect("Space", content);
        UIFactory.SetLayoutSize(s, -1, h);
    }

    Text Line(string text, int size, Color color, FontStyle style)
    {
        var t = UIFactory.CreateText(content, "Line", text, size, color, TextAnchor.UpperLeft, style);
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.supportRichText = false;
        return t;
    }

    void RenderContact()
    {
        Line("Contact", 30, UIFactory.Gold, FontStyle.Bold);
        Line("Questions, bug reports, ideas, and requests to change or remove something: message the developer on Discord.", 20, UIFactory.TextMain, FontStyle.Normal);
        Line("Discord: " + Legal.Discord, 28, new Color(0.55f, 0.65f, 1f), FontStyle.Bold);
        var row = UIFactory.CreateRect("CopyRow", content);
        UIFactory.SetLayoutSize(row, -1, 64);
        var copy = UIFactory.CreateButton(row, "CopyDiscord", "COPY DISCORD NAME", new Color(0.35f, 0.4f, 0.85f), 20);
        UIFactory.TopLeft((RectTransform)copy.transform, 0, 4, 320, 56);
        var copied = UIFactory.CreateText(row, "Copied", "", 18, new Color(0.55f, 1f, 0.6f), TextAnchor.MiddleLeft, FontStyle.Bold);
        UIFactory.TopLeft(copied.rectTransform, 340, 4, 400, 56);
        copy.onClick.AddListener(() => { GUIUtility.systemCopyBuffer = Legal.Discord; copied.text = "Copied!"; SfxSynth.Play("click", 0.5f); });
        Line("Please don't send AniGame questions to the Anigame team or to Discord: AniGame is an unofficial fan game.", 20, UIFactory.TextDim, FontStyle.Normal);
        Line($"Game version {Application.version}  -  Terms of {Legal.Version}" + (Legal.Accepted ? "  -  agreed on this PC" : ""), 18, UIFactory.TextDim, FontStyle.Normal);
    }

    void Agree()
    {
        Legal.Accept();
        SfxSynth.Play("click", 0.6f);
        Time.timeScale = timeScaleBefore;
        current = null;
        Destroy(gameObject);
    }

    void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    public void Close()
    {
        if (gate) return;
        current = null;
        Destroy(gameObject);
    }

    void OnDestroy()
    {
        if (current == this) current = null;
        if (gate && Time.timeScale == 0f) Time.timeScale = timeScaleBefore;
    }
}
