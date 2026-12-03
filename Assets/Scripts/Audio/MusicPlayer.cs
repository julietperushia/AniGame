using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Background music: the sound bank's tracks (Assets/Art/SoundSFX: menu, town, calm, night, battle) first, else UITheme
/// (menuMusic / battleMusic / gachaMusic, provided in Assets/Art/UserArt/Audio).
/// Created automatically, survives scene loads and cross-fades when the track changes. Silent when no clip is set.
/// </summary>
public class MusicPlayer : MonoBehaviour
{
    const float FadeSeconds = 0.8f;
    const float MusicVolume = 0.45f;

    AudioSource a, b;
    AudioSource current;
    static MusicPlayer instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (instance != null) return;
        var go = new GameObject("MusicPlayer");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<MusicPlayer>();
    }

    void Awake()
    {
        a = gameObject.AddComponent<AudioSource>();
        b = gameObject.AddComponent<AudioSource>();
        foreach (var s in new[] { a, b }) { s.loop = true; s.playOnAwake = false; s.volume = 0f; }
        current = a;
        SceneManager.activeSceneChanged += (_, scene) => PlayFor(scene.name);
        PlayFor(SceneManager.GetActiveScene().name);
    }

    /// <summary>Which sound-bank track a screen plays.</summary>
    static string MusicId(string scene)
    {
        switch (scene)
        {
            case SceneNames.Battle: case SceneNames.TeamBattle: return "battle";
            case SceneNames.Town: case SceneNames.Tower: case SceneNames.LocationMap: return "town";
            case SceneNames.MainMenu: case SceneNames.Character: return "menu";
            case SceneNames.HiddenLocation: case SceneNames.Boss: case SceneNames.Minigames: return "night";
            default: return "calm"; // collection, library, buffs, shop, gacha, farm
        }
    }

    void PlayFor(string scene)
    {
        AudioClip clip = null;
        var bank = SoundBank.Instance;
        if (bank != null)
        {
            clip = bank.Music(MusicId(scene));
            if (clip == null) clip = bank.Music("menu");
        }
        var theme = UITheme.Instance;
        if (clip == null && theme != null)
        {
            clip = scene == SceneNames.Battle ? theme.battleMusic : scene == SceneNames.Gacha ? theme.gachaMusic : theme.menuMusic;
            if (clip == null) clip = theme.menuMusic;
        }
        if (clip == null && current.clip == null) return;
        if (current.clip == clip && current.isPlaying) return;
        var next = current == a ? b : a;
        next.clip = clip;
        next.volume = 0f;
        if (clip != null) next.Play();
        current = next;
    }

    void Update()
    {
        float target = MusicVolume * Mathf.Clamp(PlayerProfile.Data.musicVolume / 0.7f, 0f, 1.43f); // Settings > Music (70% = normal)
        float step = Time.unscaledDeltaTime / FadeSeconds;
        var other = current == a ? b : a;
        current.volume = Mathf.MoveTowards(current.volume, current.clip != null ? target : 0f, step * MusicVolume);
        other.volume = Mathf.MoveTowards(other.volume, 0f, step * MusicVolume);
        if (other.isPlaying && other.volume <= 0f) other.Stop();
    }
}
