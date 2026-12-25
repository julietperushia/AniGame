using UnityEditor;
using UnityEngine;

/// <summary>
/// Import settings for the battle status effects drawn on cards (Assets/Resources/StatusFx, Dec 2026): smooth (bilinear)
/// sprites, no mipmaps, no compression (soft alpha glows band badly when compressed). Files ending in "_9s" are 9-sliced
/// glow frames (72 px border).
/// </summary>
public class StatusFxImporter : AssetPostprocessor
{
    static bool IsStatusFx(string path) => path.Replace('\\', '/').Contains("/Resources/StatusFx/");

    void OnPreprocessTexture()
    {
        if (!IsStatusFx(assetPath)) return;
        var ti = (TextureImporter)assetImporter;
        ti.textureType = TextureImporterType.Sprite;
        ti.spriteImportMode = SpriteImportMode.Single;
        ti.filterMode = FilterMode.Bilinear;
        ti.mipmapEnabled = false;
        ti.textureCompression = TextureImporterCompression.Uncompressed;
        ti.alphaIsTransparency = true;
        ti.wrapMode = TextureWrapMode.Clamp;
        ti.npotScale = TextureImporterNPOTScale.None;
        ti.maxTextureSize = 1024;
        ti.isReadable = false;
        ti.spritePixelsPerUnit = 100;
        var settings = new TextureImporterSettings();
        ti.ReadTextureSettings(settings);
        settings.spriteMeshType = SpriteMeshType.FullRect;
        settings.spriteAlignment = (int)SpriteAlignment.Center;
        settings.spriteExtrude = 0;
        ti.SetTextureSettings(settings);
        ti.spriteBorder = System.IO.Path.GetFileNameWithoutExtension(assetPath).EndsWith("_9s") ? new Vector4(72, 72, 72, 72) : Vector4.zero;
    }
}
