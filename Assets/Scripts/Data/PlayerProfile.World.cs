using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// The open world: the save keeps the world seed (the whole map comes from it) and the ids of beaten NPCs.
/// NPC fights are free, can be retried, never touch campaign progress, and pay once (scaled with the NPC's power).
/// </summary>
public static partial class PlayerProfile
{
    static HashSet<string> defeatedCache;
    static List<string> defeatedSource;   // the list the cache was made from (a reset / import brings a new one)

    /// <summary>The world seed of this save (made once, kept in exports).</summary>
    public static int WorldSeed
    {
        get
        {
            if (Data.worldSeed == 0) { Data.worldSeed = new System.Random().Next(1, int.MaxValue); Save(); }
            return Data.worldSeed;
        }
    }

    public static bool IsNpcDefeated(string id)
    {
        if (string.IsNullOrEmpty(id)) return false;
        if (defeatedCache == null || defeatedSource != Data.npcDefeated || defeatedCache.Count != (Data.npcDefeated?.Count ?? 0))
        {
            defeatedSource = Data.npcDefeated;
            defeatedCache = new HashSet<string>(Data.npcDefeated ?? new List<string>());
        }
        return defeatedCache.Contains(id);
    }

    public static int NpcsDefeated => Data.npcDefeated?.Count ?? 0;

    /// <summary>Why a 3v3 NPC won't fight (null = ok): 3 Mythic+ cards (the Hidden Location rule) and 3 filled slots.</summary>
    public static string NpcTeamProblem() => HiddenTeamProblem();

    public static CardRuntime NpcTeamRuntime(NpcInfo npc) => npc != null && npc.team ? HiddenEnemyRuntime(npc.loc, npc.floor) : null;

    // ---- traveller rewards. Travellers never run out and their fights are free, so they pay about what a replay
    // pays: 1v1 = a campaign floor win, 3v3 = a Hidden Location replay. Tune the numbers here.
    public const int NpcFusionOrbs = 1;
    public const float NpcOrbChance = 0.10f;        // Element Orb and Talent Orb, each
    public const float NpcTeamCardChance = 0.05f;   // 3v3 card drop (1v1 = the normal floor chance)
    public const int NpcDiamondLocStep = 25;        // 1v1: 1 diamond per 25 LOC (1-4)

    /// <summary>Gold before Golden Touch: 1v1 = floor gold, 3v3 = Hidden Location replay gold (25%).</summary>
    public static int NpcGold(NpcInfo npc) => npc == null ? 0 : npc.team ? GameRules.HiddenGold(npc.loc, npc.floor, false) : GameRules.FloorGold(npc.loc, npc.floor);

    /// <summary>1v1: 1 per 25 LOC (1-4); 3v3: 1 + Hidden LOC / 4 (1-6).</summary>
    public static int NpcDiamonds(NpcInfo npc) => npc == null ? 0 : npc.team ? 1 + npc.loc / 4 : Mathf.Max(1, Mathf.CeilToInt(npc.loc / (float)NpcDiamondLocStep));

    /// <summary>Chance to get a card: 1v1 = the floor chance (with Hunter's Instinct), 3v3 = 5%.</summary>
    public static float NpcCardChance(NpcInfo npc, Card best) => best == null || best.rarity == CardRarity.God ? 0f : npc.team ? NpcTeamCardChance : CardDropChance(best);

    /// <summary>The reward line of the dialog (before the fight).</summary>
    public static string NpcRewardPreview(NpcInfo npc)
    {
        if (npc == null) return "";
        var best = npc.Cards.Where(c => c != null).OrderByDescending(c => (int)c.rarity).FirstOrDefault();
        int d = NpcDiamonds(npc);
        return $"~{NpcGold(npc):N0} gold, {d} diamond{(d > 1 ? "s" : "")}, {NpcFusionOrbs} Fusion Orb, {NpcOrbChance * 100f:0}% Element / {NpcOrbChance * 100f:0}% Talent Orb, {NpcCardChance(npc, best) * 100f:0.#}% card chance";
    }

    /// <summary>Beat an NPC: rewards (once), the NPC is gone for good.</summary>
    public static BattleRewards ApplyNpcVictory(NpcInfo npc, float auraMul = 1f)
    {
        var r = new BattleRewards { victory = true, firstClear = true };
        if (npc == null) return r;
        if (IsNpcDefeated(npc.id)) { r.notes.Add("Already beaten: no reward."); return r; }
        var cards = npc.Cards;
        r.gold = EarnGold(NpcGold(npc));
        r.diamonds = NpcDiamonds(npc);
        r.fusionOrbs = NpcFusionOrbs;
        if (Random.value < NpcOrbChance) r.elementOrbs = 1;
        if (Random.value < NpcOrbChance) r.talentOrbs = 1;
        Data.diamonds += r.diamonds;
        Data.fusionOrbs += r.fusionOrbs;
        Data.elementOrbs += r.elementOrbs;
        Data.talentOrbs += r.talentOrbs;
        r.lines.Add($"+{r.gold:N0} Gold");
        r.lines.Add($"+{r.diamonds} Diamond" + (r.diamonds > 1 ? "s" : ""));
        r.lines.Add($"+{r.fusionOrbs} Fusion Orb" + (r.fusionOrbs > 1 ? "s" : ""));
        if (r.elementOrbs > 0) r.lines.Add("+1 Element Orb");
        if (r.talentOrbs > 0) r.lines.Add("+1 Talent Orb");

        // card drop: your hero at the rarity of the NPC's (strongest) card
        var best = cards.Where(c => c != null).OrderByDescending(c => (int)c.rarity).FirstOrDefault();
        float chance = NpcCardChance(npc, best);
        if (best != null && chance > 0f && Random.value < chance)
        {
            var rarity = ObtainedRarity(best.rarity, out bool upgraded);
            r.droppedCard = AddCard(rarity, RandomBuild(rarity, best.talent != null ? best.talent.DisplayName : null, best.element, best.talent2 != null ? best.talent2.DisplayName : null));
            r.rareEncounter = upgraded;
            if (ShouldAutoExchange(r.droppedCard))
            {
                ExchangeCard(r.droppedCard, false);
                r.notes.Add($"Auto exchange: the card became 1 {MaterialName(r.droppedCard.Tier)}");
            }
            r.lines.Add($"CARD DROP: {CharacterName} ({CardStats.RarityName(rarity)})");
        }
        if (best != null && best.rarity == CardRarity.God && Random.value < GameRules.GodOrbEnemyDrop)
        {
            Data.godOrbs++;
            r.godOrbs++;
            r.lines.Add("+1 GOD ORB!");
        }

        AuraRewards(r, auraMul);
        if (Data.npcDefeated == null) Data.npcDefeated = new List<string>();
        Data.npcDefeated.Add(npc.id);
        defeatedCache = null;
        r.notes.Add($"{npc.name}: \"{npc.winLine}\"");
        r.notes.Add($"{npc.name} leaves for good.");
        Save();
        return r;
    }
}
