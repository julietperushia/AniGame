using UnityEditor;
using UnityEngine;

/// <summary>
/// Import settings for the town's pixel art (Assets/Resources/Pixel): crisp point filtering, 32 pixels per unit,
/// no mipmaps, no compression. Pivots: ground = bottom-left, tower_ / ui_ pieces = centre, everything else = bottom-centre
/// (the feet of a character, the base of a building).
/// </summary>
public class PixelArtImporter : AssetPostprocessor
{
    public const int PixelsPerUnit = 32;

    static bool IsPixelArt(string path) => path.Replace('\\', '/').Contains("/Resources/Pixel/");

    void OnPreprocessTexture()
    {
        if (!IsPixelArt(assetPath)) return;
        var ti = (TextureImporter)assetImporter;
        ti.textureType = TextureImporterType.Sprite;
        ti.spriteImportMode = SpriteImportMode.Single;
        ti.filterMode = FilterMode.Point;
        ti.mipmapEnabled = false;
        ti.textureCompression = TextureImporterCompression.Uncompressed;
        ti.alphaIsTransparency = true;
        ti.wrapMode = TextureWrapMode.Clamp;
        ti.npotScale = TextureImporterNPOTScale.None;
        ti.maxTextureSize = 2048;
        ti.isReadable = false;
        ti.spritePixelsPerUnit = PixelsPerUnit;

        var settings = new TextureImporterSettings();
        ti.ReadTextureSettings(settings);
        settings.spriteMeshType = SpriteMeshType.FullRect;
        settings.spriteAlignment = (int)SpriteAlignment.Custom;
        settings.spritePivot = PivotFor(System.IO.Path.GetFileNameWithoutExtension(assetPath));
        settings.spriteExtrude = 0;
        ti.SetTextureSettings(settings);
    }

    public static Vector2 PivotFor(string name)
    {
        if (name == "ground") return Vector2.zero;
        if (name.StartsWith("tower_") || name.StartsWith("ui_")) return new Vector2(0.5f, 0.5f);
        return new Vector2(0.5f, 0f);
    }

    [MenuItem("Tools/AniGame/Reimport Pixel Art")]
    public static void ReimportAll()
    {
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Resources/Pixel" }))
            AssetDatabase.ImportAsset(AssetDatabase.GUIDToAssetPath(guid), ImportAssetOptions.ForceUpdate);
        Debug.Log("[AniGame] Pixel art reimported.");
    }
}
