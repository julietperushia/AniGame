using UnityEngine.SceneManagement;

public static class SceneNames
{
    public const string MainMenu = "MainMenu";
    public const string LocationMap = "LocationMap";
    public const string Collection = "Collection"; // "Collection": builds, rerolls, fusion
    public const string Gacha = "Gacha";
    public const string Shop = "Shop";
    public const string Battle = "Battle";
    public const string Character = "Character"; // create / edit the player's character
    public const string Buffs = "Buffs";         // permanent buffs
    public const string Library = "Library";     // searchable guide
    public const string HiddenLocation = "HiddenLocation"; // 3v3 mode: 20 LOCs x 3 floors
    public const string TeamBattle = "TeamBattle";         // 3v3 battle
    public const string Boss = "Boss";                     // one location, many gates: the 3 build slots vs one boss
    public const string Minigames = "Minigames";           // quick games with a shared cooldown
    public const string Farm = "Farm";                     // resource farm: produces over time, upgraded with fragments
    public const string Town = "Town";                     // the pixel-art town: the hub, every module is a building
    public const string Tower = "Tower";                   // the Spire: the 100 LOCs as the floors of one tower
}

/// <summary>Data passed between scenes (which floor to fight, etc.).</summary>
public static class GameSession
{
    public static bool HasPendingBattle;
    public static int PendingLocation = 1;
    public static int PendingFloor = 1;

    /// <summary>Test battles (editor bridge "testbattle"): talent names separated by commas; null = normal.</summary>
    public static string TestPlayerTalents;
    public static string TestEnemyTalents;

    /// <summary>Location the map should open on.</summary>
    public static int SelectedLocation = 0;

    public static void StartBattle(int location, int floor)
    {
        HasPendingBattle = true;
        PendingLocation = location;
        PendingFloor = floor;
        SelectedLocation = location;
        LoadScene(SceneNames.Battle);
    }

    // ---- Hidden Location (3v3)
    public static bool HasPendingHiddenBattle;
    public static int PendingHiddenLocation = 1;
    public static int PendingHiddenFloor = 1;
    /// <summary>Hidden Location LOC the map should open on (0 = the next floor to beat).</summary>
    public static int SelectedHiddenLocation;

    public static void StartHiddenBattle(int location, int floor)
    {
        HasPendingHiddenBattle = true;
        PendingHiddenLocation = location;
        PendingHiddenFloor = floor;
        SelectedHiddenLocation = location;
        LoadScene(SceneNames.TeamBattle);
    }

    /// <summary>Loads a screen behind the animated transition (ScreenFader).</summary>
    // ---- Boss location (3v3 against one boss)
    public static bool HasPendingBossBattle;
    public static int PendingBossGate = 1;
    /// <summary>Started from the Test Mode boss editor: empty slots get test cards, no stamina, no rewards.</summary>
    public static bool BossTestFight;
    /// <summary>Gate the Boss screen should open on (0 = the next gate to beat).</summary>
    public static int SelectedBossGate;

    public static void StartBossBattle(int gate, bool testFight = false)
    {
        HasPendingBossBattle = true;
        PendingBossGate = gate;
        BossTestFight = testFight;
        SelectedBossGate = gate;
        LoadScene(SceneNames.TeamBattle);
    }

    // ---- Open world NPCs: free fights (1v1 = Battle, 3v3 = TeamBattle), no campaign progress, retry until won
    public static NpcInfo PendingNpc;
    public static bool HasPendingNpcBattle;

    public static void StartNpcBattle(NpcInfo npc)
    {
        if (npc == null) return;
        PendingNpc = npc;
        HasPendingNpcBattle = true;
        LoadScene(npc.team ? SceneNames.TeamBattle : SceneNames.Battle);
    }

    /// <summary>Building the player last went into from the town (they come back out of its door).</summary>
    public static string TownSpawn;

    /// <summary>Where the hero stood when leaving the town (used when there is no building to come out of).</summary>
    public static UnityEngine.Vector2? TownFeet;

    /// <summary>Set by the button screen: the town opens with the hero teleporting to this building, which then opens.</summary>
    public static string TeleportTo;

    /// <summary>The button screen opens its save export / import panel (asked from the town's Storage settings).</summary>
    public static bool OpenSaveData;

    /// <summary>False until a screen is opened through LoadScene / Back: the button screen Unity opens at start goes straight to the town.</summary>
    public static bool Navigated;

    /// <summary>Where BACK goes: the town when its scene is built, else the main menu.</summary>
    public static string Hub => UnityEngine.Application.CanStreamedLevelBeLoaded(SceneNames.Town) ? SceneNames.Town : SceneNames.MainMenu;

    /// <summary>BACK from the location map: the Spire when it is built, else the hub.</summary>
    public static string MapBack => UnityEngine.Application.CanStreamedLevelBeLoaded(SceneNames.Tower) ? SceneNames.Tower : Hub;

    // ------------------------------------------------------------------ navigation history
    // BACK and Escape return to the screen the player came from (Hidden Location > CHANGE TEAM > BACK = Hidden Location).

    static readonly System.Collections.Generic.List<string> history = new System.Collections.Generic.List<string>();

    /// <summary>Fight screens are never returned to.</summary>
    static bool Transient(string scene) => scene == SceneNames.Battle || scene == SceneNames.TeamBattle;

    public static void LoadScene(string sceneName)
    {
        Navigated = true;
        Remember(sceneName);
        ScreenFader.Load(sceneName);
    }

    static void Remember(string target)
    {
        string current = SceneManager.GetActiveScene().name;
        int i = history.LastIndexOf(target);
        if (i >= 0) { history.RemoveRange(i, history.Count - i); return; } // back to a screen already in the trail
        if (string.IsNullOrEmpty(current) || current == target || Transient(current)) return;
        history.Add(current);
        if (history.Count > 30) history.RemoveAt(0);
    }

    /// <summary>BACK / Escape: the previous screen (fights skipped); with no history, the fallback (default: the town).</summary>
    public static void Back(string fallback = null)
    {
        Navigated = true;
        string current = SceneManager.GetActiveScene().name;
        while (history.Count > 0)
        {
            string prev = history[history.Count - 1];
            history.RemoveAt(history.Count - 1);
            if (prev != current && UnityEngine.Application.CanStreamedLevelBeLoaded(prev)) { ScreenFader.Load(prev); return; }
        }
        string to = fallback ?? Hub;
        if (to != current) ScreenFader.Load(to);
    }
}
