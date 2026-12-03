using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A wandering NPC of the open world. Everything about it (name, story, look, power, cards) comes from the world
/// seed and its chunk, so it is the same every time; the save only remembers its id once it is beaten.
/// Power grows with the distance from town: it is the LOC its card comes from (1v1) or, for teams, the matching
/// Hidden Location floor (3v3).
/// </summary>
public class NpcInfo
{
    public string id;               // "chunkX,chunkY,index"
    public string name, title;
    public int sheet, character;    // sprite sheet (0-3) and character (0-7) of the Super Retro World pack
    public int power;               // 1..100 (the LOC its 1v1 card comes from)
    public bool team;               // 3v3
    public int loc, floor;          // 1v1: campaign floor; 3v3: Hidden Location floor
    public string[] story;
    public string challenge, tooWeak, winLine, loseLine;
    public Vector2 pos;

    static readonly string[] First = { "Aren", "Bryn", "Cass", "Dorian", "Elra", "Fenn", "Gale", "Hana", "Ivo", "Juno", "Kael", "Lira", "Milo", "Nyra", "Orin", "Pia", "Quill", "Rhea", "Soren", "Tamsin", "Ulric", "Vela", "Wren", "Xan", "Yuki", "Zed", "Mara", "Theo", "Ilse", "Rook", "Sable", "Kit" };
    static readonly string[] Epithet = { "the Bold", "the Quiet", "of the Pines", "the Wanderer", "Swiftblade", "the Collector", "Ironheart", "the Lucky", "of the Old Road", "Stormcaller", "the Patient", "Nightglass" };
    static readonly string[] Origins =
    {
        "I came down from the hills chasing stories of {anime} heroes. Turns out they were true.",
        "My village is far behind me. Since I left, I've trained every single day.",
        "I used to guard the Old Mine. Then the seal cracked and I found {card} wandering out of the dark.",
        "They say the Spire's hundred floors hold every anime hero. I'm collecting them one by one.",
        "I lost a bet to the Fortune Teller and now I owe her a mountain of packs. Duels pay better.",
        "My master said: beat a hundred travellers, then you may come home. You'll be number {num}.",
        "My brother walked into the Hidden Portal years ago. I fight so I'm ready when I follow him.",
        "The road is long and the nights are cold, but a good duel keeps me warm.",
        "I map these lands. Every chunk of grass, every tree. And every challenger.",
        "I was the farm's best scarecrow. Then {card} showed up and taught me to fight.",
    };
    static readonly string[] Pride =
    {
        "Meet my partner, {card}. Nobody from {anime} hits harder.",
        "{card} has never lost a duel on this road.",
        "{card} and I have walked together for years.",
        "Careful. {card} bites.",
    };
    static readonly string[] TeamPride =
    {
        "My team of three fights as one. Can yours?",
        "{card} leads my team, and the other two are worse.",
        "Three cards, one heart. That's how we win.",
    };
    static readonly string[] Challenges = { "Think you can beat me?", "Let's see what your cards can do!", "Show me your strongest build!", "Duel me, traveller!", "Ready when you are." };
    static readonly string[] TooWeak =
    {
        "You don't even have three Mythic cards? Come back when you're stronger.",
        "My team would crush you. Get 3 cards of Mythic rarity or higher first.",
        "You're too weak to face all three of us. Grow stronger, then come back.",
    };
    static readonly string[] Wins = { "I... lost? You're the real deal. These lands are yours now.", "Well fought! Take this, I won't need it anymore.", "Hah, I knew this day would come. Farewell, champion.", "My journey ends here. Yours goes on!" };
    static readonly string[] Loses = { "Ha! Train more and come back.", "Not today, traveller.", "Is that all? Try again any time.", "Close... but no." };

    /// <summary>Rank by power.</summary>
    public static string TitleFor(int power) =>
        power <= 10 ? "Wanderer" : power <= 25 ? "Duelist" : power <= 45 ? "Veteran" : power <= 65 ? "Champion" : power <= 85 ? "Master" : "Legend";

    public static NpcInfo Make(int seed, int cx, int cy, int index, Vector2 pos)
    {
        var db = CardDatabase.Instance;
        if (db == null || db.LocationCount == 0) return null;
        var rng = new WorldGen.Rng(WorldGen.Hash(seed, cx, cy, 100 + index));
        var n = new NpcInfo { id = $"{cx},{cy},{index}", pos = pos };
        float dist = Vector2.Distance(pos, WorldGen.TownCenter) / WorldGen.ChunkSize; // in chunks
        n.power = Mathf.Clamp(Mathf.RoundToInt(1f + Mathf.Max(0f, dist - 1.2f) * 4.2f + rng.Range(-3, 4)), 1, db.LocationCount);
        bool hidden = db.hiddenLocations != null && db.hiddenLocations.Count > 0;
        n.team = hidden && dist >= 3f && rng.Value < 0.28f;
        if (n.team)
        {
            int count = Mathf.Min(GameRules.HiddenLocationCount, db.hiddenLocations.Count);
            n.loc = Mathf.Clamp(1 + Mathf.RoundToInt((n.power - 1) * (count - 1) / Mathf.Max(1f, db.LocationCount - 1f)), 1, count);
            n.floor = rng.Range(1, GameRules.HiddenFloorsPerLocation + 1);
        }
        else
        {
            n.loc = n.power;
            n.floor = rng.Range(1, Mathf.Max(1, db.FloorCount(n.loc)) + 1);
        }
        n.sheet = rng.Range(0, 4);
        n.character = rng.Range(0, 8);
        n.name = rng.Pick(First) + (rng.Value < 0.5f ? " " + rng.Pick(Epithet) : "");
        n.title = TitleFor(n.power);

        var cards = n.Cards;
        var lead = cards.Count > 0 ? cards[0] : null;
        string card = lead != null ? lead.DisplayName : "my card";
        string anime = lead != null && !string.IsNullOrEmpty(lead.anime) ? lead.anime : "faraway";
        string Fill(string s) => s.Replace("{card}", card).Replace("{anime}", anime).Replace("{num}", (rng.Range(12, 99)).ToString());
        n.story = new[] { Fill(rng.Pick(Origins)), Fill(rng.Pick(n.team ? TeamPride : Pride)) };
        n.challenge = rng.Pick(Challenges);
        n.tooWeak = rng.Pick(TooWeak);
        n.winLine = rng.Pick(Wins);
        n.loseLine = rng.Pick(Loses);
        return n;
    }

    /// <summary>The card (1v1) or the team of 3 (3v3) the NPC fights with.</summary>
    public List<Card> Cards
    {
        get
        {
            var db = CardDatabase.Instance;
            var list = new List<Card>();
            if (db == null) return list;
            if (team)
            {
                var t = db.GetHiddenFloor(loc, floor);
                if (t != null) foreach (var c in t) if (c != null) list.Add(c);
            }
            else
            {
                var c = db.GetFloorCard(loc, floor);
                if (c != null) list.Add(c);
            }
            return list;
        }
    }

    public string ModeLabel => team ? "3v3 TEAM" : "1v1 DUEL";
    public bool Defeated => PlayerProfile.IsNpcDefeated(id);
}
