using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Loads the town's pixel art from Resources/Pixel. Sprites are built here from the textures (32 px per unit, point
/// filter, pivot by name), so the art works even if a texture was imported with other settings.
/// </summary>
public static class PixelArt
{
    public const float PPU = 32f;
    static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

    public static Vector2 PivotFor(string name)
    {
        if (name == "ground") return Vector2.zero;
        if (name.StartsWith("tower_") || name.StartsWith("ui_")) return new Vector2(0.5f, 0.5f);
        return new Vector2(0.5f, 0f);
    }

    public static Sprite Get(string name)
    {
        if (string.IsNullOrEmpty(name)) return null;
        if (cache.TryGetValue(name, out var s) && s != null) return s;
        var tex = Resources.Load<Texture2D>("Pixel/" + name);
        if (tex == null) { Debug.LogWarning($"[AniGame] Missing pixel art: Resources/Pixel/{name}.png"); return null; }
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), PivotFor(name), PPU, 0, SpriteMeshType.FullRect);
        s.name = name;
        cache[name] = s;
        return s;
    }

    static readonly Dictionary<string, Sprite[]> sheets = new Dictionary<string, Sprite[]>();

    /// <summary>A sprite sheet cut into frames of fw x fh px, row by row from the top-left (index = row * columns + column).</summary>
    public static Sprite[] Sheet(string name, int fw, int fh, Vector2 pivot) => Sheet(name, fw, fh, pivot, 0);

    /// <summary>A sheet whose cells have <paramref name="pad"/> pixels of extruded border around each frame (tiles: no seams).</summary>
    public static Sprite[] Sheet(string name, int fw, int fh, Vector2 pivot, int pad)
    {
        string key = $"{name}/{fw}x{fh}/{pivot.x:0.###},{pivot.y:0.###}/{pad}";
        if (sheets.TryGetValue(key, out var cached) && cached != null && cached.Length > 0 && cached[0] != null) return cached;
        var tex = Resources.Load<Texture2D>("Pixel/" + name);
        if (tex == null) { Debug.LogWarning($"[AniGame] Missing sprite sheet: Resources/Pixel/{name}.png"); return new Sprite[0]; }
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        int cw = fw + 2 * pad, chh = fh + 2 * pad;
        int cols = tex.width / cw, rows = tex.height / chh;
        var list = new Sprite[cols * rows];
        for (int r = 0; r < rows; r++)
            for (int c = 0; c < cols; c++)
            {
                var s = Sprite.Create(tex, new Rect(c * cw + pad, tex.height - (r + 1) * chh + pad, fw, fh), pivot, PPU, 0, SpriteMeshType.FullRect);
                s.name = $"{name}_{r}_{c}";
                list[r * cols + c] = s;
            }
        sheets[key] = list;
        return list;
    }

    /// <summary>World position rounded to the pixel grid (1/32 of a tile).</summary>
    public static float Snap(float v) => Mathf.Round(v * PPU) / PPU;
    public static Vector3 Snap(Vector2 p) => new Vector3(Snap(p.x), Snap(p.y), 0f);

    /// <summary>Lower on screen = drawn in front.</summary>
    public static int SortOrder(float y) => 10000 - Mathf.RoundToInt(y * PPU);

    static TownLayout layout;
    public static TownLayout Layout
    {
        get
        {
            if (layout == null)
            {
                var ta = Resources.Load<TextAsset>("Pixel/town_layout");
                if (ta != null) layout = JsonUtility.FromJson<TownLayout>(ta.text);
            }
            return layout;
        }
    }
}

[Serializable]
public class TownLayout
{
    public int width, height, tile, cell, gridW, gridH;
    public float spawnX, spawnY;
    /// <summary>Walk grid, one string per row from the bottom: '1' = walkable, '0' = blocked. Cells are cell/tile of a tile.</summary>
    public string[] grid;
    public TownObject[] objects;
}

[Serializable]
public class TownObject
{
    public string id = "", sprite = "", action = "", label = "", lockedSprite = "";
    public float x, y, doorX, doorY;
    /// <summary>Animation speed of frames (0 = not looped, e.g. the chest that opens when you come close).</summary>
    public float fps;
    public bool hasCol, hasDoor, npc;
    public float[] col;
    public string[] frames;
}
