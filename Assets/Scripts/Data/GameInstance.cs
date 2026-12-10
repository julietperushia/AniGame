using UnityEngine;

/// <summary>
/// While the built game runs it holds a named system mutex. The installer (Setup.exe, see Editor/ReleaseBuilder.cs,
/// AppMutex) checks it, so updating asks the player to close the game first instead of failing on locked files.
/// Windows player builds only; does nothing in the editor.
/// </summary>
public static class GameInstance
{
    /// <summary>Must match AppMutex in the installer script.</summary>
    public const string MutexName = "AniGame_Running_A5B15071";

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
    static System.Threading.Mutex mutex;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Hold()
    {
        try { mutex = new System.Threading.Mutex(false, MutexName); }
        catch (System.Exception ex) { Debug.LogWarning("[AniGame] Could not create the running-game mutex: " + ex.Message); }
    }
#endif
}
