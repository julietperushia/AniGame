using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>What one farm collection gave.</summary>
public class FarmHarvest
{
    public int fragments, gold, diamonds;
    public readonly int[] orbs = new int[3]; // Fusion, Element, Talent
    public readonly int[] materials = new int[GameRules.MaxTier + 1]; // card materials by rarity tier
    public float hours;
    /// <summary>Reserve buff: farm seconds put back into the storage after this collection.</summary>
    public int reservedSeconds;
    public bool Empty => fragments + gold + diamonds + orbs.Sum() + materials.Sum() == 0;

    public string Describe()
    {
        var parts = new List<string>();
        if (fragments > 0) parts.Add($"{fragments:N0} Fragments");
        if (gold > 0) parts.Add($"{gold:N0} Gold");
        if (diamonds > 0) parts.Add($"{diamonds:N0} Diamonds");
        string[] orbNames = { "Fusion", "Element", "Talent" };
        for (int i = 0; i < 3; i++) if (orbs[i] > 0) parts.Add($"{orbs[i]} {orbNames[i]} Orb{(orbs[i] == 1 ? "" : "s")}");
        for (int t = materials.Length - 1; t >= 0; t--)
            if (materials[t] > 0) parts.Add($"{materials[t]} {PlayerProfile.MaterialName(t)}{(materials[t] == 1 ? "" : "s")}");
        return parts.Count == 0 ? "nothing yet" : string.Join(", ", parts);
    }
}

/// <summary>The resource farm: production over time into a storage, collecting, and upgrades paid with fragments.</summary>
public static partial class PlayerProfile
{
    public static FarmConfig Farm => FarmConfig.Current;
    public static int FarmLevel => Mathf.Clamp(Data.farmLevel, 1, Farm.maxLevel);
    public static bool FarmMaxed => FarmLevel >= Farm.maxLevel;
    // ---- farm buffs (Buffs.cs): Farmer, Lazy, Hardwork, Reserve, Bargain
    public static float FarmFragmentMultiplier => Has(Buffs.Farmer) ? 1f + Buffs.FarmerBonus : 1f;
    public static float FarmStorageMultiplier => Has(Buffs.Lazy) ? 1f + Buffs.LazyStorage : 1f;
    /// <summary>Farm seconds per real second (Hardwork: 1.1).</summary>
    public static float FarmSpeed => Has(Buffs.Hardwork) ? 1f + Buffs.HardworkSpeed : 1f;
    public static float FarmReserveShare => Has(Buffs.Reserve) ? Buffs.ReserveShare : 0f;
    public static float FarmUpgradeDiscount => Has(Buffs.Bargain) ? Buffs.BargainDiscount : 0f;

    /// <summary>Storage cap in hours of farm time at a level (with Lazy).</summary>
    public static float FarmStorageHours(int level) => Farm.StorageHours(level) * FarmStorageMultiplier;

    /// <summary>Production per hour of farm time (fragments, gold, card materials, orbs, diamonds), with Farmer.</summary>
    public static float[] FarmRates(int level) => new float[]
    {
        Farm.FragmentsPerHour(level) * FarmFragmentMultiplier, Farm.GoldPerHour(level), Farm.MaterialsPerHour(level), Farm.OrbsPerHour(level), Farm.DiamondsPerHour(level),
    };

    public static int FarmStorageSeconds => Mathf.RoundToInt(FarmStorageHours(FarmLevel) * 3600f);

    /// <summary>Seconds of farm time waiting in the storage (real time x FarmSpeed, stops at the cap).</summary>
    public static int FarmStoredSeconds => (int)System.Math.Max(0L, System.Math.Min((long)((Now - Data.farmLastCollect) * (double)FarmSpeed), FarmStorageSeconds));

    /// <summary>Real seconds until the storage is full.</summary>
    public static int FarmSecondsToFull => Mathf.CeilToInt(Mathf.Max(0, FarmStorageSeconds - FarmStoredSeconds) / FarmSpeed);
    public static bool FarmFull => FarmStoredSeconds >= FarmStorageSeconds;
    public static float FarmFill => FarmStorageSeconds <= 0 ? 0f : FarmStoredSeconds / (float)FarmStorageSeconds;

    /// <summary>Amounts waiting (fragments, gold, card materials, orbs, diamonds), with the fractions carried from before.</summary>
    public static int[] FarmPending()
    {
        float h = FarmStoredSeconds / 3600f;
        int lv = FarmLevel;
        float[] rate = FarmRates(lv);
        var r = new int[5];
        for (int i = 0; i < 5; i++) r[i] = Mathf.FloorToInt(rate[i] * h + Data.farmCarry[i] + 0.0001f);
        return r;
    }

    /// <summary>Takes everything in the storage. Card materials roll their rarity at the current level; orbs roll Fusion / Element / Talent by price.</summary>
    public static FarmHarvest CollectFarm(bool save = true)
    {
        var res = new FarmHarvest();
        long now = Now;
        int stored = FarmStoredSeconds;
        float h = stored / 3600f;
        res.hours = h;
        int lv = FarmLevel;
        float[] rate = FarmRates(lv);
        var n = new int[5];
        for (int i = 0; i < 5; i++)
        {
            float total = rate[i] * h + Data.farmCarry[i];
            n[i] = Mathf.FloorToInt(total + 0.0001f);
            Data.farmCarry[i] = Mathf.Max(0f, total - n[i]);
        }
        // Reserve: part of the collected time goes straight back into the storage (as real seconds already passed)
        res.reservedSeconds = Mathf.RoundToInt(stored * FarmReserveShare);
        Data.farmLastCollect = now - (long)(res.reservedSeconds / (double)FarmSpeed);

        if (n[0] > 0) { Data.fragments += n[0]; res.fragments = n[0]; }
        if (n[1] > 0) res.gold = EarnGold(n[1]);
        var chances = Farm.RarityChances(lv);
        if (Data.materials == null || Data.materials.Length < GameRules.MaxTier + 1) System.Array.Resize(ref Data.materials, GameRules.MaxTier + 1);
        for (int i = 0; i < n[2]; i++)
        {
            int t = (int)RollFarmRarity(chances);
            Data.materials[t]++;
            res.materials[t]++;
        }
        var odds = FarmConfig.OrbOdds();
        for (int i = 0; i < n[3]; i++)
        {
            float roll = Random.value;
            int k = roll < odds[0] ? 0 : roll < odds[0] + odds[1] ? 1 : 2;
            res.orbs[k]++;
        }
        if (res.orbs[0] > 0) AddOrbs(OrbType.Fusion, res.orbs[0]);
        if (res.orbs[1] > 0) AddOrbs(OrbType.Element, res.orbs[1]);
        if (res.orbs[2] > 0) AddOrbs(OrbType.Talent, res.orbs[2]);
        if (n[4] > 0) { Data.diamonds += n[4]; res.diamonds = n[4]; }
        if (!res.Empty) Data.farmCollects++;
        if (save) Save();
        return res;
    }

    static CardRarity RollFarmRarity(float[] chances)
    {
        float roll = Random.value * 100f, acc = 0f;
        for (int t = chances.Length - 1; t >= 1; t--)
        {
            acc += chances[t];
            if (roll < acc) return (CardRarity)t;
        }
        return CardRarity.Common;
    }

    /// <summary>Fragments for the next level (Bargain: -20%).</summary>
    public static int FarmUpgradeCost => Mathf.Max(1, Mathf.RoundToInt(Farm.UpgradeCost(FarmLevel) * (1f - FarmUpgradeDiscount)));

    /// <summary>The farm buffs you own, for the farm screen ("Farmer +15% fragments, ...").</summary>
    public static string FarmBuffSummary()
    {
        var parts = new List<string>();
        if (Has(Buffs.Farmer)) parts.Add($"Farmer +{Buffs.FarmerBonus * 100f:0}% fragments");
        if (Has(Buffs.Lazy)) parts.Add($"Lazy +{Buffs.LazyStorage * 100f:0}% storage");
        if (Has(Buffs.Hardwork)) parts.Add($"Hardwork time x{1f + Buffs.HardworkSpeed:0.##}");
        if (Has(Buffs.Reserve)) parts.Add($"Reserve {Buffs.ReserveShare * 100f:0}% back to storage");
        if (Has(Buffs.Bargain)) parts.Add($"Bargain -{Buffs.BargainDiscount * 100f:0}% upgrade cost");
        return string.Join(", ", parts);
    }

    /// <summary>Why the farm can't be upgraded now (null = it can).</summary>
    public static string CanUpgradeFarm()
    {
        if (FarmMaxed) return $"The farm is at the max level ({Farm.maxLevel})";
        if (Data.fragments < FarmUpgradeCost) return $"Needs {FarmUpgradeCost:N0} fragments (you have {Data.fragments:N0})";
        return null;
    }

    /// <summary>Collects what is stored (at the old level), pays the fragments and raises the level. Returns the harvest, or null if it can't.</summary>
    public static FarmHarvest UpgradeFarm()
    {
        if (CanUpgradeFarm() != null) return null;
        int cost = FarmUpgradeCost;
        var harvest = CollectFarm(false);
        if (Data.fragments < cost) { Save(); return null; } // can't happen, but never go below zero
        Data.fragments -= cost;
        Data.farmLevel = FarmLevel + 1;
        Save();
        return harvest;
    }

    /// <summary>Test Mode: pretends the farm has been producing for this many more hours.</summary>
    public static void AddFarmHours(float hours)
    {
        Data.farmLastCollect -= (long)(hours * 3600f);
        Save();
    }
}
