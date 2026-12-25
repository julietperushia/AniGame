using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Alchemy (Dec 2026): a side's pouch in the battle HUD. Three flask slots fill with the ingredients as they come (from the event
/// snapshots, <see cref="BattleEvent.playerPouch"/>), and a brew shows the potion's name above it. Hover: the series' rules.
/// </summary>
public class AlchemyPouchWidget : MonoBehaviour
{
    Image[] slots = new Image[Alchemy.PouchSize];
    Image[] items = new Image[Alchemy.PouchSize];
    Text banner;
    float bannerT = -1f;
    int shown = int.MinValue;
    static readonly Color Teal = new Color(0.3f, 0.82f, 0.66f);

    public static AlchemyPouchWidget Build(RectTransform parent, string name, Vector2 anchor, Vector2 pos, float scale)
    {
        var panel = UIFactory.CreatePanel(parent, name, new Color(0.03f, 0.09f, 0.08f, 0.9f), true);
        var rt = panel.rectTransform;
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = new Vector2(212f, 96f);
        rt.localScale = Vector3.one * scale;
        UIFactory.AddOutline(panel, new Color(Teal.r, Teal.g, Teal.b, 0.9f), 2f);
        var w = panel.gameObject.AddComponent<AlchemyPouchWidget>();
        var cap = UIFactory.CreateText(panel.transform, "Caption", "ALCHEMY", 13, Teal, TextAnchor.UpperCenter, FontStyle.Bold);
        UIFactory.TopStrip(cap.rectTransform, 3, 16, 0, 0);
        cap.raycastTarget = false;
        for (int i = 0; i < Alchemy.PouchSize; i++)
        {
            var slot = UIFactory.CreateImage(panel.transform, "Slot" + i, new Color(Teal.r, Teal.g, Teal.b, 0.55f), CardStatusFx.Get("fx_flask"));
            slot.preserveAspect = true;
            slot.raycastTarget = false;
            UIFactory.Place(slot.rectTransform, new Vector2(0.5f, 0f), new Vector2((i - 1) * 64f, 6f), new Vector2(56f, 64f)); // Place: pivot = anchor (bottom)
            var item = UIFactory.CreateImage(slot.transform, "Item", Color.white, null);
            item.preserveAspect = true;
            item.raycastTarget = false;
            UIFactory.Place(item.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -6f), new Vector2(50f, 50f));
            item.enabled = false;
            w.slots[i] = slot;
            w.items[i] = item;
        }
        w.banner = UIFactory.CreateText(panel.transform, "Banner", "", 22, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
        UIFactory.Place(w.banner.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, 6f), new Vector2(360f, 34f));
        w.banner.rectTransform.pivot = new Vector2(0.5f, 0f); // just above the panel
        UIFactory.AddOutline(w.banner, new Color(0f, 0f, 0f, 0.9f), 2f);
        w.banner.raycastTarget = false;
        w.banner.enabled = false;
        TooltipTrigger.Add(panel, "<b><color=#4DD0A8>ALCHEMY</color></b>  YOUR TEAM's ingredients (3 = a brew).\n\n" + SeriesInfo.Detail(TalentSeries.Alchemy));
        return w;
    }

    static Sprite IngredientSprite(Ingredient i) =>
        CardStatusFx.Get(i == Ingredient.Metalloids ? "fx_ing_metalloids" : i == Ingredient.Minerals ? "fx_ing_minerals" : "fx_ing_pigments");

    public void Set(int packed, bool instant)
    {
        if (packed == shown) return;
        int before = shown == int.MinValue || shown < 0 ? 0 : Alchemy.PackedCount(shown);
        shown = packed;
        int n = Alchemy.PackedCount(packed);
        for (int i = 0; i < items.Length; i++)
        {
            bool on = i < n;
            items[i].enabled = on;
            if (on) items[i].sprite = IngredientSprite(Alchemy.PackedAt(packed, i));
            if (on && i >= before && !instant && gameObject.activeInHierarchy) UIFx.PopScale(items[i].rectTransform, 1.35f, 0.25f);
        }
    }

    /// <summary>A brew: the potion's name over the pouch (code: <see cref="BattleEvent.amount"/> = ingredient x 3 + strength - 1, 9 = Elixir).</summary>
    public void Brewed(int code, bool instant)
    {
        if (instant) return;
        string text;
        Color col;
        if (code >= 9) { text = "ELIXIR!"; col = Teal; }
        else
        {
            var ing = (Ingredient)Mathf.Clamp(code / 3, 0, 2);
            int strength = code % 3 + 1;
            text = (strength == 3 ? "STRONG " : "") + Alchemy.Name(ing).ToUpperInvariant() + " POTION";
            ColorUtility.TryParseHtmlString("#" + Alchemy.Color(ing), out col);
        }
        banner.text = text;
        banner.color = col;
        banner.enabled = true;
        bannerT = 0f;
        if (!Application.isPlaying) return; // previews: the banner only
        foreach (var s in slots) UIFx.PopScale(s.rectTransform, 1.2f, 0.3f);
        SfxSynth.Play("heal", 0.6f);
    }

    void Update()
    {
        if (bannerT < 0f) return;
        bannerT += Time.unscaledDeltaTime * Mathf.Max(0.5f, UIFx.Speed);
        float a = bannerT < 1.3f ? 1f : Mathf.Clamp01(1f - (bannerT - 1.3f) / 0.5f);
        float s = bannerT < 0.18f ? 1f + 0.3f * (1f - bannerT / 0.18f) : 1f;
        var c = banner.color; c.a = a; banner.color = c;
        banner.rectTransform.localScale = new Vector3(s, s, 1f);
        banner.rectTransform.anchoredPosition = new Vector2(0f, 6f + 10f * Mathf.Min(1f, bannerT));
        if (a <= 0f) { bannerT = -1f; banner.enabled = false; }
    }
}

/// <summary>
/// Poker Hand (Dec 2026): a side's hand in the battle HUD: up to 5 mini playing cards (the Joker in purple), the waiting bonus,
/// and the hand's name when it is played. Follows the event snapshots (<see cref="BattleEvent.playerHand"/>).
/// </summary>
public class PokerHandWidget : MonoBehaviour
{
    readonly Image[] cards = new Image[PokerHand.HandSize];
    readonly Text[] ranks = new Text[PokerHand.HandSize];
    readonly Image[] suits = new Image[PokerHand.HandSize];
    Text bonus, banner;
    float bannerT = -1f;
    long shown = long.MinValue;
    int bonusShown = -1;
    static readonly Color Red = new Color(0.94f, 0.33f, 0.31f);
    static readonly string[] SuitSprites = { "fx_suit_s", "fx_suit_h", "fx_suit_d", "fx_suit_c" };

    public static PokerHandWidget Build(RectTransform parent, string name, Vector2 anchor, Vector2 pos, float scale)
    {
        var panel = UIFactory.CreatePanel(parent, name, new Color(0.04f, 0.1f, 0.05f, 0.92f), true);
        var rt = panel.rectTransform;
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = new Vector2(276f, 96f);
        rt.localScale = Vector3.one * scale;
        UIFactory.AddOutline(panel, new Color(Red.r, Red.g, Red.b, 0.9f), 2f);
        var w = panel.gameObject.AddComponent<PokerHandWidget>();
        var cap = UIFactory.CreateText(panel.transform, "Caption", "POKER HAND", 13, Red, TextAnchor.UpperLeft, FontStyle.Bold);
        UIFactory.TopStrip(cap.rectTransform, 3, 16, 10, 0);
        cap.raycastTarget = false;
        w.bonus = UIFactory.CreateText(panel.transform, "Bonus", "", 15, new Color(1f, 0.84f, 0.3f), TextAnchor.UpperRight, FontStyle.Bold);
        UIFactory.TopStrip(w.bonus.rectTransform, 2, 18, 0, 10);
        UIFactory.AddOutline(w.bonus, new Color(0f, 0f, 0f, 0.85f), 1.5f);
        w.bonus.raycastTarget = false;
        for (int i = 0; i < PokerHand.HandSize; i++)
        {
            var card = UIFactory.CreateImage(panel.transform, "Card" + i, new Color(1f, 1f, 1f, 0.12f), CardStatusFx.Get("fx_card"));
            card.raycastTarget = false;
            UIFactory.Place(card.rectTransform, new Vector2(0.5f, 0f), new Vector2((i - 2) * 50f, 8f), new Vector2(44f, 62f));
            var rank = UIFactory.CreateText(card.transform, "Rank", "", 17, Color.black, TextAnchor.UpperLeft, FontStyle.Bold);
            UIFactory.Stretch(rank.rectTransform, 5, 2, 0, 0);
            rank.raycastTarget = false;
            var suit = UIFactory.CreateImage(card.transform, "Suit", Color.black, null);
            suit.preserveAspect = true;
            suit.raycastTarget = false;
            UIFactory.Place(suit.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(3f, -8f), new Vector2(26f, 26f));
            suit.enabled = false;
            w.cards[i] = card;
            w.ranks[i] = rank;
            w.suits[i] = suit;
        }
        w.banner = UIFactory.CreateText(panel.transform, "Banner", "", 22, new Color(1f, 0.84f, 0.3f), TextAnchor.MiddleCenter, FontStyle.Bold);
        UIFactory.Place(w.banner.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, 6f), new Vector2(420f, 34f));
        w.banner.rectTransform.pivot = new Vector2(0.5f, 0f); // just above the panel
        UIFactory.AddOutline(w.banner, new Color(0f, 0f, 0f, 0.9f), 2f);
        w.banner.raycastTarget = false;
        w.banner.enabled = false;
        TooltipTrigger.Add(panel, "<b><color=#EF5350>POKER HAND</color></b>  YOUR TEAM's cards (5 = the hand is played).\n\n" + SeriesInfo.Detail(TalentSeries.PokerHand));
        return w;
    }

    public void Set(long packed, int bonusPercent, bool instant)
    {
        if (bonusPercent != bonusShown)
        {
            bonusShown = bonusPercent;
            bonus.text = bonusPercent > 0 ? $"NEXT HIT +{bonusPercent}%" : "";
        }
        if (packed == shown) return;
        int before = shown == long.MinValue || shown < 0 ? 0 : PokerHand.PackedCount(shown) + (PokerHand.PackedJoker(shown) ? 1 : 0);
        shown = packed;
        int n = Mathf.Min(PokerHand.HandSize, PokerHand.PackedCount(packed));
        bool joker = PokerHand.PackedJoker(packed);
        int total = Mathf.Min(PokerHand.HandSize, n + (joker ? 1 : 0));
        for (int i = 0; i < PokerHand.HandSize; i++)
        {
            bool on = i < total;
            bool isJoker = joker && i == total - 1 && i >= n;
            cards[i].color = on ? Color.white : new Color(1f, 1f, 1f, 0.12f);
            suits[i].enabled = on;
            if (!on) { ranks[i].text = ""; continue; }
            if (isJoker)
            {
                ranks[i].text = "JKR";
                ranks[i].fontSize = 13;
                ranks[i].color = new Color(0.55f, 0.2f, 0.8f);
                suits[i].sprite = CardStatusFx.Get("fx_star");
                suits[i].color = new Color(0.62f, 0.3f, 0.95f);
            }
            else
            {
                int c = PokerHand.PackedCard(packed, i);
                bool red = PokerHand.Suit(c) == 1 || PokerHand.Suit(c) == 2;
                var col = red ? new Color(0.86f, 0.12f, 0.12f) : new Color(0.08f, 0.08f, 0.1f);
                ranks[i].text = PokerHand.RankName(c);
                ranks[i].fontSize = 17;
                ranks[i].color = col;
                suits[i].sprite = CardStatusFx.Get(SuitSprites[Mathf.Clamp(PokerHand.Suit(c), 0, 3)]);
                suits[i].color = col;
            }
            if (i >= before && !instant && gameObject.activeInHierarchy) UIFx.PopScale(cards[i].rectTransform, 1.3f, 0.22f);
        }
    }

    /// <summary>The hand was played: its name pops up over the cards.</summary>
    public void Played(PokerRank rank, bool instant)
    {
        if (instant) return;
        banner.text = $"{PokerHand.HandName(rank)}  x{PokerHand.Score(rank):0.#}";
        banner.color = rank >= PokerRank.FullHouse ? new Color(1f, 0.84f, 0.3f) : rank >= PokerRank.ThreeOfAKind ? new Color(1f, 0.6f, 0.5f) : Color.white;
        banner.enabled = true;
        bannerT = 0f;
        if (!Application.isPlaying) return; // previews: the banner only
        foreach (var c in cards) UIFx.PopScale(c.rectTransform, 1.18f, 0.3f);
        SfxSynth.Play(rank >= PokerRank.FullHouse ? "awaken" : "card_play", 0.7f);
    }

    void Update()
    {
        if (bannerT < 0f) return;
        bannerT += Time.unscaledDeltaTime * Mathf.Max(0.5f, UIFx.Speed);
        float a = bannerT < 1.4f ? 1f : Mathf.Clamp01(1f - (bannerT - 1.4f) / 0.5f);
        float s = bannerT < 0.18f ? 1f + 0.35f * (1f - bannerT / 0.18f) : 1f;
        var c = banner.color; c.a = a; banner.color = c;
        banner.rectTransform.localScale = new Vector3(s, s, 1f);
        banner.rectTransform.anchoredPosition = new Vector2(0f, 6f + 10f * Mathf.Min(1f, bannerT));
        if (a <= 0f) { bannerT = -1f; banner.enabled = false; }
    }
}
