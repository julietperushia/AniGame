using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Fills Resources/SoundBank.asset from the audio files in Assets/Art/SoundSFX (matched by file name), and sets
/// their import settings (music streamed as Vorbis, short sounds decompressed). Tools > AniGame > Steps > Build Sound Bank
/// rebuilds it; it builds itself once when the bank is missing. When a track exists as .mp3/.ogg and .wav, the
/// compressed one is used.
/// </summary>
[InitializeOnLoad]
public static class SoundBankBuilder
{
    const string Folder = "Assets/Art/SoundSFX";
    const string BankPath = "Assets/Resources/SoundBank.asset";

    struct Rule
    {
        public string match; public string[] ids; public bool music; public float volume;
        public Rule(string match, bool music, float volume, params string[] ids) { this.match = match; this.music = music; this.volume = volume; this.ids = ids; }
    }

    // file name (lower case) contains -> ids
    static readonly Rule[] Rules =
    {
        new Rule("twilight battle", true, 1f, "battle"),
        new Rule("mosslight market", true, 1f, "town"),
        new Rule("willow", true, 1f, "menu"),
        new Rule("tea beneath", true, 1f, "calm"),
        new Rule("burrow beneath", true, 1f, "night"),
        new Rule("menu select", false, 0.75f, "click"),
        new Rule("pack_open", false, 1f, "pack"),
        new Rule("atk_sword", false, 0.85f, "sword_swing"),
        new Rule("human_charge", false, 0.9f, "charge_up"),
        new Rule("human_damage", false, 0.8f, "hurt"),
        new Rule("sword_hit", false, 0.9f, "sword_hit"),
        new Rule("sword_hit", false, 1.2f, "sword_crit"),
        new Rule("sword_miss", false, 0.9f, "sword_miss"),
        // Alchemy & Card Game SFX by Margaritana (Dec 2026, files renamed mg_*): kept out of the public repo by its license
        new Rule("mg_buffup", false, 0.7f, "buff_gain"),
        new Rule("mg_debuff", false, 0.7f, "debuff"),
        new Rule("mg_block", false, 0.6f, "block"),
        new Rule("mg_shatter", false, 0.75f, "shield_break"),
        new Rule("mg_potion", false, 0.7f, "heal"),
        new Rule("mg_skill", false, 0.55f, "skill"),
        new Rule("mg_awaken", false, 0.7f, "awaken"),
        new Rule("mg_chains", false, 0.6f, "chains"),
        new Rule("mg_cardplay", false, 0.8f, "card_play"),
    };

    static SoundBankBuilder()
    {
        EditorApplication.delayCall += Auto;
    }

    static void Auto()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (EditorApplication.isCompiling || EditorApplication.isUpdating) { EditorApplication.delayCall += Auto; return; }
        if (!AssetDatabase.IsValidFolder(Folder) || File.Exists(BankPath)) return;
        Debug.Log("[AniGame] " + Build());
    }

    [MenuItem("Tools/AniGame/Steps/Build Sound Bank")]
    public static void Menu() => Debug.Log("[AniGame] " + Build());

    public static string Build()
    {
        if (!AssetDatabase.IsValidFolder(Folder)) return $"No sound folder ({Folder}).";
        var paths = AssetDatabase.FindAssets("t:AudioClip", new[] { Folder }).Select(g => AssetDatabase.GUIDToAssetPath(g)).Distinct().OrderBy(p => p).ToList();
        // a track exported twice (.mp3 + .wav): keep the compressed one
        var byName = paths.GroupBy(p => Path.GetFileNameWithoutExtension(p).ToLowerInvariant());
        var use = new List<string>();
        foreach (var g in byName)
        {
            var compressed = g.FirstOrDefault(p => !p.ToLowerInvariant().EndsWith(".wav"));
            use.Add(compressed ?? g.First());
        }

        if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
        var bank = AssetDatabase.LoadAssetAtPath<SoundBank>(BankPath);
        bool created = bank == null;
        if (created) bank = ScriptableObject.CreateInstance<SoundBank>();
        bank.music.Clear();
        bank.sfx.Clear();

        var musicFiles = new HashSet<string>();
        int clipsUsed = 0;
        foreach (var r in Rules)
        {
            var matched = use.Where(p => Path.GetFileNameWithoutExtension(p).ToLowerInvariant().Contains(r.match)).ToList();
            if (matched.Count == 0) continue;
            var clips = matched.Select(p => AssetDatabase.LoadAssetAtPath<AudioClip>(p)).Where(c => c != null).ToList();
            if (clips.Count == 0) continue;
            foreach (var id in r.ids)
            {
                var list = r.music ? bank.music : bank.sfx;
                list.Add(new SoundBank.Entry { id = id, clips = clips, volume = r.volume });
            }
            if (r.music) foreach (var p in matched) musicFiles.Add(p);
            clipsUsed += clips.Count;
            foreach (var p in matched) SetImport(p, r.music);
        }

        if (created) AssetDatabase.CreateAsset(bank, BankPath);
        EditorUtility.SetDirty(bank);
        AssetDatabase.SaveAssets();
        return $"Sound bank: {bank.music.Count} music tracks ({string.Join(", ", bank.music.Select(m => m.id))}), " +
               $"{bank.sfx.Count} sounds ({string.Join(", ", bank.sfx.Select(s => s.id))}) from {Folder}.";
    }

    static void SetImport(string path, bool music)
    {
        var ai = AssetImporter.GetAtPath(path) as AudioImporter;
        if (ai == null) return;
        var s = ai.defaultSampleSettings;
        var load = music ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
        var format = music ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.PCM;
        if (s.loadType == load && s.compressionFormat == format) return;
        s.loadType = load;
        s.compressionFormat = format;
        if (music) s.quality = 0.6f;
        ai.defaultSampleSettings = s;
        ai.loadInBackground = music;
        ai.SaveAndReimport();
    }
}
