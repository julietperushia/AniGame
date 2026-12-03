using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The open world around the town, generated from the save's world seed (the same seed always gives the same world,
/// like Minecraft). The world is cut into chunks of 16 x 16 tiles; a chunk is rebuilt from (seed, chunk x, chunk y)
/// whenever it comes near the hero, so nothing about the map is saved except which NPCs were beaten.
/// Coordinates are tiles (1 tile = 1 world unit), x east, y north; the town covers x 0-40, y 0-30.
/// </summary>
public static class WorldGen
{
    public const int ChunkSize = 16;
    public static readonly RectInt Town = new RectInt(0, 0, 40, 30);
    public static readonly Vector2 TownCenter = new Vector2(20f, 15f);

    // ------------------------------------------------------------------ deterministic random

    public static uint Hash(int seed, int x, int y, int salt)
    {
        unchecked
        {
            uint h = (uint)seed * 0x9E3779B1u;
            h ^= (uint)x * 0x85EBCA77u; h = (h << 13) | (h >> 19);
            h ^= (uint)y * 0xC2B2AE3Du; h = (h << 11) | (h >> 21);
            h ^= (uint)salt * 0x27D4EB2Fu;
            h ^= h >> 15; h *= 0x2C1B3C6Du; h ^= h >> 12; h *= 0x297A2D39u; h ^= h >> 15;
            return h == 0 ? 1u : h;
        }
    }

    public class Rng
    {
        uint s;
        public Rng(uint seed) { s = seed == 0 ? 1u : seed; }
        public uint NextU() { unchecked { s ^= s << 13; s ^= s >> 17; s ^= s << 5; return s; } }
        public float Value => (NextU() & 0xFFFFFF) / 16777216f;
        public int Range(int min, int maxExclusive) => maxExclusive <= min ? min : min + (int)(NextU() % (uint)(maxExclusive - min));
        public float Range(float min, float max) => min + Value * (max - min);
        public T Pick<T>(IList<T> list) => list[Range(0, list.Count)];
    }

    /// <summary>Smooth value noise in 0..1 (scale in tiles).</summary>
    public static float Noise(int seed, float x, float y, float scale, int salt)
    {
        float fx = x / scale, fy = y / scale;
        int x0 = Mathf.FloorToInt(fx), y0 = Mathf.FloorToInt(fy);
        float tx = fx - x0, ty = fy - y0;
        tx = tx * tx * (3 - 2 * tx); ty = ty * ty * (3 - 2 * ty);
        float a = (Hash(seed, x0, y0, salt) & 0xFFFF) / 65535f, b = (Hash(seed, x0 + 1, y0, salt) & 0xFFFF) / 65535f;
        float c = (Hash(seed, x0, y0 + 1, salt) & 0xFFFF) / 65535f, d = (Hash(seed, x0 + 1, y0 + 1, salt) & 0xFFFF) / 65535f;
        return Mathf.Lerp(Mathf.Lerp(a, b, tx), Mathf.Lerp(c, d, tx), ty);
    }

    public static int FloorDiv(int a, int b) => a >= 0 ? a / b : -((-a + b - 1) / b);

    // ------------------------------------------------------------------ roads (they continue the town's exits forever)

    static float Wiggle(int seed, float t, int salt)
    {
        float ramp = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 12f));
        float ph = (Hash(seed, salt, 0, 77) & 1023) / 163f;
        return ramp * (Mathf.Sin(t / 17f + ph) * 1.8f + Mathf.Sin(t / 6.3f + ph * 2f) * 0.7f);
    }

    public static float EastRoadY(int seed, float x) => 12.5f + Wiggle(seed, x - Town.xMax, 1);
    public static float WestRoadY(int seed, float x) => 12.5f + Wiggle(seed, Town.xMin - x, 2);
    public static float SouthRoadX(int seed, float y) => 20.5f + Wiggle(seed, Town.yMin - y, 3);
    public static float NorthRoadX(int seed, float y) => 17f + Wiggle(seed, y - Town.yMax, 4);

    /// <summary>Is the grid vertex (vx, vy) dirt road (outside the town)?</summary>
    public static bool RoadVertex(int seed, int vx, int vy)
    {
        const float hw = 0.75f;
        if (vx >= Town.xMax && Mathf.Abs(vy - EastRoadY(seed, vx)) <= hw) return true;
        if (vx <= Town.xMin && Mathf.Abs(vy - WestRoadY(seed, vx)) <= hw) return true;
        if (vy <= Town.yMin && Mathf.Abs(vx - SouthRoadX(seed, vy)) <= hw) return true;
        if (vy >= Town.yMax && Mathf.Abs(vx - NorthRoadX(seed, vy)) <= hw) return true;
        return false;
    }

    // ------------------------------------------------------------------ landmarks (moved out of town)

    public class Landmark
    {
        public string id, sprite, action, label;
        public Vector2 pos;         // sprite pivot (bottom centre)
        public Vector2 door;
        public string[] frames;
        public float fps;
        public float clear;         // radius kept free of trees
    }

    /// <summary>The Old Mine (bosses) about 4.5 chunks east of town and the Hidden Portal about 4.5 chunks north.</summary>
    public static List<Landmark> Landmarks(int seed)
    {
        float bx = Town.xMax + 4.5f * ChunkSize;
        float by = Mathf.Round((EastRoadY(seed, bx) + 1.3f) * 4f) / 4f;
        float py = Town.yMax + 4.5f * ChunkSize;
        float px = Mathf.Round((NorthRoadX(seed, py) + 2.6f) * 4f) / 4f;
        var portalFrames = new string[9];
        for (int i = 0; i < 9; i++) portalFrames[i] = "bld_portal_" + i;
        return new List<Landmark>
        {
            new Landmark { id = "boss", sprite = "bld_mine", action = "boss", label = "THE OLD MINE", pos = new Vector2(bx, by), door = new Vector2(bx + 2f / 32f * 1f, by - 0.5f), clear = 5f },
            new Landmark { id = "portal", sprite = "bld_portal_0", action = "hidden", label = "HIDDEN PORTAL", pos = new Vector2(px, py), door = new Vector2(px, py - 0.6f), frames = portalFrames, fps = 6.7f, clear = 3.5f },
        };
    }

    public static Vector2? LandmarkPos(int seed, string id)
    {
        foreach (var l in Landmarks(seed)) if (l.id == id) return l.door;
        return null;
    }

    // ------------------------------------------------------------------ chunk content

    public class Prop { public string sprite; public Vector2 pos; }
    public class Animal { public string kind; public Vector2 home; }

    public class Chunk
    {
        public int cx, cy;
        public bool[] dirt = new bool[(ChunkSize + 1) * (ChunkSize + 1)]; // vertices (x, y) of the chunk, row-major from the bottom
        public readonly List<Prop> props = new List<Prop>();
        public readonly List<Animal> animals = new List<Animal>();
        public readonly List<NpcInfo> npcs = new List<NpcInfo>();
        public readonly List<Landmark> landmarks = new List<Landmark>();
        public readonly List<Vector2> campfires = new List<Vector2>();
        public bool Dirt(int lx, int ly) => dirt[ly * (ChunkSize + 1) + lx];
    }

    static readonly string[] Forest = { "obj_tree", "obj_tree", "obj_bigtree", "obj_smalltree", "obj_pine", "obj_bush", "obj_tallbush" };
    static readonly string[] Pines = { "obj_fp_pine", "obj_fp_pine2", "obj_fp_pine3", "obj_pine", "obj_fp_pine" };
    static readonly string[] Rocky = { "obj_fp_rock", "obj_boulder", "obj_rock", "obj_stump", "obj_stump2", "obj_fp_bare", "obj_bush" };
    static readonly string[] Meadow = { "obj_bush", "obj_tallbush", "obj_rock", "obj_stump2", "obj_fp_grass", "obj_smalltree" };
    static readonly string[] ForestAnimals = { "deer", "stag", "fox", "boar", "bear", "wolf", "bird" };
    static readonly string[] MeadowAnimals = { "bunny", "bunny", "bird", "deer", "fox" };

    static bool InTown(Vector2 p, float margin) =>
        p.x > Town.xMin - margin && p.x < Town.xMax + margin && p.y > Town.yMin - margin && p.y < Town.yMax + margin;

    public static Chunk Generate(int seed, int cx, int cy)
    {
        var ch = new Chunk { cx = cx, cy = cy };
        int ox = cx * ChunkSize, oy = cy * ChunkSize;
        var landmarks = Landmarks(seed);
        foreach (var l in landmarks)
            if (FloorDiv(Mathf.FloorToInt(l.pos.x), ChunkSize) == cx && FloorDiv(Mathf.FloorToInt(l.pos.y), ChunkSize) == cy) ch.landmarks.Add(l);

        for (int ly = 0; ly <= ChunkSize; ly++)
            for (int lx = 0; lx <= ChunkSize; lx++)
                ch.dirt[ly * (ChunkSize + 1) + lx] = RoadVertex(seed, ox + lx, oy + ly);

        var rng = new Rng(Hash(seed, cx, cy, 1));
        var taken = new List<(Vector2 p, float r)>();
        foreach (var l in landmarks) taken.Add((l.pos + new Vector2(0f, 1.5f), l.clear));

        bool FreeSpot(Vector2 p, float r)
        {
            if (InTown(p, 1.5f)) return false;
            if (Vector2.Distance(p, TownCenter) < 3f) return false;
            // keep off the road (and its edge)
            for (int vy = Mathf.FloorToInt(p.y - 1.2f); vy <= Mathf.CeilToInt(p.y + 1.2f); vy++)
                for (int vx = Mathf.FloorToInt(p.x - 1.2f); vx <= Mathf.CeilToInt(p.x + 1.2f); vx++)
                    if (RoadVertex(seed, vx, vy) && Vector2.Distance(new Vector2(vx, vy), p) <= 1.3f) return false;
            foreach (var t in taken) if (Vector2.Distance(t.p, p) < t.r + r) return false;
            return true;
        }

        Vector2 center = new Vector2(ox + ChunkSize / 2f, oy + ChunkSize / 2f);
        float trees = Noise(seed, center.x, center.y, 48f, 11);   // how wooded
        float pines = Noise(seed, center.x, center.y, 70f, 12);   // pine woods
        float rocks = Noise(seed, center.x, center.y, 55f, 13);   // rocky ground
        string[] pool = pines > 0.62f ? Pines : rocks > 0.66f ? Rocky : trees < 0.35f ? Meadow : Forest;
        int count = Mathf.RoundToInt(Mathf.Lerp(6f, 30f, trees));

        // NPCs first (they need room), then trees and props
        int npcCount = InTown(center, 4f) ? 0 : 1 + (rng.Value < 0.4f ? 1 : 0);
        for (int i = 0, tries = 0; i < npcCount && tries < 40; tries++)
        {
            var p = new Vector2(ox + 2f + Mathf.Round(rng.Range(0f, ChunkSize - 4f) * 4f) / 4f, oy + 2f + Mathf.Round(rng.Range(0f, ChunkSize - 4f) * 4f) / 4f);
            if (!FreeSpot(p, 2.2f)) continue;
            var npc = NpcInfo.Make(seed, cx, cy, i, p);
            if (npc == null) { i++; continue; }
            ch.npcs.Add(npc);
            taken.Add((p, 2.2f));
            if (rng.Value < 0.35f)
            {
                var fire = p + new Vector2(rng.Value < 0.5f ? -1.25f : 1.25f, -0.25f);
                ch.campfires.Add(fire);
                taken.Add((fire, 0.8f));
            }
            i++;
        }

        for (int i = 0; i < count * 3 && ch.props.Count < count; i++)
        {
            var p = new Vector2(ox + Mathf.Round(rng.Range(0.5f, ChunkSize - 0.5f) * 4f) / 4f, oy + Mathf.Round(rng.Range(0.5f, ChunkSize - 0.5f) * 4f) / 4f); // inside the chunk: its collision stays in its own grid
            string s = rng.Pick(pool);
            float r = s.Contains("tree") || s.Contains("pine") ? 1.4f : s == "obj_fp_rock" ? 1.6f : 0.9f;
            if (!FreeSpot(p, r)) continue;
            ch.props.Add(new Prop { sprite = s, pos = p });
            taken.Add((p, r));
        }

        int animals = InTown(center, 2f) ? 0 : rng.Range(0, pool == Meadow ? 4 : 3);
        for (int i = 0; i < animals; i++)
        {
            var p = new Vector2(ox + rng.Range(2f, ChunkSize - 2f), oy + rng.Range(2f, ChunkSize - 2f));
            if (InTown(p, 2f)) continue;
            ch.animals.Add(new Animal { kind = rng.Pick(pool == Meadow ? MeadowAnimals : ForestAnimals), home = p });
        }
        return ch;
    }
}
