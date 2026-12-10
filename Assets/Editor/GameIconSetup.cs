using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

/// <summary>
/// The game's icon (the Spire under a night sky, pixel art): Assets/Art/Icon/AniGame_Icon.png (1024 px, Default Icon)
/// and hand-made smaller sizes in Assets/Art/Icon/Sizes (AniGame_Icon_N.png), used for the Windows .exe, the window
/// and the taskbar. AniGame.ico (same art, 16-256 px) is the Setup.exe icon (Release Builder).
/// Tools > AniGame > Apply Game Icon, or bridge command "seticon". Source: Docs/art/icon/spire_icon.py.
/// </summary>
public static class GameIconSetup
{
    public const string Folder = "Assets/Art/Icon";
    public const string MainIcon = Folder + "/AniGame_Icon.png";
    public const string IcoFile = Folder + "/AniGame.ico";

    [MenuItem("Tools/AniGame/Apply Game Icon", priority = 60)]
    static void ApplyMenu() => Debug.Log("[AniGame] " + Apply());

    public static string Apply()
    {
        var paths = new List<string> { MainIcon };
        if (AssetDatabase.IsValidFolder(Folder + "/Sizes"))
            paths.AddRange(AssetDatabase.FindAssets("t:Texture2D", new[] { Folder + "/Sizes" }).Select(AssetDatabase.GUIDToAssetPath));
        foreach (var p in paths) PrepareImport(p);

        var main = AssetDatabase.LoadAssetAtPath<Texture2D>(MainIcon);
        if (main == null) return $"Game icon: {MainIcon} is missing";
        var bySize = new Dictionary<int, Texture2D> { [main.width] = main };
        foreach (var p in paths)
        {
            var t = AssetDatabase.LoadAssetAtPath<Texture2D>(p);
            if (t != null && t.width == t.height) bySize[t.width] = t;
        }

        // Default Icon (every platform)
        PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { main }, IconKind.Any);

        // Windows / Mac / Linux: one hand-made texture per size Unity asks for (closest bigger one if a size is missing)
        int[] sizes = PlayerSettings.GetIconSizes(NamedBuildTarget.Standalone, IconKind.Any);
        var icons = new Texture2D[sizes.Length];
        var used = new List<string>();
        for (int i = 0; i < sizes.Length; i++)
        {
            int want = sizes[i];
            int pick = bySize.Keys.Where(s => s >= want).DefaultIfEmpty(bySize.Keys.Max()).Min();
            icons[i] = bySize[pick];
            used.Add(pick == want ? want.ToString() : $"{want}<-{pick}");
        }
        PlayerSettings.SetIcons(NamedBuildTarget.Standalone, icons, IconKind.Any);
        AssetDatabase.SaveAssets();
        return $"Game icon applied: Default Icon {main.width} px; Standalone sizes {string.Join(", ", used)}" +
               (File.Exists(IcoFile) ? "; Setup.exe icon " + IcoFile : "");
    }

    /// <summary>Pixel art: point filter, no compression, no mipmaps, no resizing.</summary>
    static void PrepareImport(string path)
    {
        var imp = AssetImporter.GetAtPath(path) as TextureImporter;
        if (imp == null) return;
        bool dirty = imp.textureType != TextureImporterType.Default || imp.filterMode != FilterMode.Point || imp.mipmapEnabled ||
                     imp.textureCompression != TextureImporterCompression.Uncompressed || imp.npotScale != TextureImporterNPOTScale.None ||
                     !imp.alphaIsTransparency || !imp.isReadable || imp.maxTextureSize < 2048;
        if (!dirty) return;
        imp.textureType = TextureImporterType.Default;
        imp.filterMode = FilterMode.Point;
        imp.mipmapEnabled = false;
        imp.textureCompression = TextureImporterCompression.Uncompressed;
        imp.npotScale = TextureImporterNPOTScale.None;
        imp.alphaIsTransparency = true;
        imp.isReadable = true;
        imp.maxTextureSize = 2048;
        imp.SaveAndReimport();
    }
}
