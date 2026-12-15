using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Endless floors (Dec 2026): once every Boss gate / Hidden Location floor is cleared, new ones are made on the fly.
/// Each is 2% stronger than the one before it (the first: 2% above the last designed gate / LOC 20 floor 3) and pays 2% more.
/// Enemies are God cards with a random campaign character's name and picture, a random element and a random active + passive.
/// Everything is seeded by the floor number, so a floor is the same every time it is opened.
/// </summary>
public static class Endless
{
    public const float Growth = 1.02f;

    /// <summary>Power / reward multiplier of the k-th endless floor (k = 1 is the first).</summary>
    public static float Multiplier(int k) => Mathf.Pow(Growth, Mathf.Max(0, k));

    /// <summary>A reward amount x the multiplier; the leftover fraction is a chance for one more.</summary>
    public static int ScaledReward(int amount, float mul)
    {
        if (amount <= 0) return 0;
        float exact = amount * Mathf.Max(0f, mul);
        int n = Mathf.FloorToInt(exact);
        if (Random.value < exact - n) n++;
        return n;
    }

    /// <summary>The same amount as text for the screens (2 decimals when it isn't whole).</summary>
    public static string RewardText(int amount, float mul)
    {
        float exact = amount * mul;
        return Mathf.Approximately(exact, Mathf.Round(exact)) ? Mathf.RoundToInt(exact).ToString("N0") : exact.ToString("0.##");
    }

    static readonly CardElement[] Elements =
        { CardElement.Fire, CardElement.Water, CardElement.Tree, CardElement.Lightning, CardElement.Light, CardElement.Dark, CardElement.Rock };

    static Card RandomCampaignCard(System.Random rng)
    {
        var db = CardDatabase.Instance;
        if (db == null) return null;
        var locs = db.locations.Where(l => l != null && l.floors != null && l.floors.Any(c => c != null)).ToList();
        if (locs.Count == 0) return null;
        var loc = locs[rng.Next(locs.Count)];
        var cards = loc.floors.Where(c => c != null).ToList();
        return cards[rng.Next(cards.Count)];
    }

    static Talent RandomTalent(System.Random rng, bool active)
    {
        var db = CardDatabase.Instance;
        if (db == null) return null;
        var list = db.talents.Where(t => Talent.InRandomPools(t) && t.IsActive == active).OrderBy(t => t.DisplayName).ToList();
        return list.Count == 0 ? null : list[rng.Next(list.Count)];
    }

    // ------------------------------------------------------------------ Boss gates

    static readonly Dictionary<int, BossGate> gates = new Dictionary<int, BossGate>();
    static int gatesFor = -1;

    /// <summary>Endless gate <paramref name="number"/> (above the designed gates), or null.</summary>
    public static BossGate Gate(BossConfig cfg, int number)
    {
        if (cfg == null || cfg.gates.Count == 0 || number <= cfg.gates.Count) return null;
        int designed = cfg.gates.Count;
        if (gatesFor != designed) { gates.Clear(); gatesFor = designed; }
        if (gates.TryGetValue(number, out var g)) return g;
        var last = cfg.gates[designed - 1];
        int k = number - designed;
        float mul = Multiplier(k);
        var rng = new System.Random(number * 7919 + 1013);
        g = last.Clone();
        var card = RandomCampaignCard(rng);
        g.cardKey = card != null ? card.Key : "";
        g.picture = "";
        g.name = card != null ? card.DisplayName : $"Endless Boss {k}";
        g.rarity = CardRarity.God;
        g.element = Elements[rng.Next(Elements.Length)];
        var a = RandomTalent(rng, true);
        var p = RandomTalent(rng, false);
        g.talent = a != null ? a.DisplayName : "";
        g.talent2 = p != null ? p.DisplayName : "";
        // The last designed gate may be below God: carry its real stats over, then +2% per endless gate
        float rarityFix = GameRules.MaxStat(GameRules.Tier(last.rarity)) / (float)Mathf.Max(1, GameRules.MaxStat(GameRules.MaxTier));
        int S(int pct) => Mathf.Max(1, Mathf.RoundToInt(pct * rarityFix * mul));
        g.hpPercent = S(last.hpPercent);
        g.atkPercent = S(last.atkPercent);
        g.defPercent = S(last.defPercent);
        g.spdPercent = S(last.spdPercent);
        gates[number] = g;
        return g;
    }

    public static bool IsEndlessGate(int number) => BossConfig.Current.gates.Count > 0 && number > BossConfig.Current.gates.Count;
    public static int GateIndex(int number) => Mathf.Max(0, number - BossConfig.Current.gates.Count);
    public static float GateMultiplier(int number) => IsEndlessGate(number) ? Multiplier(GateIndex(number)) : 1f;

    // ------------------------------------------------------------------ Hidden Location floors (LOC 21+ = endless)

    public static int DesignedHiddenFloors => GameRules.HiddenLocationCount * GameRules.HiddenFloorsPerLocation;
    public static bool IsEndlessHidden(int location) => location > GameRules.HiddenLocationCount;
    /// <summary>Endless LOC number shown to the player (LOC 21 = ENDLESS 1).</summary>
    public static int HiddenNumber(int location) => location - GameRules.HiddenLocationCount;
    public static int HiddenIndex(int location, int floor) => Mathf.Max(0, PlayerProfile.HiddenIndex(location, floor) - DesignedHiddenFloors);
    public static float HiddenMultiplier(int location, int floor) => IsEndlessHidden(location) ? Multiplier(HiddenIndex(location, floor)) : 1f;

    static readonly Dictionary<int, List<(Card art, TeamMember member)>> floors = new Dictionary<int, List<(Card, TeamMember)>>();

    /// <summary>The 3 enemies of an endless Hidden floor: pictures (for the screens) and fresh team members.</summary>
    public static List<(Card art, TeamMember member)> HiddenFloor(int location, int floor)
    {
        if (!IsEndlessHidden(location)) return null;
        int idx = PlayerProfile.HiddenIndex(location, floor);
        if (!floors.TryGetValue(idx, out var list))
        {
            list = MakeHiddenFloor(location, floor);
            if (list == null) return null;
            floors[idx] = list;
        }
        // members are changed in battle (Prism Shift, 3v3 crit...): hand out copies
        return list.Select(x => (x.art, Copy(x.member))).ToList();
    }

    static List<(Card, TeamMember)> MakeHiddenFloor(int location, int floor)
    {
        var db = CardDatabase.Instance;
        var baseCards = db != null ? db.GetHiddenFloor(GameRules.HiddenLocationCount, GameRules.HiddenFloorsPerLocation) : null;
        if (baseCards == null || baseCards.Count == 0) return null;
        float mul = HiddenMultiplier(location, floor);
        int idx = PlayerProfile.HiddenIndex(location, floor);
        var rng = new System.Random(idx * 104729 + 7);
        var list = new List<(Card, TeamMember)>();
        for (int k = 0; k < 3; k++)
        {
            var b = PlayerProfile.EnemyMember(baseCards[k % baseCards.Count]);
            var src = RandomCampaignCard(rng);
            var element = Elements[rng.Next(Elements.Length)];
            var a = RandomTalent(rng, true);
            var p = RandomTalent(rng, false);
            var art = ScriptableObject.CreateInstance<Card>();
            art.hideFlags = HideFlags.HideAndDontSave;
            art.name = $"Endless_{idx}_{k}";
            art.cardName = src != null ? src.cardName : $"Endless {k + 1}";
            art.anime = src != null ? src.anime : "";
            art.cardImg = src != null ? src.cardImg : null;
            art.imageUrl = src != null ? src.imageUrl : null;
            art.characterId = src != null ? src.characterId : null;
            art.rarity = CardRarity.God;
            art.element = element;
            art.talent = a;
            art.talent2 = p;
            art.power = Mathf.RoundToInt(baseCards[k % baseCards.Count].power * mul);
            var m = new TeamMember
            {
                name = art.DisplayName,
                rarity = CardRarity.God,
                element = element,
                hp = Mathf.Max(1, Mathf.RoundToInt(b.hp * mul)),
                atk = Mathf.Max(1, Mathf.RoundToInt(b.atk * mul)),
                def = Mathf.Max(1, Mathf.RoundToInt(b.def * mul)),
                baseSpeed = Mathf.Max(1, Mathf.RoundToInt(b.baseSpeed * mul)),
                critRate = b.critRate,
                critDamage = b.critDamage,
                evasion = b.evasion,
                art = art,
            };
            if (a != null) m.talents.Add(a);
            if (p != null) m.talents.Add(p);
            list.Add((art, m));
        }
        return list;
    }

    static TeamMember Copy(TeamMember m)
    {
        var c = new TeamMember
        {
            name = m.name, rarity = m.rarity, element = m.element, hp = m.hp, atk = m.atk, def = m.def, baseSpeed = m.baseSpeed,
            critRate = m.critRate, critDamage = m.critDamage, evasion = m.evasion, art = m.art, actionsPerRound = m.actionsPerRound, portrait = m.portrait,
        };
        c.talents.AddRange(m.talents);
        return c;
    }

    /// <summary>The endless Hidden LOCs the list shows: every one up to the next floor to beat (Test Mode: the first 3).</summary>
    public static int LastShownHiddenLocation()
    {
        int cleared = PlayerProfile.Data.hiddenCleared;
        int last = 0;
        if (cleared >= DesignedHiddenFloors) last = (cleared) / GameRules.HiddenFloorsPerLocation + 1; // LOC holding the next floor
        if (PlayerProfile.HiddenTestMode) last = Mathf.Max(last, GameRules.HiddenLocationCount + 3);
        return last;
    }

    /// <summary>The endless Boss gates the list shows: every one up to the next to beat (Test Mode: the first 3).</summary>
    public static int LastShownGate()
    {
        int designed = BossConfig.Current.gates.Count;
        int last = designed;
        if (designed > 0 && PlayerProfile.Data.bossCleared >= designed) last = PlayerProfile.Data.bossCleared + 1;
        if (PlayerProfile.HiddenTestMode && designed > 0) last = Mathf.Max(last, designed + 3);
        return last;
    }
}
