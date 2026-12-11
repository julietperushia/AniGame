using UnityEngine;

/// <summary>
/// Player settings that are applied when the game starts (Settings panel in the main menu).
/// Sound volumes live in the save (exported with it); quality and full screen are per PC (PlayerPrefs).
/// </summary>
public static class GameSettings
{
    public const string QualityKey = "AniGame.Quality";
    public const string FullScreenKey = "AniGame.FullScreen";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void ApplyOnStart()
    {
        int q = PlayerPrefs.GetInt(QualityKey, -1);
        if (q >= 0 && q < QualitySettings.names.Length && q != QualitySettings.GetQualityLevel()) QualitySettings.SetQualityLevel(q, true);
        if (Application.isEditor) return;
        bool full = PlayerPrefs.HasKey(FullScreenKey) ? PlayerPrefs.GetInt(FullScreenKey, 1) == 1 : Screen.fullScreen;
        if (full) { if (!Screen.fullScreen) ApplyFullScreen(); }
        else if (Screen.fullScreen || Screen.width >= DisplayWidth - 2 || Screen.height >= DisplayHeight - 2)
            ApplyWindowed(); // windowed but as big as the screen (or still full screen): start at half size; a size you resized to is kept
    }

    static int DisplayWidth => Display.main != null && Display.main.systemWidth > 0 ? Display.main.systemWidth : Screen.currentResolution.width;
    static int DisplayHeight => Display.main != null && Display.main.systemHeight > 0 ? Display.main.systemHeight : Screen.currentResolution.height;

    /// <summary>Windowed (Dec 2026): half the screen's width and height, centred by Windows; the window can be resized by dragging its edges
    /// (Player Settings > Resizable Window).</summary>
    public static void ApplyWindowed()
    {
        int w = Mathf.Max(640, DisplayWidth / 2), h = Mathf.Max(360, DisplayHeight / 2);
        Screen.SetResolution(w, h, FullScreenMode.Windowed);
    }

    /// <summary>Full screen at the screen's own resolution (borderless full screen window).</summary>
    public static void ApplyFullScreen() => Screen.SetResolution(DisplayWidth, DisplayHeight, FullScreenMode.FullScreenWindow);

    public static float SfxVolume
    {
        get => PlayerProfile.Data.sfxVolume;
        set { PlayerProfile.Data.sfxVolume = Mathf.Clamp01(value); SfxSynth.Volume = PlayerProfile.Data.sfxVolume; }
    }

    public static float MusicVolume
    {
        get => PlayerProfile.Data.musicVolume;
        set => PlayerProfile.Data.musicVolume = Mathf.Clamp01(value);
    }

    public static int Quality
    {
        get => QualitySettings.GetQualityLevel();
        set
        {
            int q = Mathf.Clamp(value, 0, QualitySettings.names.Length - 1);
            QualitySettings.SetQualityLevel(q, true);
            PlayerPrefs.SetInt(QualityKey, q);
            PlayerPrefs.Save();
        }
    }

    public static bool FullScreen
    {
        get => Screen.fullScreen;
        set
        {
            if (value) ApplyFullScreen(); else ApplyWindowed(); // off = half the screen, resizable
            PlayerPrefs.SetInt(FullScreenKey, value ? 1 : 0);
            PlayerPrefs.Save();
        }
    }
}
