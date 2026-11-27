using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Main menu > TUTORIAL: every module's guided tour (START TOUR) and the tutorial book (everything the tours say,
/// plus more detail), with each tour's one-time reward and progress.
/// </summary>
public class TutorialMenu : MonoBehaviour
{
    static TutorialMenu instance;
    RectTransform listContent, bookContent;
    ScrollRect bookScroll;
    Text progressText, headText, summaryText, rewardText, messageText;
    Button startButton;
    readonly List<Button> buttons = new List<Button>();
    List<TutorialDef> defs;
    int selected;

    public static void Open(Transform canvas)
    {
        if (instance == null) instance = Build(canvas);
        instance.gameObject.SetActive(true);
        instance.transform.SetAsLastSibling();
        instance.defs = TutorialContent.All;
        instance.messageText.text = "";
        instance.RebuildList();
        instance.Select(Mathf.Clamp(instance.selected, 0, instance.defs.Count - 1));
    }

    static TutorialMenu Build(Transform canvas)
    {
        var dim = UIFactory.CreateImage(canvas, "TutorialMenu", new Color(0f, 0f, 0f, 0.85f), null, false, true);
        UIFactory.Stretch(dim.rectTransform);
        var m = dim.gameObject.AddComponent<TutorialMenu>();
        var panel = UIFactory.CreatePanel(dim.transform, "Panel", new Color(0.07f, 0.06f, 0.14f, 1f), true);
        UIFactory.Place(panel.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1780, 990));
        UIFactory.AddOutline(panel, UIFactory.WithAlpha(UIFactory.Gold, 0.6f), 3f);
        var pt = panel.transform;

        var title = UIFactory.CreateText(pt, "Title", "TUTORIAL", 46, UIFactory.Gold, TextAnchor.MiddleLeft, FontStyle.Bold);
        UIFactory.TopLeft(title.rectTransform, 34, 18, 400, 60);
        m.progressText = UIFactory.CreateText(pt, "Progress", "", 22, UIFactory.TextDim, TextAnchor.MiddleLeft);
        UIFactory.TopLeft(m.progressText.rectTransform, 300, 26, 900, 44);
        var close = UIFactory.CreateButton(pt, "Close", "CLOSE", UIFactory.PanelLight, 24);
        UIFactory.TopLeft((RectTransform)close.transform, 1560, 18, 190, 58);
        close.onClick.AddListener(() => dim.gameObject.SetActive(false));
        dim.gameObject.AddComponent<PromptKeys>().onEscape = () => dim.gameObject.SetActive(false);

        // module list
        var listBox = UIFactory.CreatePanel(pt, "List", new Color(0.03f, 0.02f, 0.07f, 0.95f), true);
        UIFactory.TopLeft(listBox.rectTransform, 30, 92, 470, 866);
        var ls = UIFactory.CreateScroll(listBox.transform, "Scroll", true, out m.listContent);
        UIFactory.Stretch((RectTransform)ls.transform, 8, 8, 8, 8);
        var v = UIFactory.AddVertical(m.listContent, 6, 0);
        v.childControlHeight = true; v.childControlWidth = true; v.childForceExpandHeight = false;

        // selected module
        var right = UIFactory.CreatePanel(pt, "Module", new Color(0.03f, 0.02f, 0.07f, 0.6f), true);
        UIFactory.TopLeft(right.rectTransform, 520, 92, 1230, 866);
        var rt = right.transform;
        m.headText = UIFactory.CreateText(rt, "Head", "", 38, UIFactory.TextMain, TextAnchor.MiddleLeft, FontStyle.Bold);
        UIFactory.TopLeft(m.headText.rectTransform, 30, 16, 820, 52);
        m.summaryText = UIFactory.CreateText(rt, "Summary", "", 21, UIFactory.TextDim, TextAnchor.UpperLeft);
        m.summaryText.horizontalOverflow = HorizontalWrapMode.Wrap;
        UIFactory.TopLeft(m.summaryText.rectTransform, 30, 70, 820, 56);
        m.startButton = UIFactory.CreateButton(rt, "StartTour", "START TOUR", new Color(1f, 0.35f, 0.62f), 26);
        UIFactory.TopLeft((RectTransform)m.startButton.transform, 880, 18, 320, 64);
        m.startButton.onClick.AddListener(m.StartSelected);
        m.rewardText = UIFactory.CreateText(rt, "Reward", "", 19, UIFactory.Gold, TextAnchor.MiddleCenter);
        UIFactory.TopLeft(m.rewardText.rectTransform, 880, 86, 320, 30);
        UIFactory.BestFit(m.rewardText, 12);
        m.messageText = UIFactory.CreateText(rt, "Message", "", 19, new Color(0.55f, 1f, 0.6f), TextAnchor.MiddleLeft, FontStyle.Bold);
        UIFactory.TopLeft(m.messageText.rectTransform, 30, 124, 1170, 28);
        m.bookScroll = UIFactory.CreateScroll(rt, "Book", true, out m.bookContent);
        UIFactory.Stretch((RectTransform)m.bookScroll.transform, 20, 160, 20, 16);
        var bv = UIFactory.AddVertical(m.bookContent, 14, 12);
        bv.childControlHeight = true; bv.childControlWidth = true; bv.childForceExpandHeight = false; bv.childForceExpandWidth = true;
        return m;
    }

    void RebuildList()
    {
        UIFactory.Clear(listContent);
        buttons.Clear();
        int done = defs.Count(d => PlayerProfile.IsTutorialDone(d.id));
        progressText.text = $"{done} / {defs.Count} tours finished   <size=18>Each tour shows a screen step by step; its first finish gives a small reward.</size>";
        for (int i = 0; i < defs.Count; i++)
        {
            int index = i;
            var d = defs[i];
            var b = UIFactory.CreateButton(listContent, "Tut_" + d.id, "", UIFactory.PanelLight, 20);
            UIFactory.SetLayoutSize(b, 0, 64);
            var label = UIFactory.ButtonLabel(b);
            label.alignment = TextAnchor.MiddleLeft;
            label.rectTransform.offsetMin = new Vector2(18, 0);
            bool isDone = PlayerProfile.IsTutorialDone(d.id);
            label.text = $"<b>{d.title.ToUpperInvariant()}</b>\n<size=15>{(isDone ? "<color=#7CFC6A>DONE</color>" : $"<color=#FFD54F>{TutorialRunner.RewardLabel(d.id)}</color>")}</size>";
            var stripe = UIFactory.CreateImage(b.transform, "Stripe", d.color);
            var srt = stripe.rectTransform;
            srt.anchorMin = new Vector2(0f, 0f); srt.anchorMax = new Vector2(0f, 1f); srt.pivot = new Vector2(0f, 0.5f);
            srt.sizeDelta = new Vector2(8f, 0f); srt.anchoredPosition = Vector2.zero;
            b.onClick.AddListener(() => Select(index));
            buttons.Add(b);
        }
    }

    void Select(int i)
    {
        if (defs == null || defs.Count == 0) return;
        selected = Mathf.Clamp(i, 0, defs.Count - 1);
        var d = defs[selected];
        for (int k = 0; k < buttons.Count; k++) buttons[k].image.color = k == selected ? Color.Lerp(UIFactory.PanelLight, d.color, 0.45f) : UIFactory.PanelLight;
        headText.text = d.title.ToUpperInvariant();
        headText.color = Color.Lerp(d.color, Color.white, 0.35f);
        summaryText.text = d.summary;
        rewardText.text = TutorialRunner.RewardLabel(d.id);
        UIFactory.ButtonLabel(startButton).text = d.startFromMenu ? "START TOUR" : "START IN NEXT BATTLE";
        messageText.text = "";

        UIFactory.Clear(bookContent);
        Section("ON THIS SCREEN", string.Join("\n\n", d.steps.Select(s => $"<b><color=#FFD54F>{s.title}</color></b>\n{s.text}")));
        foreach (var s in d.book) Section(s.heading.ToUpperInvariant(), s.body);
        Section("NEED THE NUMBERS?", "Main menu > LIBRARY lists every talent, item, cost, odd and rule with its exact values, always up to date.");
        bookScroll.verticalNormalizedPosition = 1f;
    }

    void Section(string heading, string body)
    {
        var h = UIFactory.CreateText(bookContent, "H", heading, 24, Color.Lerp(defs[selected].color, Color.white, 0.4f), TextAnchor.UpperLeft, FontStyle.Bold);
        h.horizontalOverflow = HorizontalWrapMode.Wrap;
        var t = UIFactory.CreateText(bookContent, "P", body, 21, UIFactory.TextMain, TextAnchor.UpperLeft);
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.lineSpacing = 1.1f;
    }

    void StartSelected()
    {
        var d = defs[selected];
        string msg = TutorialRunner.StartTour(d.id);
        if (msg != null) { messageText.text = msg; return; }
        gameObject.SetActive(false);
    }
}
