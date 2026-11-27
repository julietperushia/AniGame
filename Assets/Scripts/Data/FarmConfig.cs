using System;
using UnityEngine;

/// <summary>
/// The resource farm (user design, 27 Nov 2026): one level, upgraded with fragments; produces fragments, gold, card
/// materials, orbs and diamonds every hour into a storage that fills up. Every number is editable in Test Mode > FARM SETTINGS
/// (Assets/Resources/Config/farm.json).
/// </summary>
[Serializable]
public class FarmConfig
{
    public const string FileName = "farm";

    [Header("Per hour (level 1 + per level)")]
    public int fragmentsBase = 10;
    public int fragmentsPerLevel = 10;
    public int goldBase = 100;
    public int goldPerLevel = 150;
    [Tooltip("Card materials per hour at level 1, +1 every N levels (1 at L1, 2 at L3, 3 at L5...).")]
    public int materialsBase = 1;
    public int materialsEveryLevels = 2;
    [Tooltip("Orbs per hour at level 1, +1 every N levels (1 at L1, 2 at L4, 3 at L7...).")]
    public int orbsBase = 1;
    public int orbsEveryLevels = 3;
    public int diamondsBase = 1;
    public int diamondsEveryLevels = 2;

    [Header("Storage")]
    public float storageHoursBase = 4f;
    public float storageHoursPerLevel = 0.5f;

    [Header("Card material rarity")]
    [Tooltip("A new rarity opens every N levels: Uncommon at level 1+N, Rare at 1+2N... up to Legendary.")]
    public int rarityUnlockEvery = 4;
    [Tooltip("Levels for a newly opened rarity to reach its full chance (it gains a share every level).")]
    public int rarityRampLevels = 4;
    [Tooltip("Full chance in % of Uncommon, Rare, Super Rare, Ultra Rare, Epic, Legendary. Common is what is left.")]
    public float[] rarityMaxChance = { 10f, 8f, 5f, 3f, 1.5f, 0.5f };

    [Header("Upgrades")]
    public int upgradeCostBase = 10;
    public float upgradeCostMultiplier = 2f;
    public int maxLevel = 30;

    [Header("Fragments from floor wins")]
    public int fragmentsPerWinBase = 2;
    [Tooltip("Extra fragments per win for each LOC (0.1 = +1 every 10 LOCs).")]
    public float fragmentsPerWinPerLoc = 0.1f;

    static FarmConfig current;
    public static FarmConfig Current
    {
        get
        {
            if (current == null) { current = JsonConfig.Load(FileName, () => new FarmConfig()); current.Fix(); }
            return current;
        }
    }
    public static void Reload() => current = null;
    public static string SaveCurrent() => JsonConfig.Save(FileName, Current);

    public void Fix()
    {
        if (rarityMaxChance == null || rarityMaxChance.Length < 6) rarityMaxChance = new[] { 10f, 8f, 5f, 3f, 1.5f, 0.5f };
        materialsEveryLevels = Mathf.Max(1, materialsEveryLevels);
        orbsEveryLevels = Mathf.Max(1, orbsEveryLevels);
        diamondsEveryLevels = Mathf.Max(1, diamondsEveryLevels);
        rarityUnlockEvery = Mathf.Max(1, rarityUnlockEvery);
        rarityRampLevels = Mathf.Max(1, rarityRampLevels);
        maxLevel = Mathf.Max(1, maxLevel);
    }

    // ------------------------------------------------------------------ production at a level

    static int L(int level) => Mathf.Max(1, level) - 1; // levels above 1
    public int FragmentsPerHour(int level) => Mathf.Max(0, fragmentsBase + fragmentsPerLevel * L(level));
    public int GoldPerHour(int level) => Mathf.Max(0, goldBase + goldPerLevel * L(level));
    public int MaterialsPerHour(int level) => Mathf.Max(0, materialsBase + L(level) / materialsEveryLevels);
    public int OrbsPerHour(int level) => Mathf.Max(0, orbsBase + L(level) / orbsEveryLevels);
    public int DiamondsPerHour(int level) => Mathf.Max(0, diamondsBase + L(level) / diamondsEveryLevels);
    public float StorageHours(int level) => Mathf.Max(0.5f, storageHoursBase + storageHoursPerLevel * L(level));

    /// <summary>Fragments to go from this level to the next (int.MaxValue when it gets too big).</summary>
    public int UpgradeCost(int level)
    {
        double c = upgradeCostBase * Math.Pow(Math.Max(1f, upgradeCostMultiplier), L(level));
        return c >= int.MaxValue ? int.MaxValue : Mathf.Max(1, (int)Math.Round(c));
    }

    /// <summary>The level at which a rarity (1 = Uncommon ... 6 = Legendary) starts to drop.</summary>
    public int RarityUnlockLevel(int tier) => 1 + rarityUnlockEvery * tier;

    /// <summary>Chance in % for each rarity from Common (0) to Legendary (6) at a level.</summary>
    public float[] RarityChances(int level)
    {
        var c = new float[7];
        float rest = 100f;
        for (int t = 1; t <= 6; t++)
        {
            int unlock = RarityUnlockLevel(t);
            if (level < unlock) continue;
            float share = Mathf.Clamp01((level - unlock + 1) / (float)rarityRampLevels);
            c[t] = Mathf.Max(0f, rarityMaxChance[t - 1]) * share;
            rest -= c[t];
        }
        c[0] = Mathf.Max(0f, rest);
        return c;
    }

    /// <summary>Orb type odds (Fusion, Element, Talent): the cheaper the orb in the shop, the more often (weight = 1 / price).</summary>
    public static float[] OrbOdds()
    {
        float f = 1f / Mathf.Max(1, GameRules.FusionOrbPrice), e = 1f / Mathf.Max(1, GameRules.ElementOrbPrice), t = 1f / Mathf.Max(1, GameRules.TalentOrbPrice);
        float sum = f + e + t;
        return new[] { f / sum, e / sum, t / sum };
    }

    public int FragmentsForWin(int location) => Mathf.Max(0, Mathf.RoundToInt(fragmentsPerWinBase + fragmentsPerWinPerLoc * Mathf.Max(1, location)));
}
