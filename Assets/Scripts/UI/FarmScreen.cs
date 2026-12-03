using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// FARM: produces fragments, gold, card materials, orbs and diamonds every hour into a storage (it stops when full); COLLECT
/// takes it all, UPGRADE (paid with fragments) raises every line, the storage and the chance of rarer materials.
/// Built at runtime (the scene only holds the canvas and this component).
/// </summary>
public class FarmScreen : MonoBehaviour
{
    RectTransform root;
    Text levelText, fragmentsText, storageText, fullText, pendingText, resultText, costText, hintText, rarityText, orbText;
    Image storageFill;
    Button collectButton, upgradeButton;
    readonly Text[] nowCells = new Text[6], nextCells = new Text[6];
    float tick;

    public static void BuildLayout(RectTransform canvas) => canvas.gameObject.AddComponent<FarmScreen>();

    void Start()
    {
        root = (RectTransform)transform;
        FarmConfig.Reload();
        SfxSynth.Volume = PlayerProfile.Data.sfxVolume;
        UIFactory.CreateBackground(root, new Color(0.2f, 0.5f, 0.3f, 0.9f), UIFactory.BgDark, out _);
        UIFactory.CreateTopBarWithCurrency(root, "FARM", out Button back, out _);
        back.onClick.AddListener(() => GameSession.Back());
        var theme = UITheme.Instance;

        // ---- storage (left)
        var left = Panel("Storage", 40, 110, 620, 930, new Color(0.45f, 0.9f, 0.5f));
        levelText = T(left, "Level", "", 50, UIFactory.Gold, 30, 20, 560, 64, TextAnchor.MiddleLeft, FontStyle.Bold);
        fragmentsText = T(left, "Fragments", "", 26, UIFactory.TextMain, 30, 90, 560, 40, TextAnchor.MiddleLeft, FontStyle.Bold);
        T(left, "StorageLabel", "STORAGE", 20, UIFactory.TextDim, 30, 150, 300, 30, TextAnchor.MiddleLeft, FontStyle.Bold);
        var barBg = UIFactory.CreatePanel(left, "StorageBar", new Color(0f, 0f, 0f, 0.55f), false);
        UIFactory.TopLeft(barBg.rectTransform, 30, 184, 560, 50);
        storageFill = UIFactory.CreateImage(barBg.transform, "Fill", new Color(0.35f, 0.85f, 0.45f));
        var frt = storageFill.rectTransform;
        frt.anchorMin = new Vector2(0f, 0f); frt.anchorMax = new Vector2(0f, 1f); frt.pivot = new Vector2(0f, 0.5f);
        frt.anchoredPosition = new Vector2(3f, 0f); frt.sizeDelta = new Vector2(0f, -6f);
        storageText = UIFactory.CreateText(barBg.transform, "Text", "", 22, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
        UIFactory.Stretch(storageText.rectTransform);
        UIFactory.AddShadow(storageText, UIFactory.ShadowColor, 2f);
        fullText = T(left, "Full", "", 20, UIFactory.TextDim, 30, 240, 560, 34, TextAnchor.MiddleLeft);
        T(left, "PendingLabel", "READY TO COLLECT", 20, UIFactory.TextDim, 30, 290, 400, 30, TextAnchor.MiddleLeft, FontStyle.Bold);
        pendingText = T(left, "Pending", "", 26, UIFactory.TextMain, 30, 326, 560, 300, TextAnchor.UpperLeft);
        pendingText.lineSpacing = 1.25f;
        collectButton = UIFactory.CreateButton(left, "Collect", "COLLECT", new Color(0.25f, 0.7f, 0.4f), 38);
        UIFactory.TopLeft((RectTransform)collectButton.transform, 30, 650, 560, 100);
        collectButton.onClick.AddListener(Collect);
        resultText = T(left, "Result", "", 20, UIFactory.TextMain, 30, 764, 560, 150, TextAnchor.UpperLeft);
        resultText.horizontalOverflow = HorizontalWrapMode.Wrap;

        // ---- production (middle)
        var mid = Panel("Production", 680, 110, 600, 930, UIFactory.Gold);
        T(mid, "Head", "PRODUCTION PER HOUR", 28, UIFactory.Gold, 30, 20, 540, 44, TextAnchor.MiddleLeft, FontStyle.Bold);
        T(mid, "ColNow", "NOW", 18, UIFactory.TextDim, 300, 74, 130, 26, TextAnchor.MiddleRight, FontStyle.Bold);
        T(mid, "ColNext", "NEXT LEVEL", 18, UIFactory.TextDim, 430, 74, 140, 26, TextAnchor.MiddleRight, FontStyle.Bold);
        string[] rows = { "Fragments", "Gold", "Materials", "Orbs", "Diamonds", "Storage" };
        Sprite[] icons = { theme != null ? theme.sparkle : null, theme != null ? theme.goldIcon : null, theme != null ? theme.diamondIcon : null,
                           theme != null ? theme.fusionOrbIcon : null, theme != null ? theme.diamondIcon : null, theme != null ? theme.staminaIcon : null };
        for (int i = 0; i < rows.Length; i++)
        {
            float y = 110 + i * 64;
            var bg = UIFactory.CreatePanel(mid, "Row_" + rows[i], new Color(1f, 1f, 1f, i % 2 == 0 ? 0.05f : 0.02f), false);
            UIFactory.TopLeft(bg.rectTransform, 20, y, 560, 58);
            if (icons[i] != null)
            {
                var ic = UIFactory.CreateImage(bg.transform, "Icon", rows[i] == "Materials" ? CardStats.RarityColor(CardRarity.SuperRare) : Color.white, icons[i]); // materials: tinted gem, like the Collection's material chips
                ic.preserveAspect = true;
                UIFactory.TopLeft(ic.rectTransform, 10, 7, 44, 44);
            }
            T(bg.rectTransform, "Name", rows[i] == "Storage" ? "Storage cap" : rows[i] == "Materials" ? "Card materials" : rows[i], 24, UIFactory.TextMain, 64, 0, 220, 58, TextAnchor.MiddleLeft, FontStyle.Bold);
            nowCells[i] = T(bg.rectTransform, "Now", "", 24, Color.white, 270, 0, 140, 58, TextAnchor.MiddleRight, FontStyle.Bold);
            nextCells[i] = T(bg.rectTransform, "Next", "", 22, new Color(0.55f, 1f, 0.6f), 410, 0, 140, 58, TextAnchor.MiddleRight);
        }
        T(mid, "UpgradeHead", "UPGRADE", 28, UIFactory.Gold, 30, 520, 540, 44, TextAnchor.MiddleLeft, FontStyle.Bold);
        costText = T(mid, "Cost", "", 22, UIFactory.TextMain, 30, 566, 540, 70, TextAnchor.UpperLeft);
        costText.horizontalOverflow = HorizontalWrapMode.Wrap;
        upgradeButton = UIFactory.CreateButton(mid, "Upgrade", "UPGRADE", new Color(0.85f, 0.6f, 0.15f), 34);
        UIFactory.TopLeft((RectTransform)upgradeButton.transform, 30, 646, 540, 96);
        upgradeButton.onClick.AddListener(Upgrade);
        hintText = T(mid, "Hint", "", 19, UIFactory.TextDim, 30, 756, 540, 160, TextAnchor.UpperLeft);
        hintText.horizontalOverflow = HorizontalWrapMode.Wrap;

        // ---- chances (right)
        var right = Panel("Chances", 1300, 110, 580, 930, new Color(0.6f, 0.75f, 1f));
        T(right, "RarityHead", "MATERIAL RARITY", 28, UIFactory.Gold, 30, 20, 520, 44, TextAnchor.MiddleLeft, FontStyle.Bold);
        rarityText = T(right, "Rarity", "", 22, UIFactory.TextMain, 30, 74, 520, 470, TextAnchor.UpperLeft);
        rarityText.lineSpacing = 1.35f;
        T(right, "OrbHead", "ORB TYPES", 28, UIFactory.Gold, 30, 560, 520, 44, TextAnchor.MiddleLeft, FontStyle.Bold);
        orbText = T(right, "Orbs", "", 22, UIFactory.TextMain, 30, 612, 520, 300, TextAnchor.UpperLeft);
        orbText.lineSpacing = 1.35f;
        orbText.horizontalOverflow = HorizontalWrapMode.Wrap;

        Refresh();
        TestModePanel.AddButton(transform, Refresh);
    }

    RectTransform Panel(string name, float x, float y, float w, float h, Color outline)
    {
        var p = UIFactory.CreatePanel(root, name, new Color(0.04f, 0.05f, 0.09f, 0.9f), true);
        UIFactory.TopLeft(p.rectTransform, x, y, w, h);
        UIFactory.AddOutline(p, UIFactory.WithAlpha(outline, 0.45f), 2f);
        return p.rectTransform;
    }

    static Text T(RectTransform parent, string name, string text, int size, Color color, float x, float y, float w, float h, TextAnchor anchor, FontStyle style = FontStyle.Normal)
    {
        var t = UIFactory.CreateText(parent, name, text, size, color, anchor, style);
        UIFactory.TopLeft(t.rectTransform, x, y, w, h);
        return t;
    }

    static string Time(int seconds)
    {
        seconds = Mathf.Max(0, seconds);
        int h = seconds / 3600, m = seconds / 60 % 60;
        return h > 0 ? $"{h}h {m:00}m" : $"{m}m {seconds % 60:00}s";
    }

    static string Hours(float hours)
    {
        int h = Mathf.FloorToInt(hours), m = Mathf.RoundToInt((hours - h) * 60f);
        return m == 0 ? $"{h}h" : $"{h}h {m}m";
    }

    void Update()
    {
        tick += UnityEngine.Time.unscaledDeltaTime;
        if (tick < 1f) return;
        tick = 0f;
        RefreshStorage();
    }

    void Refresh()
    {
        var cfg = PlayerProfile.Farm;
        int lv = PlayerProfile.FarmLevel;
        bool maxed = PlayerProfile.FarmMaxed;
        int nx = Mathf.Min(cfg.maxLevel, lv + 1);
        levelText.text = $"FARM  LEVEL {lv}" + (maxed ? "  <size=26>(MAX)</size>" : $"  <size=24><color=#9AA4B5>/ {cfg.maxLevel}</color></size>");

        float[] now = PlayerProfile.FarmRates(lv), next = PlayerProfile.FarmRates(nx); // with the farm buffs
        for (int i = 0; i < 5; i++)
        {
            nowCells[i].text = now[i].ToString("#,0.#");
            nextCells[i].text = maxed ? "-" : next[i] > now[i] ? $"> {next[i]:#,0.#}" : $"<color=#9AA4B5>{next[i]:#,0.#}</color>";
        }
        nowCells[5].text = Hours(PlayerProfile.FarmStorageHours(lv));
        nextCells[5].text = maxed ? "-" : $"> {Hours(PlayerProfile.FarmStorageHours(nx))}";

        int cost = PlayerProfile.FarmUpgradeCost;
        string err = PlayerProfile.CanUpgradeFarm();
        costText.text = maxed ? "The farm is at its max level." : $"Level {lv} > {nx}: <color=#FFD54F><b>{cost:N0} fragments</b></color>  <color=#9AA4B5>(you have {PlayerProfile.Data.fragments:N0})</color>";
        upgradeButton.interactable = err == null;
        UIFactory.ButtonLabel(upgradeButton).text = maxed ? "MAX LEVEL" : $"UPGRADE TO LEVEL {nx}";
        int loc = PlayerProfile.HighestUnlockedLocation;
        hintText.text = $"Fragments come from the farm itself and from every floor win (+{cfg.FragmentsForWin(loc)} per win at LOC {loc}). " +
                        "Upgrading collects the storage first, then raises every line, the storage cap and the chance of rarer materials. " +
                        $"Each level costs {cfg.upgradeCostMultiplier:0.##}x the one before.";
        string buffs = PlayerProfile.FarmBuffSummary();
        hintText.text += string.IsNullOrEmpty(buffs)
            ? "\n<color=#9AA4B5>Farm buffs (BUFFS > Farm): Farmer, Lazy, Hardwork, Reserve, Bargain.</color>"
            : $"\n<color=#9BE37B>Farm buffs: {buffs}.</color>";

        var c = cfg.RarityChances(lv);
        var cn = cfg.RarityChances(nx);
        var sb = new System.Text.StringBuilder();
        for (int t = 0; t <= 6; t++)
        {
            string name = $"<color=#{ColorUtility.ToHtmlStringRGB(CardStats.RarityColor((CardRarity)t))}>{CardStats.RarityName((CardRarity)t)}</color>";
            if (t > 0 && c[t] <= 0f && cn[t] <= 0f) { sb.Append($"{name}   <color=#9AA4B5>opens at level {cfg.RarityUnlockLevel(t)}</color>\n"); continue; }
            sb.Append($"{name}   <b>{c[t]:0.##}%</b>");
            if (!maxed && Mathf.Abs(cn[t] - c[t]) > 0.001f) sb.Append($"   <color=#7CFC6A>> {cn[t]:0.##}%</color>");
            sb.Append('\n');
        }
        rarityText.text = sb.ToString().TrimEnd() + "\n<size=17><color=#9AA4B5>A new rarity opens every " + cfg.rarityUnlockEvery + " levels and reaches its full chance over " + cfg.rarityRampLevels + " levels. Max: Legendary.</color></size>";
        var o = FarmConfig.OrbOdds();
        orbText.text = $"Fusion Orb   <b>{o[0] * 100f:0.##}%</b>\nElement Orb   <b>{o[1] * 100f:0.##}%</b>\nTalent Orb   <b>{o[2] * 100f:0.##}%</b>\n" +
                       "<size=17><color=#9AA4B5>The cheaper an orb is in the shop, the more often the farm makes it.</color></size>";
        RefreshStorage();
    }

    void RefreshStorage()
    {
        fragmentsText.text = $"Fragments: <color=#FFD54F>{PlayerProfile.Data.fragments:N0}</color>";
        int stored = PlayerProfile.FarmStoredSeconds, cap = PlayerProfile.FarmStorageSeconds;
        float fill = PlayerProfile.FarmFill;
        storageFill.rectTransform.sizeDelta = new Vector2(Mathf.Max(0f, 554f * fill), -6f);
        storageFill.color = fill >= 1f ? new Color(0.95f, 0.55f, 0.2f) : new Color(0.35f, 0.85f, 0.45f);
        storageText.text = $"{Time(stored)} / {Time(cap)}";
        fullText.text = fill >= 1f ? "<color=#FFB23D><b>STORAGE FULL</b>: collect to keep producing.</color>" : $"Full in {Time(PlayerProfile.FarmSecondsToFull)}";
        var p = PlayerProfile.FarmPending();
        pendingText.text = $"Fragments   <b>{p[0]:N0}</b>\nGold   <b>{p[1]:N0}</b>\nCard materials   <b>{p[2]:N0}</b>\nOrbs   <b>{p[3]:N0}</b>\nDiamonds   <b>{p[4]:N0}</b>";
        bool any = p[0] + p[1] + p[2] + p[3] + p[4] > 0;
        collectButton.interactable = any;
        string err = PlayerProfile.CanUpgradeFarm();
        if (upgradeButton.interactable != (err == null)) Refresh();
    }

    void Collect()
    {
        var h = PlayerProfile.CollectFarm();
        if (h.Empty) { resultText.text = "Nothing to collect yet."; return; }
        resultText.text = $"<color=#7CFC6A><b>Collected:</b></color> {h.Describe()}" +
                          (h.reservedSeconds > 0 ? $"\n<color=#9BE37B>Reserve: {Time(h.reservedSeconds)} stay in the storage.</color>" : "");
        SfxSynth.Play("coin", 0.8f);
        UIFx.BurstAtPointer(new Color(0.45f, 1f, 0.55f), 1f);
        Refresh();
    }

    void Upgrade()
    {
        string err = PlayerProfile.CanUpgradeFarm();
        if (err != null) { resultText.text = $"<color=#FF6B6B>{err}.</color>"; SfxSynth.Play("fail", 0.6f); return; }
        var h = PlayerProfile.UpgradeFarm();
        if (h == null) { resultText.text = "<color=#FF6B6B>Could not upgrade.</color>"; return; }
        resultText.text = $"<color=#FFD54F><b>FARM LEVEL {PlayerProfile.FarmLevel}!</b></color>" + (h.Empty ? "" : $"\nCollected first: {h.Describe()}");
        SfxSynth.Play("win", 0.7f);
        UIFx.BurstAtPointer(UIFactory.Gold, 1.2f);
        Refresh();
    }
}
