using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>One tutorial's one-time reward (given when its tour is finished the first time).</summary>
[Serializable]
public class TutorialReward
{
    public string id = "";
    public Prize prize = new Prize(PrizeType.Gold, 500);
    public TutorialReward() { }
    public TutorialReward(string id, Prize prize) { this.id = id; this.prize = prize; }
}

/// <summary>Tutorial settings edited in Test Mode > TUTORIAL REWARDS (Assets/Resources/Config/tutorials.json).</summary>
[Serializable]
public class TutorialConfig
{
    public const string FileName = "tutorials";
    [Tooltip("The first time a player opens a screen, offer its tour (START TOUR / NOT NOW).")]
    public bool offerOnFirstVisit = true;
    public List<TutorialReward> rewards = new List<TutorialReward>();

    static TutorialConfig current;
    public static TutorialConfig Current
    {
        get
        {
            if (current == null) { current = JsonConfig.Load(FileName, Defaults); current.FillMissing(); }
            return current;
        }
    }
    public static void Reload() => current = null;
    public static string SaveCurrent() => JsonConfig.Save(FileName, Current);

    /// <summary>The reward of a tutorial (null = none).</summary>
    public Prize RewardFor(string id)
    {
        var r = rewards.FirstOrDefault(x => x != null && x.id == id);
        return r != null && r.prize != null && r.prize.amount > 0 ? r.prize : null;
    }

    /// <summary>Adds a default reward line for every tutorial the file doesn't list yet (new tutorials in an update).</summary>
    public void FillMissing()
    {
        if (rewards == null) rewards = new List<TutorialReward>();
        var defaults = Defaults();
        foreach (var d in defaults.rewards)
            if (!rewards.Any(r => r != null && r.id == d.id)) rewards.Add(d);
    }

    public static TutorialConfig Defaults()
    {
        Prize G(int n) => new Prize(PrizeType.Gold, n);
        return new TutorialConfig
        {
            rewards = new List<TutorialReward>
            {
                new TutorialReward("menu", G(1000)),
                new TutorialReward("town", G(500)),
                new TutorialReward("tower", G(500)),
                new TutorialReward("character", G(500)),
                new TutorialReward("map", new Prize(PrizeType.FusionOrbs, 2)),
                new TutorialReward("battle", G(1000)),
                new TutorialReward("collection", new Prize(PrizeType.ElementOrbs, 1)),
                new TutorialReward("gacha", Prize.Pack("common")),
                new TutorialReward("shop", G(1500)),
                new TutorialReward("buffs", new Prize(PrizeType.Diamonds, 20)),
                new TutorialReward("library", G(500)),
                new TutorialReward("farm", new Prize(PrizeType.Diamonds, 10)),
                new TutorialReward("hidden", new Prize(PrizeType.TalentOrbs, 1)),
                new TutorialReward("boss", new Prize(PrizeType.FusionOrbs, 3)),
                new TutorialReward("minigames", G(500)),
                new TutorialReward("settings", G(500)),
            }
        };
    }
}
