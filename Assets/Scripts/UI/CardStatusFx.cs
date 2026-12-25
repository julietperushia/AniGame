using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Battle (Dec 2026): buffs and debuffs drawn ON the card, so a player sees at a glance what is going on: a see-through
/// shield for Endurance, a burning fire emblem on top for Burn (with the stack count), frost for Freeze, poison bubbles,
/// orbiting stars for Stun, floating Z's for Sleep, chains for Silence, smoke over the eyes for Blind, Saturn's rings...
/// Sprites are in Resources/StatusFx (drawn by the art script, see Docs/art). Everything follows the bound fighter's state
/// (<see cref="Apply"/>, called from CardView.RefreshLive) and fades in / out; a new effect plays a sound on the first card of
/// a side. Animations run on real time (Update), or on a given clock for edit-mode previews (<see cref="Tick"/>).
/// </summary>
public class CardStatusFx : MonoBehaviour
{
    // ---------------------------------------------------------------- sprites
    static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();
    public static Sprite Get(string name)
    {
        if (!cache.TryGetValue(name, out var s) || s == null)
        {
            s = Resources.Load<Sprite>("StatusFx/" + name);
            cache[name] = s;
        }
        return s;
    }
    static Sprite Flame(int i) => Get("fx_flame_" + (((i % 8) + 8) % 8));

    public const int FlameFrames = 8;

    // ---------------------------------------------------------------- layers and effects
    CardView view;
    RectTransform backLayer, artLayer, frontLayer, topLayer;
    readonly Dictionary<string, Fx> fx = new Dictionary<string, Fx>();
    readonly List<string> emblemOrder = new List<string>();
    float clock;
    bool manualClock;
    bool soundsOn;

    class Fx
    {
        public RectTransform root;
        public CanvasGroup group;
        public float alpha, target, born = -10f;
        public System.Action<Fx, float> tick;
        public readonly List<RectTransform> parts = new List<RectTransform>();
        public readonly List<Graphic> graphics = new List<Graphic>();
        public Text label;
        public int count;
        public float x;           // emblems: horizontal slot
    }

    /// <summary>The overlay of a card view (made on first use).</summary>
    public static CardStatusFx For(CardView v)
    {
        if (v == null || v.body == null) return null;
        var f = v.GetComponent<CardStatusFx>();
        if (f == null) { f = v.gameObject.AddComponent<CardStatusFx>(); f.Build(v); }
        return f;
    }

    void Build(CardView v)
    {
        view = v;
        backLayer = Layer("FxBack", v.body);
        backLayer.SetSiblingIndex(0); // behind the card (runes, rings, auras)
        if (v.artBackground != null)
        {
            artLayer = Layer("FxArt", v.artBackground.transform);
            int artIndex = v.art != null ? v.art.transform.GetSiblingIndex() : 0;
            artLayer.SetSiblingIndex(artIndex + 1); // over the picture, under the chips
            artLayer.gameObject.AddComponent<RectMask2D>();
        }
        else artLayer = Layer("FxArt", v.body);
        frontLayer = Layer("FxFront", v.body); // over the whole card (shield, glows, the front of Saturn's rings)
        topLayer = Layer("FxTop", v.body);     // above the card: fire emblem, stars, Z's
        if (v.flash != null) { frontLayer.SetSiblingIndex(v.flash.transform.GetSiblingIndex()); topLayer.SetAsLastSibling(); }
    }

    static RectTransform Layer(string name, Transform parent)
    {
        var rt = UIFactory.CreateRect(name, parent);
        UIFactory.Stretch(rt);
        return rt;
    }

    // ---------------------------------------------------------------- state -> effects

    /// <summary>Shows the effects of the fighter's current state. member (3v3): the card this view shows (its own rings / guardian).
    /// sounds: play a sound when an effect appears (only one card per side). instant: no fade (previews).</summary>
    public void Apply(CardRuntime rt, TeamMember member, bool sounds, bool instant = false)
    {
        if (rt == null) { Clear(); return; }
        soundsOn = sounds;
        if (rt.health <= 0) { AllOff(instant); return; } // a defeated card drops its effects
        Set("endure", rt.hasEndurance, instant, "block");
        Set("barrier", rt.shield > 0, instant, null);
        Set("cloud", rt.shield > 0 && rt.cloudBurn > 0, instant, null);
        SetCount("burn", rt.burnStacks, instant, "debuff");
        Set("burn_edge", rt.burnStacks > 0, instant, null);
        SetCount("poison", rt.poisonStacks, instant, "debuff");
        Set("poison_fx", rt.poisonStacks > 0, instant, null);
        SetCount("bleed", rt.bleedStacks, instant, "debuff");
        Set("bleed_fx", rt.bleedStacks > 0, instant, null);
        Set("frozen", rt.frozen, instant, "debuff");
        Set("stun", rt.isStunned, instant, "debuff");
        Set("sleep", rt.sleepTurns > 0, instant, "debuff");
        Set("silence", rt.silenceTurns > 0, instant, "chains");
        Set("blind", rt.blindTurns > 0, instant, "debuff");
        Set("regen", rt.regenerationStacks > 0, instant, "buff_gain");
        Set("hypno", rt.hypnoStacks > 0, instant, "debuff");
        Set("hex", rt.hexTurns > 0, instant, "debuff");
        Set("marked", rt.markedTurns > 0, instant, "debuff");
        Set("mirror", rt.mirrorCoatTurns > 0, instant, "buff_gain");
        Set("charged", rt.chargeStrikeReady || rt.chargeStored > 0, instant, null);
        Set("immune", rt.debuffImmuneTurns > 0, instant, "buff_gain");
        bool ownRing = rt.saturnRings > 0 && OwnsTalent<Saturn>(rt, member);
        Set("ring_b", ownRing, instant, "buff_gain");
        Set("ring_f", ownRing, instant, null);
        Set("dragon", rt.dragonAwake && OwnsTalent<AzureDragon>(rt, member), instant, "awaken");
        Set("tiger", GuardianAwake<WhiteTiger>(rt, member, t => t.IsAwake(rt)), instant, "awaken");
        Set("bird", GuardianAwake<VermilionBird>(rt, member, t => t.IsAwake(rt)), instant, "awaken");
        bool tortoise = GuardianAwake<BlackTortoise>(rt, member, t => t.IsAwake(rt));
        Set("tortoise", tortoise, instant, "awaken");
        Set("tortoise_p", tortoise, instant, null);
        LayoutEmblems();
        if (instant) Tick(clock);
    }

    /// <summary>3v3: the talent belongs to this card (1v1: the fighter has it).</summary>
    static bool OwnsTalent<T>(CardRuntime rt, TeamMember member) where T : Talent
    {
        foreach (var t in rt.talents)
            if (t is T) return member == null || !rt.IsTeam || rt.OwnerOf(t) == null || rt.OwnerOf(t) == member;
        return false;
    }

    static bool GuardianAwake<T>(CardRuntime rt, TeamMember member, System.Func<T, bool> awake) where T : Talent
    {
        foreach (var t in rt.talents)
            if (t is T g && awake(g)) return member == null || !rt.IsTeam || rt.OwnerOf(t) == null || rt.OwnerOf(t) == member;
        return false;
    }

    /// <summary>Hides every effect at once (cards outside battle).</summary>
    public void Clear()
    {
        foreach (var f in fx.Values)
        {
            f.target = 0f; f.alpha = 0f;
            if (f.group != null) f.group.alpha = 0f;
            if (f.root != null) f.root.gameObject.SetActive(false);
        }
    }

    void AllOff(bool instant)
    {
        foreach (var f in fx.Values)
        {
            f.target = 0f;
            if (instant) f.alpha = 0f;
        }
        if (instant) Tick(clock);
    }

    public bool IsShown(string key) => fx.TryGetValue(key, out var f) && f.target > 0f;

    /// <summary>Keys of the effects shown now (tests).</summary>
    public List<string> Shown()
    {
        var list = new List<string>();
        foreach (var kv in fx) if (kv.Value.target > 0f) list.Add(kv.Key);
        list.Sort(System.StringComparer.Ordinal);
        return list;
    }

    void Set(string key, bool on, bool instant, string sound)
    {
        fx.TryGetValue(key, out var f);
        if (!on && f == null) return;
        if (f == null) f = Make(key);
        if (f == null) return;
        bool was = f.target > 0f;
        f.target = on ? 1f : 0f;
        if (on && !was)
        {
            f.born = clock;
            if (!instant && soundsOn && sound != null) SfxSynth.Play(sound, 0.55f, Random.Range(0.97f, 1.03f));
        }
        if (instant) f.alpha = f.target;
        if (on) f.root.gameObject.SetActive(true);
    }

    void SetCount(string key, int count, bool instant, string sound)
    {
        Set(key, count > 0, instant, sound);
        if (count > 0 && fx.TryGetValue(key, out var f))
        {
            if (f.count != count && f.label != null) f.label.text = count > 1 ? "x" + count : "";
            if (f.count > 0 && count > f.count) f.born = clock; // a new stack pops the emblem
            f.count = count;
        }
    }

    /// <summary>The emblems above the card (Burn, Poison, Bleed) sit side by side, centred.</summary>
    void LayoutEmblems()
    {
        emblemOrder.Clear();
        foreach (var k in new[] { "burn", "poison", "bleed" }) if (IsShown(k)) emblemOrder.Add(k);
        const float label = 30f, gap = 12f;
        float total = 0f;
        foreach (var k in emblemOrder) total += EmblemWidth(k) + label;
        total += gap * Mathf.Max(0, emblemOrder.Count - 1);
        float left = -total * 0.5f;
        foreach (var k in emblemOrder)
        {
            float w = EmblemWidth(k);
            fx[k].x = left + w * 0.5f;
            left += w + label + gap;
        }
    }

    static float EmblemWidth(string key) => key == "burn" ? 104f : 66f;

    // ---------------------------------------------------------------- animation

    void Update()
    {
        if (manualClock || !Application.isPlaying) return;
        clock = Time.unscaledTime;
        Step(Time.unscaledDeltaTime);
    }

    /// <summary>Edit-mode previews: draws every effect as it looks at time t (seconds).</summary>
    public void Tick(float t)
    {
        manualClock = !Application.isPlaying;
        clock = t;
        Step(10f);
    }

    void Step(float dt)
    {
        foreach (var f in fx.Values)
        {
            if (f.root == null) continue;
            if (!Mathf.Approximately(f.alpha, f.target)) f.alpha = Mathf.MoveTowards(f.alpha, f.target, dt * 4f);
            bool show = f.alpha > 0.001f;
            if (f.root.gameObject.activeSelf != show) f.root.gameObject.SetActive(show);
            if (!show) continue;
            float age = clock - f.born;
            float pop = age < 0.3f ? 1f + 0.18f * (1f - age / 0.3f) * (1f - age / 0.3f) : 1f; // appears with a small pop
            f.group.alpha = f.alpha;
            f.root.localScale = new Vector3(pop, pop, 1f);
            f.tick?.Invoke(f, clock);
        }
    }

    // ---------------------------------------------------------------- builders

    Fx NewFx(string key, RectTransform layer)
    {
        var root = UIFactory.CreateRect("Fx_" + key, layer);
        UIFactory.Stretch(root);
        var f = new Fx { root = root, group = root.gameObject.AddComponent<CanvasGroup>() };
        f.group.blocksRaycasts = false;
        f.group.interactable = false;
        f.group.alpha = 0f;
        fx[key] = f;
        return f;
    }

    Image Img(Fx f, string sprite, Color color, bool sliced = false)
    {
        var img = UIFactory.CreateImage(f.root, sprite, color, Get(sprite), sliced, false);
        img.raycastTarget = false;
        if (sliced && img.sprite != null) { img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = 1f; }
        f.parts.Add(img.rectTransform);
        f.graphics.Add(img);
        return img;
    }

    static void Anchor(RectTransform rt, float x0, float y0, float x1, float y1)
    {
        rt.anchorMin = new Vector2(x0, y0); rt.anchorMax = new Vector2(x1, y1);
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        rt.pivot = new Vector2(0.5f, 0.5f);
    }

    static void At(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size, Vector2? pivot = null)
    {
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = pivot ?? new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    static float Wave(float t, float speed, float phase = 0f) => Mathf.Sin(t * speed + phase);
    static float Frac(float x) => x - Mathf.Floor(x);
    /// <summary>Smooth pseudo-random 0..1 (flicker).</summary>
    static float Flicker(float t) => 0.5f + 0.25f * Mathf.Sin(t * 13.1f) + 0.15f * Mathf.Sin(t * 29.7f + 1.3f) + 0.1f * Mathf.Sin(t * 47.3f + 2.1f);

    Fx Make(string key)
    {
        switch (key)
        {
            case "endure": return Endure();
            case "barrier": return GlowFx(key, frontLayer, new Color(0.45f, 0.86f, 1f, 1f), -20f, (f, t) => f.graphics[0].canvasRenderer.SetAlpha(0.65f + 0.25f * Wave(t, 3f)));
            case "cloud": return CloudFx();
            case "burn": return Emblem(key, true, new Color(1f, 1f, 1f, 1f));
            case "burn_edge": return BurnEdge();
            case "poison": return Emblem(key, false, new Color(0.45f, 1f, 0.35f, 1f));
            case "poison_fx": return Rising(key, "fx_bubble", new Color(0.55f, 1f, 0.45f, 0.9f), 9, 0.42f, 18f, 36f, true);
            case "bleed": return Emblem(key, false, new Color(0.9f, 0.12f, 0.16f, 1f));
            case "bleed_fx": return Drips();
            case "frozen": return FullArt(key, "fx_frost", new Color(1f, 1f, 1f, 0.95f), (f, t) => f.graphics[0].canvasRenderer.SetAlpha(0.88f + 0.08f * Wave(t, 2f)));
            case "stun": return Stars();
            case "sleep": return Zzz();
            case "silence": return Chains();
            case "blind": return Smoke();
            case "regen": return Rising(key, "fx_plus", new Color(0.5f, 1f, 0.6f, 1f), 8, 0.32f, 22f, 38f, false);
            case "hypno": return Spin(key, artLayer, "fx_spiral", new Color(1f, 1f, 1f, 0.55f), 0.78f, -95f, false);
            case "hex": return Spin(key, backLayer, "fx_runes", new Color(0.78f, 0.45f, 1f, 0.8f), 1.28f, 12f, true);
            case "marked": return Reticle();
            case "mirror": return Mirror();
            case "charged": return GlowFx(key, frontLayer, new Color(1f, 0.62f, 0.15f, 1f), -16f, (f, t) => f.graphics[0].canvasRenderer.SetAlpha(0.35f + 0.6f * Flicker(t)));
            case "immune": return Immune();
            case "ring_b": return Ring(key, backLayer, "fx_ring_back");
            case "ring_f": return Ring(key, frontLayer, "fx_ring_front");
            case "dragon": return Aura(key, new Color(0.3f, 0.95f, 0.8f, 1f), new Color(0.55f, 1f, 0.9f, 0.9f), false);
            case "tiger": return Aura(key, new Color(1f, 0.95f, 0.6f, 1f), new Color(1f, 1f, 0.8f, 0.9f), true);
            case "bird": return Aura(key, new Color(1f, 0.5f, 0.15f, 1f), new Color(1f, 0.7f, 0.25f, 0.9f), false);
            case "tortoise": return GlowFx(key, backLayer, new Color(0.3f, 0.85f, 0.55f, 1f), -62f, (f, t) => f.graphics[0].canvasRenderer.SetAlpha(0.6f + 0.25f * Wave(t, 1.6f)));
            case "tortoise_p": return FullArt(key, "fx_hexplate", new Color(0.35f, 0.8f, 0.55f, 0.55f), null);
            default: return null;
        }
    }

    // Endurance: a see-through energy shield in front of the card, gently breathing.
    Fx Endure()
    {
        var f = NewFx("endure", frontLayer);
        var img = Img(f, "fx_shield", new Color(1f, 1f, 1f, 0.92f));
        img.preserveAspect = true;
        Anchor(img.rectTransform, 0.04f, 0.04f, 0.96f, 0.98f);
        f.tick = (x, t) =>
        {
            float s = 1f + 0.015f * Wave(t, 2.2f);
            x.parts[0].localScale = new Vector3(s, s, 1f);
            x.graphics[0].canvasRenderer.SetAlpha(0.7f + 0.16f * Wave(t, 1.7f));
        };
        return f;
    }

    // A soft glowing outline around the card (barriers, auras, charge).
    Fx GlowFx(string key, RectTransform layer, Color color, float outset, System.Action<Fx, float> tick)
    {
        var f = NewFx(key, layer);
        var img = Img(f, "fx_glowframe_9s", color, true);
        UIFactory.Stretch(img.rectTransform, outset, outset, outset, outset);
        f.tick = tick;
        return f;
    }

    Fx CloudFx()
    {
        var f = NewFx("cloud", frontLayer);
        var back = Img(f, "fx_cloud", new Color(1f, 0.93f, 0.78f, 0.8f));
        Anchor(back.rectTransform, -0.16f, -0.1f, 0.94f, 0.22f);
        var img = Img(f, "fx_cloud", new Color(1f, 0.97f, 0.88f, 0.95f));
        Anchor(img.rectTransform, 0.04f, -0.14f, 1.16f, 0.16f);
        f.tick = (x, t) =>
        {
            x.parts[0].anchoredPosition = new Vector2(14f * Wave(t, 0.37f), 3f * Wave(t, 0.7f));
            x.parts[1].anchoredPosition = new Vector2(-16f * Wave(t, 0.29f, 1.3f), 4f * Wave(t, 0.6f, 0.5f));
        };
        return f;
    }

    // Burn / Poison / Bleed: an emblem above the card with the stack count (Burn's is a living fire).
    Fx Emblem(string key, bool fire, Color color)
    {
        var f = NewFx(key, topLayer);
        var holder = UIFactory.CreateRect("Emblem", f.root);
        At(holder, new Vector2(0.5f, 1f), new Vector2(0f, 6f), fire ? new Vector2(112f, 140f) : new Vector2(70f, 88f), new Vector2(0.5f, 0f));
        f.parts.Add(holder);
        var glow = UIFactory.CreateImage(holder, "Glow", new Color(color.r, color.g * 0.7f, color.b * 0.5f, 0.5f), Get("fx_mote"));
        glow.raycastTarget = false;
        UIFactory.Stretch(glow.rectTransform, -50, -40, -50, -10);
        var img = UIFactory.CreateImage(holder, "Icon", fire ? Color.white : color, fire ? Flame(0) : Get("fx_drop"));
        img.raycastTarget = false;
        img.preserveAspect = true;
        UIFactory.Stretch(img.rectTransform);
        f.graphics.Add(img);
        var label = UIFactory.CreateText(holder, "Count", "", fire ? 34 : 28, Color.white, TextAnchor.LowerRight, FontStyle.Bold);
        UIFactory.Stretch(label.rectTransform, 0, 0, -34, -6);
        UIFactory.AddOutline(label, new Color(0f, 0f, 0f, 0.95f), 2f);
        label.raycastTarget = false;
        f.label = label;
        f.tick = (x, t) =>
        {
            var h = x.parts[0];
            h.anchoredPosition = new Vector2(x.x, 6f + 3f * Wave(t, 2.4f, x.x));
            if (fire)
            {
                ((Image)x.graphics[0]).sprite = Flame(Mathf.FloorToInt(t * 14f));
                float s = 1f + 0.04f * Flicker(t * 0.7f);
                h.localScale = new Vector3(s, s, 1f);
            }
        };
        return f;
    }

    // Burn: flames licking up from the bottom of the picture, more for more stacks.
    Fx BurnEdge()
    {
        var f = NewFx("burn_edge", artLayer);
        var glow = Img(f, "fx_mote", new Color(1f, 0.42f, 0.08f, 0.55f));
        Anchor(glow.rectTransform, -0.3f, -0.45f, 1.3f, 0.35f);
        for (int i = 0; i < 6; i++)
        {
            var img = Img(f, "fx_flame_0", Color.white);
            img.preserveAspect = true;
            float u = (i + 0.5f) / 6f;
            At(img.rectTransform, new Vector2(u, 0f), new Vector2(0f, -10f), new Vector2(84f, 110f), new Vector2(0.5f, 0f));
        }
        f.tick = (x, t) =>
        {
            int stacks = 1;
            if (fx.TryGetValue("burn", out var b)) stacks = Mathf.Max(1, b.count);
            int shown = Mathf.Clamp(stacks + 2, 3, 6);
            x.graphics[0].canvasRenderer.SetAlpha(0.45f + 0.2f * Flicker(t));
            for (int i = 1; i < x.graphics.Count; i++)
            {
                var img = (Image)x.graphics[i];
                bool on = (i - 1) < shown;
                img.enabled = on;
                if (!on) continue;
                img.sprite = Flame(Mathf.FloorToInt(t * 13f) + i * 3);
                float h = 0.75f + 0.35f * Flicker(t * 0.8f + i * 1.7f);
                x.parts[i].localScale = new Vector3(0.9f + 0.1f * h, h, 1f);
            }
        };
        return f;
    }

    // Particles rising through the picture (poison bubbles, healing pluses). Deterministic: position = f(time).
    Fx Rising(string key, string sprite, Color color, int n, float speed, float min, float max, bool wobble)
    {
        var f = NewFx(key, artLayer);
        var glow = Img(f, "fx_mote", new Color(color.r, color.g, color.b, 0.45f));
        Anchor(glow.rectTransform, -0.3f, -0.5f, 1.3f, 0.3f);
        for (int i = 0; i < n; i++)
        {
            var img = Img(f, sprite, color);
            float size = Mathf.Lerp(min, max, Frac(i * 0.618f));
            At(img.rectTransform, new Vector2(0f, 0f), Vector2.zero, new Vector2(size, size));
        }
        f.tick = (x, t) =>
        {
            var area = artLayer.rect;
            x.graphics[0].canvasRenderer.SetAlpha(0.55f + 0.2f * Wave(t, 2f));
            for (int i = 1; i < x.parts.Count; i++)
            {
                float ph = Frac(i * 0.37f + 0.13f);
                float p = Frac(t * speed + ph);
                float u = Frac(i * 0.618f + 0.21f);
                float px = area.width * (0.1f + 0.8f * u) + (wobble ? 10f * Mathf.Sin(t * 2.3f + i) : 0f);
                float py = p * area.height * 0.85f;
                x.parts[i].anchoredPosition = new Vector2(px, py);
                x.graphics[i].canvasRenderer.SetAlpha(Mathf.Sin(p * Mathf.PI));
            }
        };
        return f;
    }

    // Bleed: drops of blood running down from the top of the picture.
    Fx Drips()
    {
        var f = NewFx("bleed_fx", artLayer);
        for (int i = 0; i < 6; i++)
        {
            var img = Img(f, "fx_drop", new Color(0.8f, 0.05f, 0.1f, 0.95f));
            img.preserveAspect = true;
            At(img.rectTransform, new Vector2(0f, 1f), Vector2.zero, new Vector2(16f, 20f));
        }
        f.tick = (x, t) =>
        {
            var area = artLayer.rect;
            for (int i = 0; i < x.parts.Count; i++)
            {
                float p = Frac(t * 0.45f + Frac(i * 0.41f));
                float u = Frac(i * 0.618f + 0.05f);
                x.parts[i].anchoredPosition = new Vector2(area.width * (0.08f + 0.84f * u), -p * p * area.height * 0.7f - 6f);
                x.graphics[i].canvasRenderer.SetAlpha(1f - p);
            }
        };
        return f;
    }

    Fx FullArt(string key, string sprite, Color color, System.Action<Fx, float> tick)
    {
        var f = NewFx(key, artLayer);
        var img = Img(f, sprite, color);
        Anchor(img.rectTransform, 0f, 0f, 1f, 1f);
        f.tick = tick;
        return f;
    }

    // Stun: stars circling the character's head (top of the picture).
    Fx Stars()
    {
        var f = NewFx("stun", topLayer);
        for (int i = 0; i < 5; i++)
        {
            var img = Img(f, "fx_star", Color.white);
            At(img.rectTransform, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(44f, 44f));
        }
        f.tick = (x, t) =>
        {
            for (int i = 0; i < x.parts.Count; i++)
            {
                float a = t * 3.2f + i * Mathf.PI * 2f / x.parts.Count;
                float depth = 0.5f + 0.5f * Mathf.Sin(a);       // 1 = in front
                x.parts[i].anchoredPosition = new Vector2(Mathf.Cos(a) * 112f, -78f + Mathf.Sin(a) * 20f);
                float s = 0.7f + 0.4f * depth;
                x.parts[i].localScale = new Vector3(s, s, 1f);
                x.parts[i].localRotation = Quaternion.Euler(0f, 0f, t * 140f + i * 40f);
                x.graphics[i].canvasRenderer.SetAlpha(0.55f + 0.45f * depth);
            }
        };
        return f;
    }

    // Sleep: Z's floating out of the card's upper right side.
    Fx Zzz()
    {
        var f = NewFx("sleep", topLayer);
        for (int i = 0; i < 3; i++)
        {
            var z = UIFactory.CreateText(f.root, "Z", "Z", 40, new Color(0.78f, 0.82f, 1f), TextAnchor.MiddleCenter, FontStyle.Bold);
            z.raycastTarget = false;
            UIFactory.AddOutline(z, new Color(0.12f, 0.1f, 0.35f, 0.95f), 2.5f);
            At(z.rectTransform, new Vector2(1f, 1f), Vector2.zero, new Vector2(80f, 80f));
            f.parts.Add(z.rectTransform);
            f.graphics.Add(z);
        }
        f.tick = (x, t) =>
        {
            for (int i = 0; i < x.parts.Count; i++)
            {
                float p = Frac(t * 0.42f + i / 3f);
                x.parts[i].anchoredPosition = new Vector2(-46f + p * 96f + 8f * Mathf.Sin(t * 2f + i), -150f + p * 150f);
                float s = 0.55f + p * 0.75f;
                x.parts[i].localScale = new Vector3(s, s, 1f);
                x.parts[i].localRotation = Quaternion.Euler(0f, 0f, 12f - p * 20f);
                x.graphics[i].canvasRenderer.SetAlpha(Mathf.Sin(p * Mathf.PI));
            }
        };
        return f;
    }

    // Silence: two chains crossing the picture.
    Fx Chains()
    {
        var f = NewFx("silence", artLayer);
        for (int i = 0; i < 2; i++)
        {
            var img = Img(f, "fx_chain", Color.white);
            At(img.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(620f, 64f));
            img.rectTransform.localRotation = Quaternion.Euler(0f, 0f, i == 0 ? 30f : -30f);
        }
        f.tick = (x, t) =>
        {
            float sway = 1.5f * Wave(t, 1.3f);
            x.parts[0].localRotation = Quaternion.Euler(0f, 0f, 30f + sway);
            x.parts[1].localRotation = Quaternion.Euler(0f, 0f, -30f - sway);
        };
        return f;
    }

    // Blind: a dark mist drifting over the eyes (the upper part of the picture).
    Fx Smoke()
    {
        var f = NewFx("blind", artLayer);
        for (int i = 0; i < 2; i++)
        {
            var img = Img(f, "fx_smoke", new Color(1f, 1f, 1f, 0.95f));
            img.rectTransform.anchorMin = new Vector2(0f, 0.42f);
            img.rectTransform.anchorMax = new Vector2(1f, 0.9f);
            img.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            img.rectTransform.offsetMin = img.rectTransform.offsetMax = Vector2.zero;
        }
        f.tick = (x, t) =>
        {
            float w = artLayer.rect.width;
            float off = Frac(t * 0.06f) * w;
            x.parts[0].anchoredPosition = new Vector2(-off, 0f);
            x.parts[1].anchoredPosition = new Vector2(w - off, 0f);
        };
        return f;
    }

    Fx Spin(string key, RectTransform layer, string sprite, Color color, float size, float degPerSec, bool behind)
    {
        var f = NewFx(key, layer);
        var img = Img(f, sprite, color);
        img.preserveAspect = true;
        float w = CardView.Width * size;
        At(img.rectTransform, new Vector2(0.5f, behind ? 0.5f : 0.55f), Vector2.zero, new Vector2(w, w));
        f.tick = (x, t) => x.parts[0].localRotation = Quaternion.Euler(0f, 0f, t * degPerSec);
        return f;
    }

    // True Sight: a red target reticle over the card.
    Fx Reticle()
    {
        var f = NewFx("marked", artLayer);
        var img = Img(f, "fx_reticle", new Color(1f, 0.28f, 0.28f, 0.9f));
        At(img.rectTransform, new Vector2(0.5f, 0.55f), Vector2.zero, new Vector2(190f, 190f));
        f.tick = (x, t) =>
        {
            float s = 1f + 0.06f * Wave(t, 4f);
            x.parts[0].localScale = new Vector3(s, s, 1f);
            x.parts[0].localRotation = Quaternion.Euler(0f, 0f, t * 25f);
        };
        return f;
    }

    // Mirror Coat: a glassy light sweeping across the picture, a pale glow around the card.
    Fx Mirror()
    {
        var f = NewFx("mirror", artLayer);
        var img = Img(f, "fx_sheen", new Color(0.85f, 1f, 1f, 0.75f));
        img.rectTransform.anchorMin = new Vector2(0f, -0.2f);
        img.rectTransform.anchorMax = new Vector2(0f, 1.2f);
        img.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        img.rectTransform.sizeDelta = new Vector2(120f, 0f);
        img.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -18f);
        var tint = Img(f, "fx_mote", new Color(0.6f, 0.95f, 1f, 0.22f));
        Anchor(tint.rectTransform, -0.3f, -0.3f, 1.3f, 1.3f);
        f.tick = (x, t) =>
        {
            float w = artLayer.rect.width;
            float p = Frac(t / 2.4f);
            x.parts[0].anchoredPosition = new Vector2(Mathf.Lerp(-0.3f, 1.3f, Mathf.Clamp01(p / 0.6f)) * w, 0f);
        };
        return f;
    }

    // Purify: a silver-white halo and motes (Charged is the orange one).
    Fx Immune()
    {
        var f = GlowFx("immune", frontLayer, new Color(0.88f, 0.96f, 1f, 1f), -18f, null);
        for (int i = 0; i < 8; i++)
        {
            var m = Img(f, "fx_mote", new Color(0.95f, 1f, 1f, 0.9f));
            At(m.rectTransform, new Vector2(0f, 0f), Vector2.zero, new Vector2(18f, 18f));
        }
        f.tick = (x, t) =>
        {
            x.graphics[0].canvasRenderer.SetAlpha(0.55f + 0.25f * Wave(t, 2.2f));
            var r = x.root.rect;
            for (int i = 1; i < x.parts.Count; i++)
            {
                float p = Frac(t * 0.3f + i / 8f);
                float u = Frac(i * 0.618f);
                x.parts[i].anchoredPosition = new Vector2(r.width * u, p * r.height);
                x.graphics[i].canvasRenderer.SetAlpha(Mathf.Sin(p * Mathf.PI));
            }
        };
        return f;
    }

    // Saturn: a ring around the card (its back half behind the card, its front half over it).
    Fx Ring(string key, RectTransform layer, string sprite)
    {
        var f = NewFx(key, layer);
        var img = Img(f, sprite, Color.white);
        At(img.rectTransform, new Vector2(0.5f, 0.42f), Vector2.zero, new Vector2(CardView.Width * 1.6f, CardView.Width * 0.55f));
        img.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -10f);
        f.tick = (x, t) => x.parts[0].anchoredPosition = new Vector2(0f, 6f * Wave(t, 1.1f));
        return f;
    }

    // Four Symbols: an awakened guardian's aura (glow around the card and motes rising along its sides).
    Fx Aura(string key, Color glow, Color mote, bool lightning)
    {
        var f = GlowFx(key, backLayer, glow, -62f, null); // the glow line sits ~54 px into the sprite: this puts it just outside the card
        for (int i = 0; i < 10; i++)
        {
            var m = Img(f, "fx_mote", mote);
            At(m.rectTransform, new Vector2(0f, 0f), Vector2.zero, new Vector2(22f, 22f));
        }
        f.tick = (x, t) =>
        {
            float a = lightning ? (Flicker(t * 1.6f) > 0.78f ? 1f : 0.35f) : 0.6f + 0.3f * Wave(t, 2f);
            x.graphics[0].canvasRenderer.SetAlpha(a);
            var r = x.root.rect;
            for (int i = 1; i < x.parts.Count; i++)
            {
                float p = Frac(t * 0.35f + i / 10f);
                bool left = i % 2 == 0;
                x.parts[i].anchoredPosition = new Vector2(left ? -14f + 10f * Mathf.Sin(t * 2f + i) : r.width + 14f + 10f * Mathf.Sin(t * 2f + i), p * r.height);
                x.graphics[i].canvasRenderer.SetAlpha(Mathf.Sin(p * Mathf.PI));
            }
        };
        return f;
    }
}
