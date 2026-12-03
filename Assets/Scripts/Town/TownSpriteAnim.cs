using UnityEngine;

/// <summary>Loops a few pixel-art frames on a SpriteRenderer (portal swirl, NPCs breathing).</summary>
public class TownSpriteAnim : MonoBehaviour
{
    Sprite[] frames;
    float fps, t;
    SpriteRenderer sr;
    /// <summary>Playback speed multiplier (the portal spins faster when the hero steps in).</summary>
    public float speed = 1f;

    public void Init(string[] names, float framesPerSecond, float phase = 0f)
    {
        sr = GetComponent<SpriteRenderer>();
        frames = new Sprite[names.Length];
        for (int i = 0; i < names.Length; i++) frames[i] = PixelArt.Get(names[i]);
        fps = framesPerSecond;
        t = phase * names.Length;
    }

    void Update()
    {
        if (sr == null || frames == null || frames.Length == 0) return;
        t += Time.deltaTime * fps * speed;
        var f = frames[Mathf.FloorToInt(t) % frames.Length];
        if (f != null && sr.sprite != f) sr.sprite = f;
    }
}
