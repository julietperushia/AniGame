#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

/// <summary>
/// Editor-only checks of the unique-cards save model, the old-save migration and the Clone Orb, run on a FAKE save
/// (dev bridge: uniquetest). The real save is swapped out for the test and nothing is written to disk.
/// </summary>
public static partial class PlayerProfile
{
    /// <summary>Set by the dev tests: Save() writes nothing.</summary>
    static bool dryRun;

    public static string DevTestUniqueCards()
    {
        var realData = data;
        var realWarning = LoadWarning;
        var sb = new StringBuilder();
        int fails = 0, checks = 0;
        void Check(bool ok, string what)
        {
            checks++;
            sb.AppendLine((ok ? "  ok    " : "  FAIL  ") + what);
            if (!ok) fails++;
        }
        BuildData B(int v, string name = "") => new BuildData { hp = v, atk = v, def = v, spd = v, talent = "Momentum", name = name };

        dryRun = true;
        try
        {
            // An old save: card #1 in slots 1 and 2 with two different builds, card #2 in slot 3
            var fake = new SaveData { cloneOrbs = 2, nextUid = 3, activeSlot = 0 };
            fake.cards = new List<CardInstance>
            {
                new CardInstance { uid = 1, key = PlayerCardKey, rarity = CardRarity.Rare, build = B(1, "drop"), godBonus = 3 },
                new CardInstance { uid = 2, key = PlayerCardKey, rarity = CardRarity.Epic, build = B(2) },
            };
            fake.slots = new List<BuildSlot>
            {
                new BuildSlot { unlocked = true, cardUid = 1, build = B(5, "slotA") },
                new BuildSlot { unlocked = true, cardUid = 1, build = B(7, "slotB") },
                new BuildSlot { unlocked = true, cardUid = 2, build = B(9) },
            };
            data = fake;
            LoadWarning = null;
            Validate();
            var a = FindCard(1);
            var b = FindCard(2);
            var c = FindCard(data.slots[1].cardUid);
            Check(a.build.hp == 5 && a.build.name == "slotA", "migration: slot 1's build became card #1's build");
            Check(data.slots[0].build == a.build, "migration: slot 1 shares the card's build object");
            Check(c != null && c != a && c.clone && c.build.hp == 7 && c.rarity == CardRarity.Rare && c.godBonus == 3, "migration: slot 2 got a free clone with its old build");
            Check(data.cards.Count == 3, "migration: exactly one clone made");
            Check(b.build.hp == 9 && data.slots[2].build == b.build, "migration: slot 3 (other card) adopted its build");
            Check(!string.IsNullOrEmpty(LoadWarning) && LoadWarning.Contains("1 slot"), "migration: the player is told about the clone");
            Check(data.uniqueCardsMigrated, "migration: flag set");
            Validate();
            Check(data.cards.Count == 3, "migration: runs only once");

            // Clone Orb
            string err = CloneCard(a, out var copy);
            Check(err == null && copy != null && copy.clone && copy.build != a.build && copy.build.hp == a.build.hp && data.cloneOrbs == 1, "CLONE copies the build (own object) and uses 1 orb");
            Check(RerollStats(copy, copy.build, out _) != null, "clones can't reroll stats");
            Check(RerollElement(copy, copy.build, out _) != null && RerollTalent(copy, copy.build, out _) != null, "clones can't reroll element / talent");
            Check(CanDismantle(copy) != null && CanExchange(copy) != null, "clones can't be dismantled or exchanged");
            Check(CanFuse(copy, new List<CardInstance>(), 0) != null, "clones can't be fused");
            Check(!FodderCandidates(a).Contains(copy), "clones are never fodder");
            Check(KeepBuild(copy, B(30)) != null && copy.build.hp == 5, "clones can't keep a new build");
            Check(IsProtected(copy), "clones are protected from auto exchange / merge");

            // KEEP a reroll on the original: its slot follows, name and picture stay
            Check(KeepBuild(a, B(11, "roll")) == null && a.build.hp == 11 && a.build.name == "slotA" && data.slots[0].build == a.build, "KEEP: build changes, name kept, slot follows");
            Check(copy.build.hp == 5, "KEEP: the clone keeps the old build");

            // One card, one slot
            data.activeSlot = 0;
            Check(SaveToSlot(2, a, a.build) == null && data.slots[2].cardUid == 1 && data.slots[0].cardUid == 0 && data.activeSlot == 2, "PUT IN S3 moves the card (and the MAIN mark)");
            Check(SlotOf(2) == -1 && FindCard(2) != null, "card #2 left slot 3 but stays in the collection");
            Check(SaveToSlot(0, a, B(13)) == null && a.build.hp == 13 && SlotOf(1) == 0 && data.slots[2].cardUid == 0, "KEEP > S1 keeps the roll and moves the card");

            // Selling
            Check(CanSellClone(c) != null, "a slotted clone can't be sold");
            int gold = data.gold;
            Check(SellClone(copy, out int got) == null && got == GameRules.CloneSellValue && data.gold == gold + GameRules.CloneSellValue && FindCard(copy.uid) == null, $"SELL gives {GameRules.CloneSellValue:N0} gold and removes the clone");
            Check(CanSellClone(a) != null, "originals can't be sold as clones");

            // Shop
            data.gold = GameRules.CloneOrbPrice;
            data.buffs.Clear();
            Check(BuyOrbs(OrbType.Clone, 1) == null && data.cloneOrbs == 2 && data.gold == 0, $"the shop sells a Clone Orb for {GameRules.CloneOrbPrice:N0}");
        }
        catch (System.Exception ex)
        {
            fails++;
            sb.AppendLine("  EXCEPTION " + ex);
        }
        finally
        {
            data = realData;
            LoadWarning = realWarning;
            dryRun = false;
        }

        // The new stat rolls: range and bell curve
        var rng = new System.Random(12345);
        const int n = 200000;
        foreach (int tier in new[] { 0, 4, GameRules.MaxTier })
        {
            int dev = GameRules.MaxDeviation(tier), top = 0, half = 0, outOfRange = 0;
            long sum = 0;
            for (int i = 0; i < n; i++)
            {
                int r = GameRules.BellRoll(tier, rng.Next);
                sum += r;
                if (r < -dev || r > dev) outOfRange++;
                if (r >= dev * 0.8f) top++;
                if (r >= dev * 0.5f) half++;
            }
            sb.AppendLine($"  rolls {CardStats.RarityName((CardRarity)tier)} (+-{dev}): mean {sum / (float)n:0.00}, >= +{Mathf.CeilToInt(dev * 0.5f)}: {half * 100f / n:0.0}%, >= +{Mathf.CeilToInt(dev * 0.8f)}: {top * 100f / n:0.00}%, out of range: {outOfRange}");
            checks++;
            if (outOfRange > 0) fails++;
        }
        return $"uniquetest: {(fails == 0 ? "ALL OK" : fails + " FAILED")} ({checks} checks, fake save, nothing written)\n" + sb.ToString().TrimEnd();
    }
}
#endif
