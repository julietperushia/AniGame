using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Test Mode > TUTORIAL REWARDS: each tutorial's one-time reward, the first-visit offer switch, and RESET TUTORIALS
/// (every tour can be offered and rewarded again on this save). SAVE writes Assets/Resources/Config/tutorials.json.
/// </summary>
public class TutorialConfigPanel : MonoBehaviour
{
    static TutorialConfigPanel instance;
    RectTransform rows;
    Text status;
    Button offerButton;
    TutorialConfig cfg;

    public static void Open(Transform canvas)
    {
        if (instance == null) instance = Build(canvas);
        instance.gameObject.SetActive(true);
        instance.transform.SetAsLastSibling();
        TutorialConfig.Reload();
        instance.cfg = TutorialConfig.Current;
        instance.Fill();
        instance.status.text = $"{PlayerProfile.TutorialsDoneCount} tours finished on this save.";
    }

    static TutorialConfigPanel Build(Transform canvas)
    {
        var dim = UIFactory.CreateImage(canvas, "TutorialConfig", new Color(0, 0, 0, 0.85f), null, false, true);
        UIFactory.Stretch(dim.rectTransform);
        var p = dim.gameObject.AddComponent<TutorialConfigPanel>();
        var panel = UIFactory.CreatePanel(dim.transform, "Panel", new Color(0.08f, 0.06f, 0.14f, 1f), true);
        UIFactory.Place(panel.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1400, 980));
        UIFactory.AddOutline(panel, UIFactory.WithAlpha(UIFactory.Gold, 0.6f), 3f);
        var pt = panel.transform;
        var title = UIFactory.CreateText(pt, "Title", "TUTORIAL REWARDS  <size=20><color=#9AA4B5>(Test Mode)  -  given once, when a tour is finished the first time</color></size>", 36, UIFactory.Gold, TextAnchor.MiddleLeft, FontStyle.Bold);
        UIFactory.TopLeft(title.rectTransform, 30, 16, 1340, 56);

        string[] heads = { "TUTORIAL", "PRIZE", "AMOUNT", "RARITY / PACK" };
        float[] xs = { 0, 420, 700, 870 };
        for (int i = 0; i < heads.Length; i++)
        {
            var h = UIFactory.CreateText(pt, "H" + i, heads[i], 18, UIFactory.TextDim, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIFactory.TopLeft(h.rectTransform, 44 + xs[i], 82, 260, 30);
        }
        var box = UIFactory.CreatePanel(pt, "Rows", new Color(0.02f, 0.03f, 0.06f, 0.95f), true);
        UIFactory.TopLeft(box.rectTransform, 30, 116, 1340, 700);
        var scroll = UIFactory.CreateScroll(box.transform, "Scroll", true, out p.rows);
        UIFactory.Stretch((RectTransform)scroll.transform, 10, 10, 10, 10);
        var v = UIFactory.AddVertical(p.rows, 6, 4);
        v.childControlHeight = true; v.childForceExpandHeight = false;

        Button Btn(string label, Color c, float x, float y, float w, Action click)
        {
            var b = UIFactory.CreateButton(pt, label, label, c, 20);
            UIFactory.TopLeft((RectTransform)b.transform, x, y, w, 58);
            b.onClick.AddListener(() => click());
            return b;
        }
        Btn("SAVE", new Color(0.25f, 0.6f, 0.4f), 30, 830, 220, () => p.SaveNow());
        Btn("RESET TO DEFAULTS", new Color(0.35f, 0.3f, 0.45f), 262, 830, 280, () => { p.cfg.rewards = TutorialConfig.Defaults().rewards; p.Fill(); p.status.text = "Default rewards (not saved yet)."; });
        p.offerButton = Btn("OFFER ON FIRST VISIT: ON", new Color(0.2f, 0.45f, 0.6f), 554, 830, 360, () => { p.cfg.offerOnFirstVisit = !p.cfg.offerOnFirstVisit; p.RefreshOffer(); p.status.text = "Changed (not saved yet)."; });
        var reset = Btn("RESET TUTORIALS", new Color(0.65f, 0.2f, 0.25f), 926, 830, 260, () =>
        {
            PlayerProfile.ResetTutorials();
            p.status.text = "Every tour will be offered and rewarded again on this save.";
        });
        TooltipTrigger.Add(reset.image, "Clears the finished and offered tours of this save, so you can test the offers and rewards again.");
        Btn("CLOSE", UIFactory.PanelLight, 1198, 830, 172, () => { p.SaveNow(); dim.gameObject.SetActive(false); });
        p.status = UIFactory.CreateText(pt, "Status", "", 19, new Color(0.55f, 1f, 0.6f), TextAnchor.MiddleLeft, FontStyle.Bold);
        UIFactory.TopLeft(p.status.rectTransform, 34, 900, 1330, 50);
        return p;
    }

    void RefreshOffer() => UIFactory.ButtonLabel(offerButton).text = cfg.offerOnFirstVisit ? "OFFER ON FIRST VISIT: ON" : "OFFER ON FIRST VISIT: OFF";

    void SaveNow()
    {
        string where = TutorialConfig.SaveCurrent();
        status.text = where.StartsWith("Error") ? where : "Saved to " + where;
    }

    void Fill()
    {
        UIFactory.Clear(rows);
        RefreshOffer();
        foreach (var d in TutorialContent.All)
        {
            var r = cfg.rewards.FirstOrDefault(x => x != null && x.id == d.id);
            if (r == null) { r = new TutorialReward(d.id, new Prize(PrizeType.Gold, 0)); cfg.rewards.Add(r); }
            if (r.prize == null) r.prize = new Prize(PrizeType.Gold, 0);
            AddRow(d, r.prize);
        }
    }

    void AddRow(TutorialDef d, Prize prize)
    {
        var row = UIFactory.CreateRect("Row_" + d.id, rows);
        UIFactory.SetLayoutSize(row, 0, 54);
        var label = UIFactory.CreateText(row, "Label", $"{d.title}{(PlayerProfile.IsTutorialDone(d.id) ? "  <color=#7CFC6A>(done)</color>" : "")}", 20, UIFactory.TextMain, TextAnchor.MiddleLeft);
        UIFactory.TopLeft(label.rectTransform, 10, 0, 400, 52);

        var types = Enum.GetValues(typeof(PrizeType)).Cast<PrizeType>().ToList();
        var typeDd = UIFactory.CreateDropdown(row, "Type", 18, 380f);
        UIFactory.TopLeft((RectTransform)typeDd.transform, 420, 0, 260, 52);
        typeDd.options = types.Select(x => new Dropdown.OptionData(Prize.TypeName(x))).ToList();
        typeDd.value = Mathf.Max(0, types.IndexOf(prize.type));
        typeDd.RefreshShownValue();

        var amount = UIFactory.CreateInputField(row, "Amount", "0", 20);
        UIFactory.TopLeft((RectTransform)amount.transform, 700, 0, 150, 52);
        amount.contentType = InputField.ContentType.IntegerNumber;
        amount.text = prize.amount.ToString();
        amount.onEndEdit.AddListener(s =>
        {
            if (!int.TryParse(s, out int n)) return;
            if (prize.type == PrizeType.Pack) n = Mathf.Min(n, Prize.MaxPacks);
            prize.amount = Mathf.Max(0, n);
            amount.SetTextWithoutNotify(prize.amount.ToString());
            status.text = "Changed (not saved yet).";
        });

        var packs = Prize.PackChoices;
        var tierDd = UIFactory.CreateDropdown(row, "Tier", 18, 380f);
        UIFactory.TopLeft((RectTransform)tierDd.transform, 870, 0, 260, 52);
        bool filling = false;
        void FillTier()
        {
            filling = true;
            if (prize.type == PrizeType.Pack)
            {
                tierDd.options = packs.Select(x => new Dropdown.OptionData(x.name)).ToList();
                int at = Array.FindIndex(packs, x => x.id == prize.packId);
                if (at < 0) { at = 0; prize.packId = packs[0].id; }
                tierDd.value = at;
            }
            else
            {
                tierDd.options = Enumerable.Range(0, 9).Select(i => new Dropdown.OptionData(CardStats.RarityName((CardRarity)i))).ToList();
                tierDd.value = Mathf.Clamp(prize.materialTier, 0, 8);
            }
            tierDd.interactable = prize.type == PrizeType.Pack || prize.type == PrizeType.Material;
            tierDd.RefreshShownValue();
            filling = false;
        }
        FillTier();
        tierDd.onValueChanged.AddListener(i =>
        {
            if (filling) return;
            if (prize.type == PrizeType.Pack) prize.packId = packs[Mathf.Clamp(i, 0, packs.Length - 1)].id;
            else prize.materialTier = i;
            status.text = "Changed (not saved yet).";
        });
        typeDd.onValueChanged.AddListener(i =>
        {
            prize.type = types[i];
            if (prize.type == PrizeType.Pack && prize.amount > Prize.MaxPacks) { prize.amount = 1; amount.SetTextWithoutNotify("1"); }
            FillTier();
            status.text = "Changed (not saved yet).";
        });
        var test = UIFactory.CreateButton(row, "Preview", "PREVIEW", UIFactory.PanelLight, 16);
        UIFactory.TopLeft((RectTransform)test.transform, 1150, 0, 160, 52);
        TooltipTrigger.Add(test.image, "Starts this tour without giving its reward.");
        test.onClick.AddListener(() => { gameObject.SetActive(false); TutorialRunner.StartPreview(d.id); });
    }
}
