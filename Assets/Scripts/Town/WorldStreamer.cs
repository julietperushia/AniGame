using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// Streams the open world around the hero: every chunk within 2 chunks is built (ground tiles, trees and rocks,
/// animals, NPCs, campfires, the Old Mine and the Hidden Portal), chunks farther than 3 are removed. A chunk is
/// rebuilt from the world seed each time, so leaving and coming back shows exactly the same place.
/// </summary>
public class WorldStreamer : MonoBehaviour
{
    public const int LoadRadius = 2, KeepRadius = 3;

    [Serializable] class ObjMeta { public string name; public int w, h; public int[] cells; }
    [Serializable] class AnimalMeta { public string name; public int frame, idle, walk; }
    [Serializable] class Meta { public ObjMeta[] objects; public AnimalMeta[] animals; public string[] townColors; }

    class Loaded
    {
        public WorldGen.Chunk data;
        public GameObject root;
        public readonly List<TownScreen.Spot> spots = new List<TownScreen.Spot>();
    }

    TownScreen town;
    TownGrid grid;
    int seed;
    Tilemap tilemap;
    TileBase[] tiles;                       // 0-15 dual grid, 16-23 grass variants, 24-27 dirt variants
    readonly Dictionary<string, ObjMeta> objMeta = new Dictionary<string, ObjMeta>();
    readonly Dictionary<string, AnimalMeta> animalMeta = new Dictionary<string, AnimalMeta>();
    readonly Dictionary<long, Loaded> loaded = new Dictionary<long, Loaded>();
    readonly Queue<Vector2Int> queue = new Queue<Vector2Int>();
    readonly HashSet<long> queued = new HashSet<long>();
    Color32[] townColors;
    int townW, townH;
    Vector2Int lastCenter = new Vector2Int(int.MinValue, int.MinValue);

    public int Seed => seed;
    static long Key(int x, int y) => ((long)x << 32) ^ (uint)y;

    public void Init(TownScreen owner, TownGrid g, int worldSeed)
    {
        town = owner; grid = g; seed = worldSeed;
        var ta = Resources.Load<TextAsset>("Pixel/world_sprites");
        if (ta != null)
        {
            var meta = JsonUtility.FromJson<Meta>(ta.text);
            if (meta.objects != null) foreach (var o in meta.objects) objMeta[o.name] = o;
            if (meta.animals != null) foreach (var a in meta.animals) animalMeta[a.name] = a;
            if (meta.townColors != null && meta.townColors.Length > 0)
            {
                townH = meta.townColors.Length; townW = meta.townColors[0].Length / 6;
                townColors = new Color32[townW * townH];
                for (int r = 0; r < townH; r++)
                    for (int c = 0; c < townW; c++)
                    {
                        string hx = meta.townColors[r].Substring(c * 6, 6);
                        townColors[r * townW + c] = new Color32(Convert.ToByte(hx.Substring(0, 2), 16), Convert.ToByte(hx.Substring(2, 2), 16), Convert.ToByte(hx.Substring(4, 2), 16), 255);
                    }
            }
        }
        var sheet = PixelArt.Sheet("sheet_tiles", 32, 32, new Vector2(0.5f, 0.5f), 1);
        tiles = new TileBase[sheet.Length];
        for (int i = 0; i < sheet.Length; i++)
        {
            var t = ScriptableObject.CreateInstance<Tile>();
            t.sprite = sheet[i];
            t.colliderType = Tile.ColliderType.None;
            tiles[i] = t;
        }
        var gridGo = new GameObject("World Grid", typeof(Grid));
        var tmGo = new GameObject("Ground", typeof(Tilemap), typeof(TilemapRenderer));
        tmGo.transform.SetParent(gridGo.transform, false);
        tilemap = tmGo.GetComponent<Tilemap>();
        var tr = tmGo.GetComponent<TilemapRenderer>();
        tr.sortingOrder = -20001;
        tr.mode = TilemapRenderer.Mode.Chunk;
    }

    public static Vector2Int ChunkOf(Vector2 p) =>
        new Vector2Int(Mathf.FloorToInt(p.x / WorldGen.ChunkSize), Mathf.FloorToInt(p.y / WorldGen.ChunkSize));

    /// <summary>Builds the chunks around a point right away (on arrival, before the hero appears).</summary>
    public void LoadAround(Vector2 p)
    {
        var c = ChunkOf(p);
        for (int dy = -LoadRadius; dy <= LoadRadius; dy++)
            for (int dx = -LoadRadius; dx <= LoadRadius; dx++)
                Load(c.x + dx, c.y + dy);
        lastCenter = c;
    }

    void Update()
    {
        if (town == null || !town.HasHero) return;
        var c = ChunkOf(town.HeroFeet);
        if (c != lastCenter)
        {
            lastCenter = c;
            // nearest first
            var want = new List<Vector2Int>();
            for (int dy = -LoadRadius; dy <= LoadRadius; dy++)
                for (int dx = -LoadRadius; dx <= LoadRadius; dx++)
                    want.Add(new Vector2Int(c.x + dx, c.y + dy));
            want.Sort((a, b) => (a - c).sqrMagnitude.CompareTo((b - c).sqrMagnitude));
            foreach (var w in want)
            {
                long k = Key(w.x, w.y);
                if (!loaded.ContainsKey(k) && queued.Add(k)) queue.Enqueue(w);
            }
            var drop = new List<long>();
            foreach (var kv in loaded)
            {
                var d = kv.Value.data;
                if (Mathf.Max(Mathf.Abs(d.cx - c.x), Mathf.Abs(d.cy - c.y)) > KeepRadius) drop.Add(kv.Key);
            }
            foreach (var k in drop) Unload(k);
        }
        // a couple of chunks per frame keeps the frame smooth
        for (int i = 0; i < 2 && queue.Count > 0; i++)
        {
            var w = queue.Dequeue();
            queued.Remove(Key(w.x, w.y));
            Load(w.x, w.y);
        }
    }

    // ------------------------------------------------------------------ chunk build

    void Load(int cx, int cy)
    {
        long key = Key(cx, cy);
        if (loaded.ContainsKey(key)) return;
        var data = WorldGen.Generate(seed, cx, cy);
        var l = new Loaded { data = data, root = new GameObject($"Chunk {cx},{cy}") };
        loaded[key] = l;
        int ox = cx * WorldGen.ChunkSize, oy = cy * WorldGen.ChunkSize, n = WorldGen.ChunkSize;

        // ground
        var pos = new List<Vector3Int>(n * n);
        var tl = new List<TileBase>(n * n);
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                int wx = ox + x, wy = oy + y;
                if (WorldGen.Town.Contains(new Vector2Int(wx, wy))) continue; // the town draws its own ground
                int k = (data.Dirt(x, y + 1) ? 8 : 0) | (data.Dirt(x + 1, y + 1) ? 4 : 0) | (data.Dirt(x, y) ? 2 : 0) | (data.Dirt(x + 1, y) ? 1 : 0);
                int t = k;
                uint h = WorldGen.Hash(seed, wx, wy, 5);
                if (k == 0) { int v = (int)(h % 100); t = v < 70 ? 0 : 16 + 1 + (int)(h / 100 % 7); }
                else if (k == 15) { int v = (int)(h % 100); t = v < 78 ? 15 : 24 + (int)(h / 100 % 4); }
                if (t >= tiles.Length) t = k;
                pos.Add(new Vector3Int(wx, wy, 0));
                tl.Add(tiles[t]);
            }
        if (pos.Count > 0) tilemap.SetTiles(pos.ToArray(), tl.ToArray());

        // collisions + objects
        var walk = grid.NewChunkArray();
        int cpc = grid.ChunkCells, cpt = grid.cellsPerTile;
        void Block(int gc, int gr)
        {
            int lc = gc - cx * cpc, lr = gr - cy * cpc;
            if (lc >= 0 && lr >= 0 && lc < cpc && lr < cpc) walk[lr * cpc + lc] = false;
        }
        void BlockMask(string sprite, Vector2 p)
        {
            if (!objMeta.TryGetValue(sprite, out var m) || m.cells == null) return;
            int pc = Mathf.RoundToInt(p.x * cpt), pr = Mathf.RoundToInt(p.y * cpt);
            for (int i = 0; i + 1 < m.cells.Length; i += 2) Block(pc + m.cells[i], pr + m.cells[i + 1]);
        }
        void BlockRect(float x0, float y0, float x1, float y1)
        {
            for (int r = Mathf.FloorToInt(y0 * cpt); r < Mathf.CeilToInt(y1 * cpt); r++)
                for (int c = Mathf.FloorToInt(x0 * cpt); c < Mathf.CeilToInt(x1 * cpt); c++) Block(c, r);
        }

        foreach (var p in data.props)
        {
            var sr = PlaceSprite(l.root.transform, p.sprite, p.pos);
            if (sr != null) BlockMask(p.sprite, p.pos);
        }
        foreach (var f in data.campfires)
        {
            var frames = PixelArt.Sheet("sheet_campfire", 32, 64, new Vector2(0.5f, 0f));
            var sr = SpriteFrames(l.root.transform, "Campfire", frames, f, 7f);
            if (sr != null) BlockRect(f.x - 0.3f, f.y, f.x + 0.3f, f.y + 0.35f);
        }
        foreach (var a in data.animals) SpawnAnimal(l.root.transform, a);
        foreach (var npc in data.npcs)
        {
            if (npc.Defeated) continue;
            var go = new GameObject("NPC " + npc.name);
            go.transform.SetParent(l.root.transform, false);
            var wn = go.AddComponent<WorldNpc>();
            if (!wn.Init(npc, town)) { Destroy(go); continue; }
            BlockRect(npc.pos.x - 0.3f, npc.pos.y, npc.pos.x + 0.3f, npc.pos.y + 0.3f);
            var obj = new TownObject
            {
                id = "npc:" + npc.id, sprite = "npc", x = npc.pos.x, y = npc.pos.y, action = "npc", label = npc.name, npc = true,
                hasCol = true, col = new[] { npc.pos.x - 0.35f, npc.pos.y, npc.pos.x + 0.35f, npc.pos.y + 0.4f },
                hasDoor = true, doorX = npc.pos.x, doorY = npc.pos.y - 0.6f,
            };
            var spot = town.AddWorldSpot(obj, wn.Renderer, new Vector2(obj.doorX, obj.doorY), "npc", npc.name);
            spot.npc = npc;
            wn.spot = spot;
            l.spots.Add(spot);
        }
        foreach (var lm in data.landmarks)
        {
            SpriteRenderer sr;
            if (lm.frames != null && lm.frames.Length > 1)
            {
                sr = PlaceSprite(l.root.transform, lm.frames[0], lm.pos);
                if (sr != null) sr.gameObject.AddComponent<TownSpriteAnim>().Init(lm.frames, lm.fps);
                BlockRect(lm.pos.x - 0.7f, lm.pos.y, lm.pos.x + 0.7f, lm.pos.y + 0.6f);
            }
            else
            {
                sr = PlaceSprite(l.root.transform, lm.sprite, lm.pos);
                BlockMask(lm.sprite, lm.pos);
                if (sr != null && lm.action == "boss" && !PlayerProfile.BossUnlocked) sr.color = new Color(0.6f, 0.56f, 0.6f);
            }
            if (sr == null) continue;
            var b = sr.bounds;
            var obj = new TownObject
            {
                id = lm.id, sprite = lm.sprite, x = lm.pos.x, y = lm.pos.y, action = lm.action, label = lm.label,
                hasCol = true, col = new[] { b.min.x + 0.2f, lm.pos.y, b.max.x - 0.2f, lm.pos.y + Mathf.Min(b.size.y * 0.78f, 3.5f) },
                hasDoor = true, doorX = lm.door.x, doorY = lm.door.y, frames = lm.frames,
            };
            if (lm.frames != null) obj.col = new[] { lm.pos.x - 0.7f, lm.pos.y, lm.pos.x + 0.7f, lm.pos.y + 0.6f };
            l.spots.Add(town.AddWorldSpot(obj, sr, lm.door, lm.action, lm.label));
        }
        grid.SetChunk(cx, cy, walk);
    }

    void Unload(long key)
    {
        if (!loaded.TryGetValue(key, out var l)) return;
        loaded.Remove(key);
        foreach (var s in l.spots) town.RemoveWorldSpot(s);
        if (l.root != null) Destroy(l.root);
        int ox = l.data.cx * WorldGen.ChunkSize, oy = l.data.cy * WorldGen.ChunkSize, n = WorldGen.ChunkSize;
        var pos = new List<Vector3Int>(n * n);
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                int wx = ox + x, wy = oy + y;
                if (!WorldGen.Town.Contains(new Vector2Int(wx, wy))) pos.Add(new Vector3Int(wx, wy, 0));
            }
        if (pos.Count > 0) tilemap.SetTiles(pos.ToArray(), new TileBase[pos.Count]);
        grid.RemoveChunk(l.data.cx, l.data.cy);
    }

    SpriteRenderer PlaceSprite(Transform parent, string sprite, Vector2 p)
    {
        var s = PixelArt.Get(sprite);
        if (s == null) return null;
        var go = new GameObject(sprite);
        go.transform.SetParent(parent, false);
        go.transform.position = PixelArt.Snap(p);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = s;
        sr.sortingOrder = PixelArt.SortOrder(p.y);
        return sr;
    }

    SpriteRenderer SpriteFrames(Transform parent, string name, Sprite[] frames, Vector2 p, float fps)
    {
        if (frames == null || frames.Length == 0) return null;
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = PixelArt.Snap(p);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = frames[0];
        sr.sortingOrder = PixelArt.SortOrder(p.y);
        go.AddComponent<FrameLoop>().Init(frames, fps);
        return sr;
    }

    void SpawnAnimal(Transform parent, WorldGen.Animal a)
    {
        if (!animalMeta.TryGetValue(a.kind, out var m)) return;
        var all = PixelArt.Sheet("sheet_animal_" + a.kind, m.frame, m.frame, new Vector2(0.5f, 2f / m.frame));
        if (all == null || all.Length == 0) return;
        int cols = Mathf.Max(m.idle, m.walk);
        var idle = new Sprite[m.idle]; var walkF = new Sprite[m.walk];
        for (int i = 0; i < m.idle; i++) idle[i] = all[i];                 // row 0 (top)
        for (int i = 0; i < m.walk; i++) walkF[i] = all[cols + i];          // row 1
        var go = new GameObject("Animal " + a.kind);
        go.transform.SetParent(parent, false);
        go.AddComponent<WorldAnimal>().Init(a, idle, walkF, grid, a.kind == "bear" ? 0.9f : a.kind == "bunny" || a.kind == "bird" ? 1.6f : 1.3f);
    }

    // ------------------------------------------------------------------ minimap colours

    static readonly Color32 Grass = new Color32(80, 155, 102, 255), Dirt = new Color32(157, 118, 88, 255), Solid = new Color32(38, 84, 54, 255),
                            Unknown = new Color32(30, 40, 36, 255), NpcCol = new Color32(235, 70, 80, 255), BeatenCol = new Color32(120, 120, 130, 255);

    /// <summary>Colour of a world tile for the minimap.</summary>
    public Color32 TileColor(int x, int y)
    {
        if (townColors != null && x >= 0 && y >= 0 && x < townW && y < townH) return townColors[y * townW + x];
        int cx = WorldGen.FloorDiv(x, WorldGen.ChunkSize), cy = WorldGen.FloorDiv(y, WorldGen.ChunkSize);
        if (!loaded.TryGetValue(Key(cx, cy), out var l)) return Unknown;
        int lx = x - cx * WorldGen.ChunkSize, ly = y - cy * WorldGen.ChunkSize;
        int cpt = grid.cellsPerTile;
        if (!grid.Walk(x * cpt + cpt / 2, y * cpt + cpt / 2)) return Solid;
        int d = (l.data.Dirt(lx, ly) ? 1 : 0) + (l.data.Dirt(lx + 1, ly) ? 1 : 0) + (l.data.Dirt(lx, ly + 1) ? 1 : 0) + (l.data.Dirt(lx + 1, ly + 1) ? 1 : 0);
        return d >= 2 ? Dirt : Grass;
    }

    /// <summary>NPCs and landmarks of loaded chunks (for the minimap).</summary>
    public IEnumerable<TownScreen.Spot> Spots()
    {
        foreach (var l in loaded.Values) foreach (var s in l.spots) yield return s;
    }
}

/// <summary>Loops frames (campfires).</summary>
public class FrameLoop : MonoBehaviour
{
    Sprite[] frames; float fps, t; SpriteRenderer sr;
    public void Init(Sprite[] f, float framesPerSecond) { frames = f; fps = framesPerSecond; sr = GetComponent<SpriteRenderer>(); t = UnityEngine.Random.value * 3f; }
    void Update()
    {
        if (sr == null || frames == null || frames.Length == 0) return;
        t += Time.deltaTime * fps;
        sr.sprite = frames[Mathf.FloorToInt(t) % frames.Length];
    }
}
