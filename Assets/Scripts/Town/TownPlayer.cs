using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// The hero (the knight) walking around town: WASD / arrow keys (Shift to run) with sliding collisions, or
/// click-to-walk along an A* path. Side-view knight frames: idle and walk, flipped when going left.
/// </summary>
public class TownPlayer : MonoBehaviour
{
    public const float WalkSpeed = 4.2f, RunSpeed = 6.6f;

    TownGrid grid;
    SpriteRenderer sr;
    Sprite[] idle, walk;
    Vector2 feet;
    int facing; // 0 down, 1 up, 2 left, 3 right
    bool faceLeft;
    float animT, idleT;
    bool moving;

    List<Vector2> path;
    int pathAt;
    Action onArrive;
    float stuckT;

    /// <summary>Set by the town while a panel or a tour is open: no movement from the keyboard or a path.</summary>
    public bool Locked;
    /// <summary>Set while a cutscene moves the hero's transform (entering the portal): nothing is updated.</summary>
    public bool Frozen;
    public Vector2 Feet => feet;
    public bool HasPath => path != null;
    public Vector2 PathTarget => path != null && path.Count > 0 ? path[path.Count - 1] : feet;

    public void Init(TownGrid g, Vector2 start, int face)
    {
        grid = g;
        sr = gameObject.AddComponent<SpriteRenderer>();
        idle = Frames("knight_idle", 4); walk = Frames("knight_walk", 7);
        feet = grid.NearestFree(start);
        facing = face;
        faceLeft = face == 2;
        Apply();
    }

    static Sprite[] Frames(string prefix, int n)
    {
        var f = new Sprite[n];
        for (int i = 0; i < n; i++) f[i] = PixelArt.Get(prefix + "_" + i);
        return f;
    }

    public bool GoTo(Vector2 target, Action arrive)
    {
        var p = grid.FindPath(feet, target);
        if (p == null) { path = null; onArrive = null; return false; }
        path = p; pathAt = 0; onArrive = arrive; stuckT = 0f;
        if (path.Count == 0) Arrive();
        return true;
    }

    public void Stop() { path = null; onArrive = null; }

    /// <summary>Faces toward a world point (left or right only: the knight is drawn from the side).</summary>
    public void FaceToward(Vector2 p)
    {
        if (Mathf.Abs(p.x - feet.x) > 0.05f) faceLeft = p.x < feet.x;
        Apply();
    }

    public void Face(int f) { facing = f; if (f == 2) faceLeft = true; else if (f == 3) faceLeft = false; Apply(); }

    void Update()
    {
        if (grid == null || Frozen) return;
        moving = false;
        var kb = Keyboard.current;
        Vector2 dir = Vector2.zero;
        bool run = false;
        if (!Locked && kb != null && !TypingInField())
        {
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) dir.x -= 1f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) dir.x += 1f;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) dir.y -= 1f;
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) dir.y += 1f;
            run = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
        }
        float dt = Mathf.Min(Time.deltaTime, 0.05f);

        if (dir != Vector2.zero)
        {
            path = null; onArrive = null; // the keyboard takes over
            dir.Normalize();
            Move(dir * (run ? RunSpeed : WalkSpeed) * dt);
            SetFacing(dir);
            moving = true;
        }
        else if (path != null && !Locked)
        {
            FollowPath(dt, run);
        }

        animT = moving ? animT + dt * (run ? 14f : 10f) : 0f;
        idleT = moving ? 0f : idleT + dt * 5f;
        Apply();
    }

    void FollowPath(float dt, bool run)
    {
        if (pathAt >= path.Count) { Arrive(); return; }
        Vector2 target = path[pathAt];
        Vector2 to = target - feet;
        float step = (run ? RunSpeed : WalkSpeed) * dt;
        if (to.magnitude <= step + 0.001f)
        {
            if (grid.FeetFree(target)) feet = target; else Move(to);
            if (to.sqrMagnitude > 0.0001f) SetFacing(to);
            moving = true;
            pathAt++;
            if (pathAt >= path.Count) Arrive();
            return;
        }
        Vector2 start = feet;
        Move(to.normalized * step);
        SetFacing(to);
        moving = true;
        float moved = (feet - start).magnitude;
        stuckT = moved < step * 0.25f ? stuckT + dt : 0f;
        if (stuckT > 0.35f) { path = null; onArrive = null; } // something is in the way: give up
    }

    void Arrive()
    {
        var cb = onArrive;
        path = null; onArrive = null;
        cb?.Invoke();
    }

    /// <summary>Moves with sliding: each axis on its own, in small steps so nothing is skipped.</summary>
    void Move(Vector2 delta)
    {
        int n = Mathf.Max(1, Mathf.CeilToInt(delta.magnitude / 0.06f));
        Vector2 d = delta / n;
        for (int i = 0; i < n; i++)
        {
            var px = new Vector2(feet.x + d.x, feet.y);
            if (d.x != 0f && grid.FeetFree(px)) feet = px;
            var py = new Vector2(feet.x, feet.y + d.y);
            if (d.y != 0f && grid.FeetFree(py)) feet = py;
        }
    }

    void SetFacing(Vector2 d)
    {
        if (Mathf.Abs(d.x) > Mathf.Abs(d.y) * 1.05f) facing = d.x < 0f ? 2 : 3;
        else if (Mathf.Abs(d.y) > 0.0001f) facing = d.y < 0f ? 0 : 1;
        if (Mathf.Abs(d.x) > 0.0001f) faceLeft = d.x < 0f; // up / down keeps the last side
    }

    void Apply()
    {
        if (sr == null) return;
        Sprite[] set = moving ? walk : idle;
        int frame = moving ? Mathf.FloorToInt(animT) % walk.Length : Mathf.FloorToInt(idleT) % idle.Length;
        sr.sprite = set[frame];
        sr.flipX = faceLeft; // the knight's frames face right
        transform.position = PixelArt.Snap(feet);
        sr.sortingOrder = PixelArt.SortOrder(feet.y);
    }

    static bool TypingInField()
    {
        var es = UnityEngine.EventSystems.EventSystem.current;
        if (es == null || es.currentSelectedGameObject == null) return false;
        return es.currentSelectedGameObject.GetComponent<UnityEngine.UI.InputField>() != null;
    }
}
