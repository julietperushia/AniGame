using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>Floating tooltip shown while the pointer is over a <see cref="TooltipTrigger"/> (talent and element icons, buffs...).
/// A tooltip whose text names a talent series stays open while the pointer moves into it, so the series name can be
/// hovered too: its rules show in a second tooltip (<see cref="ShowSeries"/>, used by SeriesLinkHover).</summary>
public class UITooltip : MonoBehaviour
{
    const float MaxWidth = 420f;
    const float SeriesMaxWidth = 520f;
    const float Grace = 0.35f; // seconds an interactive tooltip waits for the pointer to come in

    static UITooltip instance, seriesTip;
    RectTransform rect;
    Text text;
    LayoutElement textLayout;
    CanvasGroup group;
    Object owner;
    bool interactive;
    float hideAt = -1f;

    static UITooltip Get(Transform near, bool series = false)
    {
        var existing = series ? seriesTip : instance;
        if (existing != null) return existing;
        var canvas = near != null ? near.GetComponentInParent<Canvas>() : null;
        if (canvas != null) canvas = canvas.rootCanvas;
        if (canvas == null) return null;

        var panel = UIFactory.CreatePanel(canvas.transform, series ? "SeriesTooltip" : "Tooltip", new Color(0.05f, 0.04f, 0.1f, 0.97f), false);
        var rt = panel.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        UIFactory.AddOutline(panel, UIFactory.WithAlpha(series ? new Color(0.85f, 0.75f, 1f) : UIFactory.Accent, 0.9f), 2f);
        var layout = panel.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(16, 16, 12, 12);
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = layout.childForceExpandHeight = false;
        var fitter = panel.gameObject.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        var group = panel.gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.interactable = false;

        var t = UIFactory.CreateText(panel.transform, "Text", "", 20, UIFactory.TextMain, TextAnchor.UpperLeft);
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;

        var tip = panel.gameObject.AddComponent<UITooltip>();
        tip.rect = rt;
        tip.text = t;
        tip.textLayout = t.gameObject.AddComponent<LayoutElement>();
        tip.group = group;
        panel.gameObject.SetActive(false);
        if (series) seriesTip = tip; else instance = tip;
        return tip;
    }

    public static void Show(string message, RectTransform target, Object who)
    {
        if (string.IsNullOrEmpty(message) || target == null) return;
        var corners = new Vector3[4];
        target.GetWorldCorners(corners);
        ShowAt(message, target, (corners[1] + corners[2]) * 0.5f, (corners[0] + corners[3]) * 0.5f, who, false);
    }

    /// <summary>The rules of a talent series, next to the hovered series name (world points above / below it).</summary>
    public static void ShowSeries(string message, Transform near, Vector3 worldTop, Vector3 worldBottom, Object who) =>
        ShowAt(message, near, worldTop, worldBottom, who, true);

    public static void HideSeries(Object who)
    {
        if (seriesTip == null || (who != null && seriesTip.owner != who)) return;
        seriesTip.gameObject.SetActive(false);
        seriesTip.owner = null;
    }

    static void ShowAt(string message, Transform near, Vector3 worldTop, Vector3 worldBottom, Object who, bool series)
    {
        if (string.IsNullOrEmpty(message) || near == null) return;
        var tip = Get(near, series);
        if (tip == null) return;
        if (series && tip.owner == who && tip.gameObject.activeSelf && tip.text.text == message) return; // already shown
        tip.owner = who;
        tip.hideAt = -1f;
        tip.interactive = !series && Talent.HasSeriesLink(message, out _); // stays open so the series name can be hovered
        tip.group.blocksRaycasts = tip.interactive;
        var bg = tip.GetComponent<Graphic>();
        if (bg != null) bg.raycastTarget = tip.interactive; // the pointer can rest on it
        if (!series) HideSeries(null);
        tip.text.text = message;
        tip.textLayout.preferredWidth = -1;
        tip.gameObject.SetActive(true);
        tip.transform.SetAsLastSibling();
        Canvas.ForceUpdateCanvases();
        float maxWidth = series ? SeriesMaxWidth : MaxWidth;
        if (tip.text.preferredWidth > maxWidth) tip.textLayout.preferredWidth = maxWidth;
        LayoutRebuilder.ForceRebuildLayoutImmediate(tip.rect);

        // Above the target (below when there is no room), kept inside the screen.
        var canvasRt = (RectTransform)tip.rect.parent;
        Vector2 top = canvasRt.InverseTransformPoint(worldTop);
        Vector2 bottom = canvasRt.InverseTransformPoint(worldBottom);
        Vector2 size = tip.rect.rect.size;
        Rect bounds = canvasRt.rect;
        bool above = top.y + 12f + size.y < bounds.yMax;
        tip.rect.pivot = new Vector2(0.5f, above ? 0f : 1f);
        Vector2 pos = above ? top + new Vector2(0f, 10f) : bottom - new Vector2(0f, 10f);
        pos.x = Mathf.Clamp(pos.x, bounds.xMin + size.x * 0.5f + 8f, bounds.xMax - size.x * 0.5f - 8f);
        tip.rect.anchoredPosition = pos;
    }

    /// <summary>The pointer left the trigger. An interactive tooltip (it names a series) waits a moment for the pointer to come in.</summary>
    public static void Hide(Object who)
    {
        if (instance == null || (who != null && instance.owner != who)) return;
        if (instance.interactive && instance.gameObject.activeSelf) { instance.hideAt = Time.unscaledTime + Grace; return; }
        HideNow(who);
    }

    /// <summary>Hides at once (the trigger was disabled).</summary>
    public static void HideNow(Object who)
    {
        if (instance == null || (who != null && instance.owner != who)) return;
        instance.gameObject.SetActive(false);
        instance.owner = null;
        instance.hideAt = -1f;
        HideSeries(null);
    }

    void Update()
    {
        if (this != instance || hideAt < 0f) return;
        if (PointerOver(rect)) { hideAt = Time.unscaledTime + Grace; return; } // reading it: stay
        if (Time.unscaledTime >= hideAt) HideNow(null);
    }

    /// <summary>True if the pointer (mouse / touch) is over this rect.</summary>
    public static bool PointerOver(RectTransform r)
    {
        var p = UnityEngine.InputSystem.Pointer.current;
        if (p == null || r == null) return false;
        var canvas = r.GetComponentInParent<Canvas>();
        var cam = canvas != null && canvas.rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.rootCanvas.worldCamera : null;
        return RectTransformUtility.RectangleContainsScreenPoint(r, p.position.ReadValue(), cam);
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
        if (seriesTip == this) seriesTip = null;
    }
}

/// <summary>Tooltip text for talents and elements (names live here, not on the cards).</summary>
public static class IconInfo
{
    public static string Talent(Talent t, CardRarity rarity)
    {
        if (t == null) return "No talent";
        int bonus = Mathf.RoundToInt((GameRules.TalentPower(GameRules.Tier(rarity)) - 1f) * 100f);
        string kind = t.IsActive ? "<color=#6FD3FF>ACTIVE</color>" : "<color=#FFB23D>PASSIVE</color>";
        return $"<b>{t.DisplayName}</b>  {kind}\n{t.DescriptionFor(rarity)}" +
               (bonus > 0 ? $"\n<color=#7CFC6A>Numbers include +{bonus}% from {CardStats.RarityName(rarity)} rarity</color>" : "");
    }

    public static string Element(CardElement e)
    {
        var strong = string.Join(", ", System.Linq.Enumerable.Select(ElementSystem.StrongAgainst(e), ElementSystem.DisplayName));
        return $"<b><color=#{ColorUtility.ToHtmlStringRGB(ElementSystem.GetColor(e))}>{ElementSystem.DisplayName(e)}</color></b>" +
               (strong.Length > 0 ? $"\nStrong vs {strong}" : "");
    }
}

public enum ItemKind { Gold, Diamonds, FusionOrb, ElementOrb, TalentOrb, GodOrb, Stamina, CloneOrb }

/// <summary>Names, icons, colours and hover descriptions for every currency / item.</summary>
public static class ItemInfo
{
    public static string Name(ItemKind k)
    {
        switch (k)
        {
            case ItemKind.Gold: return "Gold";
            case ItemKind.Diamonds: return "Diamonds";
            case ItemKind.FusionOrb: return "Fusion Orb";
            case ItemKind.ElementOrb: return "Element Orb";
            case ItemKind.TalentOrb: return "Talent Orb";
            case ItemKind.GodOrb: return "God Orb";
            case ItemKind.CloneOrb: return "Clone Orb";
            default: return "Stamina";
        }
    }

    public static Sprite Icon(ItemKind k)
    {
        var t = UITheme.Instance;
        if (t == null) return null;
        switch (k)
        {
            case ItemKind.Gold: return t.goldIcon;
            case ItemKind.Diamonds: return t.diamondIcon;
            case ItemKind.FusionOrb: return t.fusionOrbIcon;
            case ItemKind.ElementOrb: return t.elementOrbIcon;
            case ItemKind.TalentOrb: return t.talentOrbIcon;
            case ItemKind.GodOrb: return t.godOrbIcon;
            case ItemKind.CloneOrb: return t.OrbIcon(OrbType.Clone);
            default: return t.staminaIcon;
        }
    }

    public static Color Tint(ItemKind k)
    {
        switch (k)
        {
            case ItemKind.Gold: return UIFactory.Gold;
            case ItemKind.Diamonds: return UIFactory.Hex("6FD3FF");
            case ItemKind.FusionOrb: return UIFactory.Hex("C78BFF");
            case ItemKind.ElementOrb: return UIFactory.Hex("7CFC6A");
            case ItemKind.TalentOrb: return UIFactory.Hex("FFB23D");
            case ItemKind.GodOrb: return UIFactory.Hex("FFE9A3");
            case ItemKind.CloneOrb: return UIFactory.Hex("4FE3E3");
            default: return UIFactory.Hex("8CFF6A");
        }
    }

    public static string Describe(ItemKind k)
    {
        string head = $"<b><color=#{ColorUtility.ToHtmlStringRGB(Tint(k))}>{Name(k)}</color></b>\n";
        switch (k)
        {
            case ItemKind.Gold: return head + "Earned from floor wins (20 x LOC + 5 x floor), gold packs and dismantling.\nSpent on gold packs, the orb shop, stat rerolls, rerolls without an orb and economy/stamina buffs.";
            case ItemKind.Diamonds: return head + "Drop from gold packs (and Treasure Hunter loot). Can't be bought.\nSpent on diamond packs, build slots 2-3 and most buffs.";
            case ItemKind.FusionOrb: return head + $"Needed to fuse cards (1 orb at Common up to 20 at Mythic).\n{GameRules.FusionOrbPrice:N0} gold in the shop, 5% drop from floor wins, also in packs.";
            case ItemKind.ElementOrb: return head + $"Rerolls a card's element. Used before gold; without one a reroll costs {GameRules.ElementOrbPrice:N0} gold.";
            case ItemKind.TalentOrb: return head + $"Rerolls a card's talent. Used before gold; without one a reroll costs {GameRules.TalentOrbPrice:N0} gold.";
            case ItemKind.CloneOrb: return head + $"Copies a card into a new CLONE (same rarity, stats, element, talent).\nClones can battle and be sold for {GameRules.CloneSellValue:N0} gold, nothing else: no rerolls, God Orbs, fusion or materials.\n{GameRules.CloneOrbPrice:N0} gold in the shop.";
            case ItemKind.GodOrb: return head + $"God cards only: {GameRules.GodOrbSuccess * 100f:0}% chance to add +1% to every stat (max +{GameRules.GodOrbMaxStacks}%).\nNever sold: God floor enemies and diamond packs only.";
            default:
                if (!Application.isPlaying) return head + $"Each fight costs {GameRules.StaminaCost}. +{GameRules.BaseStaminaRegen} every 5 minutes, +{GameRules.StaminaNewFloor} for a new floor, full refill when a new LOC unlocks.";
                int s = PlayerProfile.SecondsToNextStamina;
                string next = s > 0 ? $"Next +{PlayerProfile.StaminaPerTick} in {s / 60}:{s % 60:00}." : "Full.";
                return head + $"{PlayerProfile.Data.stamina}/{PlayerProfile.MaxStamina}. Each fight costs {GameRules.StaminaCost}. {next}\n+{GameRules.StaminaNewFloor} for a new floor, full refill when a new LOC unlocks.";
        }
    }

    public static ItemKind? FromReward(RewardType t)
    {
        switch (t)
        {
            case RewardType.Gold: return ItemKind.Gold;
            case RewardType.Diamonds: return ItemKind.Diamonds;
            case RewardType.FusionOrb: return ItemKind.FusionOrb;
            case RewardType.ElementOrb: return ItemKind.ElementOrb;
            case RewardType.TalentOrb: return ItemKind.TalentOrb;
            case RewardType.GodOrb: return ItemKind.GodOrb;
        }
        return null;
    }

    public static ItemKind FromOrb(OrbType t) =>
        t == OrbType.Fusion ? ItemKind.FusionOrb : t == OrbType.Element ? ItemKind.ElementOrb : t == OrbType.Talent ? ItemKind.TalentOrb
        : t == OrbType.Clone ? ItemKind.CloneOrb : ItemKind.GodOrb;

    /// <summary>A reward picture: icon, "+amount" and the item name, with its hover description.</summary>
    public static RectTransform Chip(Transform parent, ItemKind kind, string amount, float size = 150f)
    {
        var panel = UIFactory.CreatePanel(parent, Name(kind), new Color(0.05f, 0.04f, 0.11f, 0.95f), true);
        panel.rectTransform.sizeDelta = new Vector2(size, size * 1.18f);
        UIFactory.AddOutline(panel, UIFactory.WithAlpha(Tint(kind), 0.7f), 2f);
        var glow = UIFactory.CreateImage(panel.transform, "Glow", UIFactory.WithAlpha(Tint(kind), 0.35f), UIFactory.Theme != null ? UIFactory.Theme.glow : null);
        UIFactory.Place(glow.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -size * 0.06f), new Vector2(size * 1.1f, size * 1.1f));
        var icon = UIFactory.CreateImage(panel.transform, "Icon", Color.white, Icon(kind));
        icon.preserveAspect = true;
        UIFactory.Place(icon.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -size * 0.12f), new Vector2(size * 0.56f, size * 0.56f));
        var amt = UIFactory.CreateText(panel.transform, "Amount", amount, Mathf.RoundToInt(size * 0.22f), Tint(kind), TextAnchor.MiddleCenter, FontStyle.Bold);
        UIFactory.Place(amt.rectTransform, new Vector2(0.5f, 0f), new Vector2(0, size * 0.3f), new Vector2(size, size * 0.3f));
        UIFactory.AddShadow(amt, UIFactory.ShadowColor, 2f);
        UIFactory.BestFit(amt, 10);
        var label = UIFactory.CreateText(panel.transform, "Label", Name(kind).ToUpperInvariant(), Mathf.RoundToInt(size * 0.1f), UIFactory.TextDim, TextAnchor.MiddleCenter, FontStyle.Bold);
        UIFactory.Place(label.rectTransform, new Vector2(0.5f, 0f), new Vector2(0, size * 0.08f), new Vector2(size - 8, size * 0.2f));
        UIFactory.BestFit(label, 8);
        TooltipTrigger.Add(panel, Describe(kind));
        return panel.rectTransform;
    }
}
