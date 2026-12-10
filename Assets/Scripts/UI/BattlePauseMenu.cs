using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Set while a battle is paused: PausableWait and the battle loops stop until it is cleared.</summary>
public static class BattlePause
{
    public static bool Paused;
}

/// <summary>
/// PAUSE menu of the 1v1 and 3v3 battle screens (Dec 2026, replaces SKIP): the fight stops, the battle log can be read
/// and scrolled, and the player can RESUME, RETRY or EXIT. A paid fight asks twice and warns that its stamina is lost
/// (a retry pays again); NPC fights are free. Built at runtime, so the battle scenes need no rebuild.
/// The RESUME button is named "Close", so Escape resumes (EscapeRouter).
/// </summary>
public class BattlePauseMenu : MonoBehaviour
{
    /// <summary>Text of the battle log so far.</summary>
    public Func<string> getLog;
    /// <summary>Starts the same fight again; returns why it can't (not enough stamina...) or null.</summary>
    public Func<string> onRetry;
    public Action onExit;
    /// <summary>NPC / test fights cost no stamina: no warning and no second click.</summary>
    public bool freeFight;
    /// <summary>Stamina this kind of fight costs (shown in the warning).</summary>
    public int staminaCost;
    public string exitLabel = "EXIT";

    public bool IsOpen => panel != null && panel.activeSelf;

    GameObject panel;
    Text logText, warning;
    ScrollRect scroll;
    Button retryButton, exitButton;
    int confirm;          // 0 none, 1 retry armed, 2 exit armed
    float confirmUntil;
    string error;

    public static BattlePauseMenu Create(RectTransform root)
    {
        var menu = root.gameObject.AddComponent<BattlePauseMenu>();
        menu.Build(root);
        return menu;
    }

    void Build(RectTransform root)
    {
        var dim = UIFactory.CreateImage(root, "PauseMenu", new Color(0f, 0f, 0f, 0.8f), null, false, true);
        UIFactory.Stretch(dim.rectTransform);
        panel = dim.gameObject;
        var box = UIFactory.CreatePanel(dim.transform, "Box", new Color(0.06f, 0.06f, 0.13f, 0.98f), true);
        UIFactory.Place(box.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1560, 880));
        UIFactory.AddOutline(box, UIFactory.WithAlpha(UIFactory.Gold, 0.8f), 3f);
        var title = UIFactory.CreateText(box.transform, "Title", "PAUSED", 54, UIFactory.Gold, TextAnchor.MiddleCenter, FontStyle.Bold);
        UIFactory.TopStrip(title.rectTransform, 14, 72, 20, 20);
        UIFactory.AddShadow(title, UIFactory.ShadowColor, 3f);

        var logBox = UIFactory.CreatePanel(box.transform, "LogBox", new Color(0f, 0f, 0f, 0.45f), false);
        UIFactory.TopLeft(logBox.rectTransform, 30, 100, 1000, 750);
        var logTitle = UIFactory.CreateText(logBox.transform, "LogTitle", "BATTLE LOG  -  scroll for more", 18, UIFactory.TextDim, TextAnchor.MiddleLeft, FontStyle.Bold);
        UIFactory.TopStrip(logTitle.rectTransform, 6, 26, 14, 14);
        scroll = UIFactory.CreateScroll(logBox.transform, "PauseLog", true, out RectTransform content);
        UIFactory.Stretch((RectTransform)scroll.transform, 12, 38, 12, 10);
        UIFactory.AddVertical(content, 0f, 4);
        logText = UIFactory.CreateText(content, "Log", "", 19, UIFactory.TextMain, TextAnchor.UpperLeft);
        logText.verticalOverflow = VerticalWrapMode.Overflow;
        scroll.horizontal = false;
        scroll.scrollSensitivity = 30f;

        const float bx = 1060f, bw = 470f;
        var resume = UIFactory.CreateButton(box.transform, "Close", "RESUME", UIFactory.Accent, 32);
        UIFactory.TopLeft((RectTransform)resume.transform, bx, 110, bw, 92);
        resume.onClick.AddListener(Resume);
        retryButton = UIFactory.CreateButton(box.transform, "PauseRetry", "RETRY", UIFactory.Accent2, 30);
        UIFactory.TopLeft((RectTransform)retryButton.transform, bx, 222, bw, 92);
        retryButton.onClick.AddListener(() => Leave(true));
        exitButton = UIFactory.CreateButton(box.transform, "PauseExit", "EXIT", new Color(0.6f, 0.22f, 0.28f), 30);
        UIFactory.TopLeft((RectTransform)exitButton.transform, bx, 334, bw, 92);
        exitButton.onClick.AddListener(() => Leave(false));
        warning = UIFactory.CreateText(box.transform, "Warning", "", 23, UIFactory.TextMain, TextAnchor.UpperLeft);
        UIFactory.TopLeft(warning.rectTransform, bx, 450, bw, 400);
        warning.horizontalOverflow = HorizontalWrapMode.Wrap;
        UIFactory.BestFit(warning, 14);
        panel.SetActive(false);
    }

    public void Open()
    {
        if (panel == null) return;
        BattlePause.Paused = true;
        confirm = 0;
        error = null;
        panel.SetActive(true);
        panel.transform.SetAsLastSibling();
        string log = getLog != null ? getLog() : "";
        logText.text = string.IsNullOrEmpty(log) ? "<color=#9AA4B5>Nothing happened yet.</color>" : log;
        Canvas.ForceUpdateCanvases();
        scroll.verticalNormalizedPosition = 0f;  // newest lines first in view
        Refresh();
        SfxSynth.Play("click");
    }

    public void Resume()
    {
        BattlePause.Paused = false;
        confirm = 0;
        if (panel != null) panel.SetActive(false);
    }

    void Refresh()
    {
        bool retryArmed = confirm == 1 && Time.unscaledTime < confirmUntil;
        bool exitArmed = confirm == 2 && Time.unscaledTime < confirmUntil;
        UIFactory.ButtonLabel(retryButton).text = retryArmed ? "SURE? RETRY" : "RETRY";
        UIFactory.ButtonLabel(exitButton).text = exitArmed ? "SURE? " + exitLabel : exitLabel;
        string text = freeFight
            ? "<color=#7CFC6A><b>Free fight</b></color>\nRETRY or EXIT costs nothing."
            : $"<color=#FF6B6B><b>WARNING</b></color>\nIf you RETRY or EXIT, the <b>{staminaCost} stamina</b> paid for this fight is <b>lost</b>. " +
              $"A retry pays {staminaCost} stamina again (you have {PlayerProfile.Data.stamina}).\nLeaving counts as neither a win nor a loss.";
        if (retryArmed || exitArmed) text += $"\n\n<color=#FFD54F>Click {(retryArmed ? "RETRY" : exitLabel)} again to confirm.</color>";
        if (!string.IsNullOrEmpty(error)) text += $"\n\n<color=#FF6B6B>{error}</color>";
        warning.text = text + "\n\n<color=#9AA4B5>RESUME (or Escape) goes back to the fight.</color>";
    }

    void Update()
    {
        if (IsOpen && confirm != 0 && Time.unscaledTime >= confirmUntil) { confirm = 0; Refresh(); }
    }

    void Leave(bool retry)
    {
        int want = retry ? 1 : 2;
        error = null;
        if (!freeFight && (confirm != want || Time.unscaledTime >= confirmUntil))
        {
            confirm = want;
            confirmUntil = Time.unscaledTime + 3f;
            SfxSynth.Play("miss", 0.5f);
            Refresh();
            return;
        }
        confirm = 0;
        if (retry)
        {
            string err = onRetry != null ? onRetry() : "Can't retry here";
            if (err != null) { error = err; SfxSynth.Play("fail", 0.6f); Refresh(); return; }
        }
        else onExit?.Invoke();
        BattlePause.Paused = false;
    }

    void OnDestroy() => BattlePause.Paused = false;
}
