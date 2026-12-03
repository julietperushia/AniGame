using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Real music and sound effects from Assets/Art/SoundSFX, collected into Resources/SoundBank.asset by
/// Tools > AniGame > Steps > Build Sound Bank (it also builds itself when it is missing). SfxSynth and MusicPlayer
/// use these clips first and fall back to synthesised sound / UITheme music. Entries can be edited in the Inspector.
/// </summary>
[CreateAssetMenu(menuName = "AniGame/Sound Bank", fileName = "SoundBank")]
public class SoundBank : ScriptableObject
{
    [Serializable]
    public class Entry
    {
        public string id = "";
        public List<AudioClip> clips = new List<AudioClip>();
        [Range(0f, 2f)] public float volume = 1f;
    }

    [Tooltip("Music ids: menu, town, calm, night, battle")]
    public List<Entry> music = new List<Entry>();
    [Tooltip("Sound ids: click, pack, sword_swing, sword_hit, sword_crit, sword_miss, charge_up, hurt (any SfxSynth id can be added)")]
    public List<Entry> sfx = new List<Entry>();

    static SoundBank instance;
    static bool looked;
    public static SoundBank Instance
    {
        get
        {
            if (instance == null && !looked)
            {
                looked = true;
                instance = Resources.Load<SoundBank>("SoundBank");
            }
            return instance;
        }
    }

    static readonly System.Random rng = new System.Random();
    readonly Dictionary<string, int> lastPick = new Dictionary<string, int>();

    static Entry Find(List<Entry> list, string id)
    {
        if (list == null) return null;
        foreach (var e in list)
            if (e != null && e.id == id && e.clips != null && e.clips.Count > 0) return e;
        return null;
    }

    public AudioClip Music(string id)
    {
        var e = Find(music, id);
        if (e == null) return null;
        foreach (var c in e.clips) if (c != null) return c;
        return null;
    }

    /// <summary>A random clip of the sound (never the same variant twice in a row).</summary>
    public bool Sfx(string id, out AudioClip clip, out float volume)
    {
        clip = null; volume = 1f;
        var e = Find(sfx, id);
        if (e == null) return false;
        int n = e.clips.Count;
        int pick = rng.Next(n);
        if (n > 1 && lastPick.TryGetValue(id, out int last) && pick == last) pick = (pick + 1 + rng.Next(n - 1)) % n;
        lastPick[id] = pick;
        clip = e.clips[pick];
        volume = e.volume;
        return clip != null;
    }
}
