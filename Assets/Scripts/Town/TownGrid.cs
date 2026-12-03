using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Where the hero can walk, for the town and the endless world around it: the town's walk grid (town_layout.json)
/// plus one grid per loaded world chunk. Cells are 8 px (a quarter tile); a cell of a chunk that isn't loaded is
/// blocked. Collision tests for the hero's feet and A* path finding (in a window around the hero) for click-to-walk.
/// </summary>
public class TownGrid
{
    public readonly float cs;              // cell size in tiles
    public readonly int cellsPerTile;
    readonly int townW, townH;             // town grid size in cells
    readonly bool[] town;
    readonly int chunkCells;               // cells along a chunk side
    readonly Dictionary<long, bool[]> chunks = new Dictionary<long, bool[]>();

    /// <summary>The feet box: centred FootOffset above the sprite pivot, FootHalf wide/high.</summary>
    public static readonly Vector2 FootHalf = new Vector2(0.27f, 0.11f);
    public const float FootOffset = 0.14f;

    public TownGrid(TownLayout l)
    {
        cs = l.cell / (float)l.tile;
        cellsPerTile = Mathf.RoundToInt(1f / cs);
        townW = l.gridW; townH = l.gridH;
        town = new bool[townW * townH];
        for (int r = 0; r < townH; r++)
        {
            string row = l.grid != null && r < l.grid.Length ? l.grid[r] : null;
            for (int c = 0; c < townW; c++) town[r * townW + c] = row != null && c < row.Length && row[c] == '1';
        }
        chunkCells = WorldGen.ChunkSize * cellsPerTile;
    }

    static long Key(int cx, int cy) => ((long)cx << 32) ^ (uint)cy;

    /// <summary>A loaded world chunk: walk[r * chunkCells + c], r from the bottom.</summary>
    public void SetChunk(int cx, int cy, bool[] walk) => chunks[Key(cx, cy)] = walk;
    public void RemoveChunk(int cx, int cy) => chunks.Remove(Key(cx, cy));
    public bool[] NewChunkArray()
    {
        var a = new bool[chunkCells * chunkCells];
        for (int i = 0; i < a.Length; i++) a[i] = true;
        return a;
    }
    public int ChunkCells => chunkCells;

    /// <summary>Is the cell (global cell coordinates, may be negative) walkable?</summary>
    public bool Walk(int c, int r)
    {
        if (c >= 0 && r >= 0 && c < townW && r < townH) return town[r * townW + c];
        int cx = WorldGen.FloorDiv(c, chunkCells), cy = WorldGen.FloorDiv(r, chunkCells);
        if (!chunks.TryGetValue(Key(cx, cy), out var a)) return false;
        return a[(r - cy * chunkCells) * chunkCells + (c - cx * chunkCells)];
    }

    /// <summary>Town cells inside the town rectangle (the world generator leaves them alone).</summary>
    public bool InTownCells(int c, int r) => c >= 0 && r >= 0 && c < townW && r < townH;

    public Vector2 CellCenter(int c, int r) => new Vector2((c + 0.5f) * cs, (r + 0.5f) * cs);
    public void InCell(Vector2 p, out int c, out int r) { c = Mathf.FloorToInt(p.x / cs); r = Mathf.FloorToInt(p.y / cs); }

    /// <summary>True when every cell under the box (centre, half size) is walkable.</summary>
    public bool BoxFree(Vector2 center, Vector2 half)
    {
        float x0 = center.x - half.x, x1 = center.x + half.x, y0 = center.y - half.y, y1 = center.y + half.y;
        int c0 = Mathf.FloorToInt(x0 / cs), c1 = Mathf.FloorToInt((x1 - 0.0001f) / cs);
        int r0 = Mathf.FloorToInt(y0 / cs), r1 = Mathf.FloorToInt((y1 - 0.0001f) / cs);
        for (int r = r0; r <= r1; r++)
            for (int c = c0; c <= c1; c++)
                if (!Walk(c, r)) return false;
        return true;
    }

    /// <summary>Feet position (sprite pivot) free?</summary>
    public bool FeetFree(Vector2 feet) => BoxFree(feet + new Vector2(0f, FootOffset), FootHalf);

    /// <summary>Nearest feet position where the hero fits (searching outwards), or the point itself.</summary>
    public Vector2 NearestFree(Vector2 feet, float maxRadius = 4f)
    {
        if (FeetFree(feet)) return feet;
        for (float rad = cs; rad <= maxRadius; rad += cs)
        {
            int steps = Mathf.Max(8, Mathf.RoundToInt(rad * 24f));
            float best = float.MaxValue; Vector2 found = feet; bool ok = false;
            for (int i = 0; i < steps; i++)
            {
                float a = i * Mathf.PI * 2f / steps;
                var p = feet + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rad;
                if (!FeetFree(p)) continue;
                float d = Mathf.Abs(p.y - feet.y) * 0.5f + Mathf.Abs(p.x - feet.x); // prefer the same row
                if (d < best) { best = d; found = p; ok = true; }
            }
            if (ok) return found;
        }
        return feet;
    }

    /// <summary>Can the feet slide in a straight line from a to b?</summary>
    public bool LineFree(Vector2 a, Vector2 b)
    {
        float len = Vector2.Distance(a, b);
        int n = Mathf.Max(1, Mathf.CeilToInt(len / 0.08f));
        for (int i = 1; i <= n; i++)
            if (!FeetFree(Vector2.Lerp(a, b, i / (float)n))) return false;
        return true;
    }

    // ------------------------------------------------------------------ A* in a window around start and goal

    int wx0, wy0, ww, wh;                   // window origin and size (cells)
    float[] gCost, fCost; int[] parent, heap, heapPos, stamp; int heapCount, searchId;
    sbyte[] passCache;                      // 0 unknown, 1 pass, 2 blocked

    bool PassFeet(int c, int r)
    {
        int lc = c - wx0, lr = r - wy0;
        if (lc < 0 || lr < 0 || lc >= ww || lr >= wh) return false;
        int i = lr * ww + lc;
        if (passCache[i] == 0) passCache[i] = (sbyte)(BoxFree(CellCenter(c, r), FootHalf) ? 1 : 2);
        return passCache[i] == 1;
    }

    bool NearestPassCell(Vector2 feetCenter, out int bc, out int br)
    {
        InCell(feetCenter, out int c, out int r);
        bc = br = int.MinValue;
        float best = float.MaxValue;
        for (int rad = 0; rad <= 12; rad++)
        {
            for (int dr = -rad; dr <= rad; dr++)
                for (int dc = -rad; dc <= rad; dc++)
                {
                    if (Mathf.Max(Mathf.Abs(dr), Mathf.Abs(dc)) != rad) continue;
                    int cc = c + dc, rr = r + dr;
                    if (!PassFeet(cc, rr)) continue;
                    float d = (CellCenter(cc, rr) - feetCenter).sqrMagnitude;
                    if (d < best) { best = d; bc = cc; br = rr; }
                }
            if (bc != int.MinValue) return true;
        }
        return false;
    }

    /// <summary>Feet positions from start to goal (smoothed), or null when there is no way (or it is too far).</summary>
    public List<Vector2> FindPath(Vector2 startFeet, Vector2 goalFeet)
    {
        var off = new Vector2(0f, FootOffset);
        InCell(startFeet + off, out int sc0, out int sr0);
        InCell(goalFeet + off, out int gc0, out int gr0);
        const int margin = 48, maxSide = 360;
        wx0 = Mathf.Min(sc0, gc0) - margin; wy0 = Mathf.Min(sr0, gr0) - margin;
        ww = Mathf.Abs(sc0 - gc0) + 2 * margin + 1; wh = Mathf.Abs(sr0 - gr0) + 2 * margin + 1;
        if (ww > maxSide || wh > maxSide) return null;
        int n = ww * wh;
        if (gCost == null || gCost.Length < n)
        {
            gCost = new float[n]; fCost = new float[n]; parent = new int[n]; heap = new int[n]; heapPos = new int[n]; stamp = new int[n];
            passCache = new sbyte[n];
            searchId = 0;
        }
        System.Array.Clear(passCache, 0, n);
        if (!NearestPassCell(startFeet + off, out int sc, out int sr)) return null;
        if (!NearestPassCell(goalFeet + off, out int gc, out int gr)) return null;
        searchId++;
        int start = (sr - wy0) * ww + (sc - wx0), goal = (gr - wy0) * ww + (gc - wx0);
        heapCount = 0;
        Open(start, 0f, H(sc, sr, gc, gr), -1);
        bool found = false;
        int guard = 0;
        while (heapCount > 0 && guard++ < 60000)
        {
            int cur = Pop();
            if (cur == goal) { found = true; break; }
            int cc = cur % ww + wx0, cr = cur / ww + wy0;
            for (int dr = -1; dr <= 1; dr++)
                for (int dc = -1; dc <= 1; dc++)
                {
                    if (dc == 0 && dr == 0) continue;
                    int nc = cc + dc, nr = cr + dr;
                    if (!PassFeet(nc, nr)) continue;
                    if (dc != 0 && dr != 0 && (!PassFeet(cc + dc, cr) || !PassFeet(cc, cr + dr))) continue; // no corner cutting
                    float g = gCost[cur] + (dc != 0 && dr != 0 ? 1.4142f : 1f);
                    int ni = (nr - wy0) * ww + (nc - wx0);
                    if (stamp[ni] == searchId && g >= gCost[ni]) continue;
                    Open(ni, g, g + H(nc, nr, gc, gr), cur);
                }
        }
        if (!found) return null;

        var cells = new List<Vector2>();
        for (int i = goal; i != -1; i = parent[i]) cells.Add(CellCenter(i % ww + wx0, i / ww + wy0) - off);
        cells.Reverse();
        cells[0] = startFeet;
        if (FeetFree(goalFeet) && LineFree(cells[cells.Count - 1], goalFeet)) cells.Add(goalFeet);

        var path = new List<Vector2>();
        int at = 0;
        while (at < cells.Count - 1)
        {
            int far = at + 1;
            for (int j = cells.Count - 1; j > at + 1; j--)
                if (LineFree(cells[at], cells[j])) { far = j; break; }
            path.Add(cells[far]);
            at = far;
        }
        return path;
    }

    float H(int c, int r, int gc, int gr)
    {
        int dx = Mathf.Abs(c - gc), dy = Mathf.Abs(r - gr);
        return (dx + dy) + (1.4142f - 2f) * Mathf.Min(dx, dy);
    }

    void Open(int i, float g, float f, int from)
    {
        bool inHeap = stamp[i] == searchId && heapPos[i] >= 0;
        stamp[i] = searchId;
        gCost[i] = g; fCost[i] = f; parent[i] = from;
        if (!inHeap) { heap[heapCount] = i; heapPos[i] = heapCount; heapCount++; }
        Up(heapPos[i]);
    }

    int Pop()
    {
        int top = heap[0];
        heapPos[top] = -1;
        heapCount--;
        if (heapCount > 0) { heap[0] = heap[heapCount]; heapPos[heap[0]] = 0; Down(0); }
        return top;
    }

    void Up(int k)
    {
        while (k > 0)
        {
            int p = (k - 1) / 2;
            if (fCost[heap[p]] <= fCost[heap[k]]) break;
            Swap(k, p); k = p;
        }
    }

    void Down(int k)
    {
        while (true)
        {
            int l = k * 2 + 1, r = l + 1, m = k;
            if (l < heapCount && fCost[heap[l]] < fCost[heap[m]]) m = l;
            if (r < heapCount && fCost[heap[r]] < fCost[heap[m]]) m = r;
            if (m == k) break;
            Swap(k, m); k = m;
        }
    }

    void Swap(int a, int b)
    {
        int t = heap[a]; heap[a] = heap[b]; heap[b] = t;
        heapPos[heap[a]] = a; heapPos[heap[b]] = b;
    }
}
