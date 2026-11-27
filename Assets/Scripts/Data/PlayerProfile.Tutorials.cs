using UnityEngine;

/// <summary>Tutorial progress: tours finished (one-time reward) and first-visit offers.</summary>
public static partial class PlayerProfile
{
    public static bool IsTutorialDone(string id) => Data.tutorialsDone.Contains(id);
    public static bool WasTutorialOffered(string id) => Data.tutorialsOffered.Contains(id);
    public static int TutorialsDoneCount => Data.tutorialsDone.Count;

    /// <summary>Marks a first-visit offer as shown (kept with the next save, no save of its own).</summary>
    public static void MarkTutorialOffered(string id)
    {
        if (!string.IsNullOrEmpty(id) && !Data.tutorialsOffered.Contains(id)) Data.tutorialsOffered.Add(id);
    }

    /// <summary>A tour was finished: the first time, its reward is given. Returns the reward given (null if none or already claimed).</summary>
    public static Prize CompleteTutorial(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        MarkTutorialOffered(id);
        if (Data.tutorialsDone.Contains(id)) { Save(); return null; }
        Data.tutorialsDone.Add(id);
        var reward = TutorialConfig.Current.RewardFor(id);
        if (reward == null) { Save(); return null; }
        return GivePrize(reward); // saves
    }

    /// <summary>Test Mode: every tour can be offered and rewarded again.</summary>
    public static void ResetTutorials()
    {
        Data.tutorialsDone.Clear();
        Data.tutorialsOffered.Clear();
        Save();
    }
}
