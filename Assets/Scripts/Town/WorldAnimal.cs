using UnityEngine;

/// <summary>A forest animal (Minifolks): rests, then wanders a few tiles around its home. Purely for life: it
/// doesn't block the hero and can't be fought.</summary>
public class WorldAnimal : MonoBehaviour
{
    Sprite[] idle, walk;
    SpriteRenderer sr;
    TownGrid grid;
    Vector2 home, pos, target;
    float speed, t, wait;
    bool moving;

    public void Init(WorldGen.Animal a, Sprite[] idleFrames, Sprite[] walkFrames, TownGrid g, float tilesPerSecond)
    {
        idle = idleFrames; walk = walkFrames; grid = g;
        home = pos = target = a.home;
        speed = tilesPerSecond;
        sr = gameObject.AddComponent<SpriteRenderer>();
        sr.sprite = idle.Length > 0 ? idle[0] : null;
        wait = Random.Range(0.5f, 3f);
        t = Random.value * 4f;
        Apply();
    }

    void Update()
    {
        if (sr == null) return;
        float dt = Time.deltaTime;
        t += dt * (moving ? 8f : 5f);
        if (moving)
        {
            Vector2 to = target - pos;
            float step = speed * dt;
            if (to.magnitude <= step) { pos = target; moving = false; wait = Random.Range(1.5f, 5f); }
            else
            {
                pos += to.normalized * step;
                sr.flipX = to.x < 0f; // the sheets face right
            }
        }
        else if ((wait -= dt) <= 0f)
        {
            for (int i = 0; i < 6; i++)
            {
                var p = home + Random.insideUnitCircle * 3.5f;
                if (grid == null || (grid.FeetFree(p) && grid.LineFree(pos, p))) { target = p; moving = true; break; }
            }
            if (!moving) wait = Random.Range(1f, 3f);
        }
        Apply();
    }

    void Apply()
    {
        var set = moving && walk.Length > 0 ? walk : idle;
        if (set.Length > 0) sr.sprite = set[Mathf.FloorToInt(t) % set.Length];
        transform.position = PixelArt.Snap(pos);
        sr.sortingOrder = PixelArt.SortOrder(pos.y);
    }
}
