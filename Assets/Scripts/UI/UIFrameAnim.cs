using UnityEngine;
using UnityEngine.UI;

/// <summary>Loops pixel-art frames on a UI Image (the Hidden Location crystal).</summary>
public class UIFrameAnim : MonoBehaviour
{
    Sprite[] frames;
    float fps, t;
    Image image;

    public static UIFrameAnim Add(Image img, Sprite[] frames, float fps)
    {
        var a = img.gameObject.AddComponent<UIFrameAnim>();
        a.image = img; a.frames = frames; a.fps = fps;
        if (frames != null && frames.Length > 0 && frames[0] != null) img.sprite = frames[0];
        return a;
    }

    /// <summary>The 9 frames of the portal crystal (Resources/Pixel/bld_portal_0..8), or null if missing.</summary>
    public static Sprite[] PortalFrames()
    {
        var list = new System.Collections.Generic.List<Sprite>();
        for (int i = 0; i < 16; i++)
        {
            if (Resources.Load<Texture2D>("Pixel/bld_portal_" + i) == null) break;
            list.Add(PixelArt.Get("bld_portal_" + i));
        }
        return list.Count > 0 ? list.ToArray() : null;
    }

    void Update()
    {
        if (image == null || frames == null || frames.Length == 0) return;
        t += Time.unscaledDeltaTime * fps;
        var f = frames[Mathf.FloorToInt(t) % frames.Length];
        if (f != null && image.sprite != f) image.sprite = f;
    }
}
