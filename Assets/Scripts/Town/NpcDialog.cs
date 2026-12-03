using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Talking to a wandering NPC: their story, their card(s) shown in detail (like a LOC enemy), the reward, and
/// FIGHT (1v1 with your active slot, or 3v3 with your 3 slots: needs 3 Mythic+ cards, else they refuse).
/// </summary>
public class NpcDialog : MonoBehaviour
{
    NpcInfo npc;
    Action<NpcInfo> fight;
    Text speech, slotText, powerText;
    Button fightButton;
    int line;

    public static NpcDialog Open(Transform canvas, NpcInfo npc, Action<NpcInfo> onFight)
    {
        var old = canvas.Find("NpcDialog");
        if (old != null) Destroy(old.gameObject);
        var dim = UIFactory.CreateImage(canvas, "NpcDialog", new Color(0f, 0f, 0f, 0.78f), null, false, true);
        UIFactory.Stretch(dim.rectTransform);
        var d = dim.gameObject.AddComponent<NpcDialog>();
        d.npc = npc; d.fight = onFight;
        dim.gameObject.AddComponent<PromptKeys>().onEscape = d.Close;
        d.Build((RectTransform)dim.transform);
        SfxSynth.Play("click", 0.6f);
        return d;
    }

    void Build(RectTransform dim)
    {
        var panel = UIFactory.CreatePanel(dim, "Panel", new Color(0.07f, 0.08f, 0.14f, 0.98f), true);
        UIFactory.Place(panel.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1560f, 860f));
        UIFactory.AddOutline(panel, new Color(1f, 0.83f, 0.35f, 0.7f), 3f);
        var p = panel.transform;

        // ---- who
        var title = UIFactory.CreateText(p, "Name", $"<b>{npc.name.ToUpperInvariant()}</b>   <size=26><color=#FFD54F>{npc.title}</color></size>", 40, UIFactory.TextMain, TextAnchor.MiddleLeft);
        UIFactory.TopLeft(title.rectTransform, 40, 24, 1100, 60);
        int you = PlayerProfile.HighestUnlockedLocation;
        string col = npc.power <= you - 10 ? "#7CFC6A" : npc.power <= you ? "#FFD54F" : npc.power <= you + 10 ? "#FFB23D" : "#FF6B6B";
        powerText = UIFactory.CreateText(p, "Power", $"<color={col}>POWER  LOC {npc.power}</color>   |   {npc.ModeLabel}   |   <color=#9AA4B5>world ({Mathf.FloorToInt(npc.pos.x)}, {Mathf.FloorToInt(npc.pos.y)})</color>", 24, UIFactory.TextMain, TextAnchor.MiddleLeft, FontStyle.Bold);
        UIFactory.TopLeft(powerText.rectTransform, 40, 82, 1100, 36);

        var close = UIFactory.CreateButton(p, "CloseX", "X", new Color(0.75f, 0.2f, 0.3f), 30);
        UIFactory.Place((RectTransform)close.transform, new Vector2(1f, 1f), new Vector2(-20f, -20f), new Vector2(64f, 64f));
        close.onClick.AddListener(Close);

        // ---- portrait + speech
        var frame = UIFactory.CreatePanel(p, "Portrait", new Color(0.12f, 0.14f, 0.22f, 1f), false);
        UIFactory.TopLeft(frame.rectTransform, 40, 140, 220, 260);
        var sheet = PixelArt.Sheet("sheet_npc_" + Mathf.Clamp(npc.sheet, 0, 3), 32, 40, new Vector2(0.5f, 0.05f));
        if (sheet != null && sheet.Length >= 96)
        {
            int c = npc.character % 4, r = npc.character / 4;
            var img = UIFactory.CreateImage(frame.transform, "Face", Color.white, sheet[(r * 4) * 12 + c * 3 + 1]);
            UIFactory.Place(img.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(160f, 200f));
        }
        var bubble = UIFactory.CreatePanel(p, "Speech", new Color(0.96f, 0.93f, 0.85f, 1f), true);
        UIFactory.TopLeft(bubble.rectTransform, 280, 140, 560, 260);
        speech = UIFactory.CreateText(bubble.transform, "Text", "", 25, new Color(0.15f, 0.12f, 0.18f), TextAnchor.UpperLeft);
        UIFactory.Stretch(speech.rectTransform, 22, 18, 22, 52);
        UIFactory.BestFit(speech, 16);
        var more = UIFactory.CreateButton(bubble.transform, "More", "NEXT >", new Color(0.35f, 0.3f, 0.45f), 20);
        UIFactory.Place((RectTransform)more.transform, new Vector2(1f, 0f), new Vector2(-14f, 10f), new Vector2(130f, 40f));
        more.onClick.AddListener(NextLine);
        ShowLine();

        // ---- rewards + your side
        var reward = UIFactory.CreateText(p, "Reward", $"<color=#9AA4B5>WIN (once):</color>  <color=#FFD54F>{PlayerProfile.NpcRewardPreview(npc)}</color>", 22, UIFactory.TextMain, TextAnchor.UpperLeft);
        UIFactory.TopLeft(reward.rectTransform, 40, 420, 800, 70);
        reward.horizontalOverflow = HorizontalWrapMode.Wrap;
        slotText = UIFactory.CreateText(p, "Slot", "", 22, UIFactory.TextMain, TextAnchor.MiddleLeft);
        UIFactory.TopLeft(slotText.rectTransform, 40, 500, 600, 60);
        if (!npc.team)
        {
            var slotBtn = UIFactory.CreateButton(p, "SlotButton", "CHANGE SLOT", UIFactory.PanelLight, 20);
            UIFactory.TopLeft((RectTransform)slotBtn.transform, 650, 500, 190, 56);
            slotBtn.onClick.AddListener(() => { PlayerProfile.ActiveSlot = (PlayerProfile.ActiveSlot + 1) % Mathf.Max(1, GameRules.SlotCount); PlayerProfile.Save(); RefreshSlot(); });
        }
        RefreshSlot();
        var note = UIFactory.CreateText(p, "Note", "Free fight: try as often as you like. Beat them once and they leave the world for good (and pay their reward).", 18, UIFactory.TextDim, TextAnchor.UpperLeft);
        UIFactory.TopLeft(note.rectTransform, 40, 570, 800, 60);
        note.horizontalOverflow = HorizontalWrapMode.Wrap;

        fightButton = UIFactory.CreateButton(p, "FightButton", npc.team ? "FIGHT  3v3" : "FIGHT", new Color(1f, 0.35f, 0.5f), 32);
        UIFactory.Place((RectTransform)fightButton.transform, new Vector2(0f, 0f), new Vector2(40f, 36f), new Vector2(380f, 84f));
        fightButton.onClick.AddListener(Fight);
        var leave = UIFactory.CreateButton(p, "Close", "LEAVE", UIFactory.PanelLight, 28);
        UIFactory.Place((RectTransform)leave.transform, new Vector2(0f, 0f), new Vector2(440f, 36f), new Vector2(240f, 84f));
        leave.onClick.AddListener(Close);
        string problem = npc.team ? PlayerProfile.NpcTeamProblem() : PlayerProfile.SlotRuntime(PlayerProfile.ActiveSlot) == null ? "Save a card to your build slot first (Collection)." : null;
        if (problem != null)
        {
            fightButton.interactable = false;
            speech.text = $"<color=#B0303A>{(npc.team && !PlayerProfile.HiddenUnlocked ? npc.tooWeak : problem)}</color>";
            var why = UIFactory.CreateText(p, "Why", $"<color=#FF8A80>{problem}</color>", 22, UIFactory.TextMain, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIFactory.TopLeft(why.rectTransform, 40, 636, 800, 60);
            why.horizontalOverflow = HorizontalWrapMode.Wrap;
            UIFactory.BestFit(why, 14);
        }

        // ---- their cards
        var cards = npc.Cards;
        var area = UIFactory.CreateRect("Cards", p);
        UIFactory.TopLeft(area, 870, 130, 660, 700);
        var label = UIFactory.CreateText(area, "Label", npc.team ? "THEIR TEAM" : "THEIR CARD", 24, new Color(1f, 0.6f, 0.6f), TextAnchor.MiddleCenter, FontStyle.Bold);
        UIFactory.TopStrip(label.rectTransform, 0, 36);
        float scale = cards.Count > 1 ? 0.5f : 0.98f;
        float w = CardView.Width * scale;
        for (int i = 0; i < cards.Count; i++)
        {
            var v = CardView.Build(area, "Card" + i);
            var rt = (RectTransform)v.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.localScale = Vector3.one * scale;
            float x = cards.Count > 1 ? (i - (cards.Count - 1) / 2f) * (w + 14f) : 0f;
            rt.anchoredPosition = new Vector2(x, -44f);
            v.ShowEnemy(cards[i]);
        }
        if (cards.Count > 1)
        {
            var info = UIFactory.CreateText(area, "TeamInfo", "3v3: both teams add up their HP, ATK and DEF; every card acts on its own SPD. Your team = your 3 build slots.", 20, UIFactory.TextDim, TextAnchor.UpperCenter);
            UIFactory.TopStrip(info.rectTransform, 380, 120, 10, 10);
            info.horizontalOverflow = HorizontalWrapMode.Wrap;
        }
    }

    void RefreshSlot()
    {
        if (npc.team)
        {
            slotText.text = "<color=#9AA4B5>Your team:</color> build slots 1-3";
            return;
        }
        int s = PlayerProfile.ActiveSlot;
        var rt = PlayerProfile.SlotRuntime(s);
        slotText.text = rt != null
            ? $"<color=#9AA4B5>Your fighter:</color> SLOT {s + 1}  <b>{rt.DisplayName}</b>  <color=#{ColorUtility.ToHtmlStringRGB(CardStats.RarityColor(rt.rarity))}>{CardStats.RarityName(rt.rarity)}</color>"
            : $"<color=#FF8A80>Slot {s + 1} is empty.</color>";
    }

    string[] Lines => new[] { npc.story.Length > 0 ? npc.story[0] : "", npc.story.Length > 1 ? npc.story[1] : "", npc.challenge };

    void ShowLine()
    {
        var lines = Lines;
        speech.text = lines[Mathf.Clamp(line, 0, lines.Length - 1)];
    }

    void NextLine()
    {
        line = (line + 1) % Lines.Length;
        ShowLine();
        SfxSynth.Play("click", 0.4f);
    }

    void Fight()
    {
        if (fightButton == null || !fightButton.interactable) return;
        SfxSynth.Play("charge_up", 0.7f);
        Close();
        fight?.Invoke(npc);
    }

    void Close()
    {
        Destroy(gameObject);
    }
}
