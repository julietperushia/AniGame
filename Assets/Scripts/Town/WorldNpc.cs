using UnityEngine;

/// <summary>
/// A wandering NPC standing in the world: Super Retro World character (3 frames x 4 directions, RPG Maker layout),
/// stepping in place, turning to face the hero when they come close.
/// </summary>
public class WorldNpc : MonoBehaviour
{
    public NpcInfo npc;
    public TownScreen.Spot spot;
    public SpriteRenderer Renderer { get; private set; }
    TownScreen town;
    Sprite[] frames;          // [dir * 3 + f], dir: 0 down, 1 left, 2 right, 3 up
    int dir;
    float t, turnT;
    static readonly int[] Step = { 1, 0, 1, 2 };

    public bool Init(NpcInfo info, TownScreen owner)
    {
        npc = info; town = owner;
        var sheet = PixelArt.Sheet("sheet_npc_" + Mathf.Clamp(info.sheet, 0, 3), 32, 40, new Vector2(0.5f, 0.05f));
        if (sheet == null || sheet.Length < 96) return false;   // 12 columns x 8 rows
        int col = info.character % 4, row = info.character / 4;
        frames = new Sprite[12];
        for (int d = 0; d < 4; d++)
            for (int f = 0; f < 3; f++)
                frames[d * 3 + f] = sheet[(row * 4 + d) * 12 + col * 3 + f];
        Renderer = gameObject.AddComponent<SpriteRenderer>();
        transform.position = PixelArt.Snap(info.pos);
        Renderer.sortingOrder = PixelArt.SortOrder(info.pos.y);
        Renderer.sprite = frames[1];
        t = Random.value * 4f;
        dir = 0;
        return true;
    }

    void Update()
    {
        if (frames == null) return;
        t += Time.deltaTime * 2.5f;
        turnT -= Time.deltaTime;
        if (town != null && town.HasHero)
        {
            Vector2 to = town.HeroFeet - npc.pos;
            if (to.sqrMagnitude < 3.5f * 3.5f)
            {
                dir = Mathf.Abs(to.x) > Mathf.Abs(to.y) ? (to.x < 0 ? 1 : 2) : (to.y < 0 ? 0 : 3);
                turnT = 2f;
            }
            else if (turnT <= 0f)
            {
                turnT = Random.Range(2.5f, 6f);
                dir = Random.value < 0.6f ? 0 : Random.Range(0, 4); // mostly looks at the camera
            }
        }
        var s = frames[dir * 3 + Step[Mathf.FloorToInt(t) % 4]];
        if (s != null && Renderer.sprite != s) Renderer.sprite = s;
    }
}
