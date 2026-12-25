using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Development helper (editor only, safe to delete).
/// - Writes compile results and editor errors to Logs/AniGameBridge/bridge_log.txt
/// - Polls Logs/AniGameBridge/command.txt every 2 seconds and runs one whitelisted command:
///   refresh | build | campaign[:nodownload] | validate | scenes | settings | database | simulate | status | tick:on/off | render:name | open:SceneName | play | stop | shot:name
///   ui:Type.Method[:arg] | cheat | newgame | buff:all|none|id | character:Name|gallery:KEY   (testing helpers)
/// This lets an external assistant verify the project without clicking in the editor.
/// </summary>
[InitializeOnLoad]
public static class AniGameDevBridge
{
    const string Dir = "Logs/AniGameBridge";
    static readonly string CommandPath = Path.Combine(Dir, "command.txt");
    static readonly string LogPath = Path.Combine(Dir, "bridge_log.txt");
    static readonly string StatusPath = Path.Combine(Dir, "compile_status.txt");
    static double nextPoll;
    static bool ticking;

    static AniGameDevBridge()
    {
        try { Directory.CreateDirectory(Dir); } catch { }
        CompilationPipeline.assemblyCompilationFinished -= OnAssemblyCompiled;
        CompilationPipeline.assemblyCompilationFinished += OnAssemblyCompiled;
        Application.logMessageReceived -= OnLog;
        Application.logMessageReceived += OnLog;
        EditorApplication.update -= Poll;
        EditorApplication.update += Poll;
        EditorApplication.playModeStateChanged -= OnPlayMode;
        EditorApplication.playModeStateChanged += OnPlayMode;
        Append($"Domain loaded (Unity {Application.unityVersion}, playing={EditorApplication.isPlaying})");
    }

    static void OnPlayMode(PlayModeStateChange change)
    {
        string scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
        Append($"Play mode: {change} (scene {scene}, frame {Time.frameCount}, focused {UnityEditorInternal.InternalEditorUtility.isApplicationActive})");
    }

    static string Now => DateTime.Now.ToString("HH:mm:ss");

    internal static void Append(string line)
    {
        try { File.AppendAllText(LogPath, $"[{Now}] {line}\n"); } catch { }
    }

    static void OnAssemblyCompiled(string assemblyPath, CompilerMessage[] messages)
    {
        var errors = messages.Where(m => m.type == CompilerMessageType.Error).ToArray();
        int warnings = messages.Count(m => m.type == CompilerMessageType.Warning);
        string name = Path.GetFileName(assemblyPath);
        Append($"Compiled {name}: {errors.Length} errors, {warnings} warnings");
        foreach (var m in errors) Append($"  ERROR {m.file}({m.line},{m.column}): {m.message}");
        foreach (var m in messages.Where(x => x.type == CompilerMessageType.Warning && x.file != null && x.file.Contains("Assets/")).Take(30))
            Append($"  warn {m.file}({m.line}): {m.message}");
        try
        {
            File.WriteAllText(StatusPath, $"[{Now}] {name}: {errors.Length} errors\n" + string.Join("\n", errors.Select(e => $"{e.file}({e.line},{e.column}): {e.message}")));
        }
        catch { }
    }

    static void OnLog(string condition, string stackTrace, LogType type)
    {
        if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
        {
            string stack = string.Join(" | ", (stackTrace ?? "").Split('\n').Take(4));
            Append($"{type}: {condition}  @ {stack}");
        }
        else if (condition != null && condition.StartsWith("[AniGame]"))
        {
            Append(condition.Length > 600 ? condition.Substring(0, 600) : condition);
        }
    }

    // Multi-line command files run line by line; "wait:0.3" pauses the queue (seconds, real time).
    static readonly System.Collections.Generic.Queue<string> queue = new System.Collections.Generic.Queue<string>();
    static double queueReadyAt;

    static void Poll()
    {
        // While Unity is in the background Play mode does not advance frames; "tick:on" pumps them.
        if (ticking && EditorApplication.isPlaying) EditorApplication.QueuePlayerLoopUpdate();
        RunQueue();
        if (EditorApplication.timeSinceStartup < nextPoll) return;
        nextPoll = EditorApplication.timeSinceStartup + 2.0;
        if (!File.Exists(CommandPath)) return;
        if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;

        string command;
        try
        {
            command = File.ReadAllText(CommandPath).Trim();
            File.Delete(CommandPath);
        }
        catch (Exception ex)
        {
            Append("Could not read command: " + ex.Message);
            return;
        }
        if (string.IsNullOrEmpty(command)) return;
        foreach (var line in command.Split('\n'))
            if (line.Trim().Length > 0) queue.Enqueue(line.Trim());
        RunQueue();
    }

    static void RunQueue()
    {
        while (queue.Count > 0 && EditorApplication.timeSinceStartup >= queueReadyAt)
        {
            string line = queue.Dequeue();
            if (line.StartsWith("wait:"))
            {
                double.TryParse(line.Substring(5), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double secs);
                queueReadyAt = EditorApplication.timeSinceStartup + secs;
                continue;
            }
            Execute(line);
        }
    }

    static void Execute(string command)
    {
        Append($"Command: {command}");
        try
        {
            Run(command);
            Append($"Command done: {command}");
        }
        catch (Exception ex)
        {
            Append($"Command FAILED: {command}: {ex}");
        }
    }

    /// <summary>Renders every root Canvas (scene + effect overlays, in sort order) offscreen
    /// (works while Unity is in the background).</summary>
    static void RenderCanvas(string file, int w = 1920, int h = 1080, bool world = false)
    {
        var canvases = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)
            .Where(c => c != null && c.isRootCanvas && c.isActiveAndEnabled)
            .OrderBy(c => c.sortingOrder).ToList();
        if (canvases.Count == 0) { Append("render: no Canvas in scene"); return; }
        var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
        var camGo = new GameObject("BridgeRenderCamera");
        var cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;
        cam.orthographic = true;
        cam.targetTexture = rt;
        camGo.transform.position = new Vector3(0, 0, -100);
        cam.cullingMask = 1 << 5; // UI only: no pixel-art world sprites near the origin
        if (world && Camera.main != null) // the pixel-art world behind the UI (worldshot)
        {
            var mc = Camera.main;
            var oldTarget = mc.targetTexture;
            mc.targetTexture = rt;
            mc.Render();
            mc.targetTexture = oldTarget;
            cam.clearFlags = CameraClearFlags.Depth;
        }

        var old = canvases.Select(c => (c, c.renderMode, c.worldCamera, c.planeDistance)).ToList();
        try
        {
            for (int i = 0; i < canvases.Count; i++)
            {
                canvases[i].renderMode = RenderMode.ScreenSpaceCamera;
                canvases[i].worldCamera = cam;
                canvases[i].planeDistance = 50 - i * 5;
            }
            // Let the canvas scalers adapt to this render size (protected CanvasScaler.Handle)
            var handle = typeof(UnityEngine.UI.CanvasScaler).GetMethod("Handle", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            foreach (var c in canvases)
            {
                var ad = c.GetComponent<AdaptiveCanvasScaler>();
                if (ad != null) ad.Apply();
                var sc = c.GetComponent<UnityEngine.UI.CanvasScaler>();
                if (sc != null && handle != null) handle.Invoke(sc, null);
            }
            Canvas.ForceUpdateCanvases();
            cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(file, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            Append($"render: wrote {file} ({canvases.Count} canvas)");
        }
        finally
        {
            foreach (var o in old)
            {
                if (o.c == null) continue;
                o.c.renderMode = o.renderMode;
                o.c.worldCamera = o.worldCamera;
                o.c.planeDistance = o.planeDistance;
            }
            cam.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(camGo);
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
        }
    }

    /// <summary>
    /// talenttest:PlayerTalents|EnemyTalents[|Rarity][|battles] - headless battles between two equal cards
    /// (average Roll, Neutral) with the given talents. Reports results, rounds and the first battle's log.
    /// </summary>
    /// <summary>
    /// battlelog:A,B|C,D[|Rarity[|seed[|name]]] - one 1v1 battle (talents A,B vs C,D), saved like SAVE BATTLE LOG to Logs/AniGameBridge/BattleLogs/name.txt.
    /// battlelog:3v3|act/pas,act/pas,act/pas,act/pas,act/pas,act/pas[|seed[|name]] - one 3v3 battle (TeamSimulator cards).
    /// Sample files for the Battle Log Analyzer (Tools/BattleLogAnalyzer).
    /// </summary>
    static string BattleLogSample(string spec)
    {
        var db = CardDatabase.Instance;
        if (db == null) return "battlelog: no database";
        var parts = (spec ?? "").Split('|');
        CardRuntime p, e;
        string mode, headline, name;
        int seed;
        if (parts.Length > 0 && parts[0] == "3v3")
        {
            var s = new TeamSimSettings();
            var slots = parts.Length > 1 ? parts[1].Split(',') : new string[0];
            for (int i = 0; i < 6 && i < slots.Length; i++)
            {
                var tl = slots[i].Split('/');
                s.slots[i].talent = tl[0].Trim();
                if (tl.Length > 1) s.slots[i].talent2 = tl[1].Trim();
            }
            seed = parts.Length > 2 && int.TryParse(parts[2], out int sd) ? sd : 1;
            var rng = new System.Random(seed);
            var all = TeamSimulator.AllTalents();
            var a = new List<TeamMember>(); var b = new List<TeamMember>();
            for (int k = 0; k < 3; k++) a.Add(TeamSimulator.MakeMember(s.slots[k], rng, false, TeamSimulator.Actives(), TeamSimulator.Passives(), all));
            for (int k = 3; k < 6; k++) b.Add(TeamSimulator.MakeMember(s.slots[k], rng, false, TeamSimulator.Actives(), TeamSimulator.Passives(), all));
            p = CardRuntime.ForTeam("Team A", a);
            e = CardRuntime.ForTeam("Team B", b);
            mode = "test 3v3";
            name = parts.Length > 3 && parts[3].Length > 0 ? parts[3] : "sample_3v3";
            headline = "TEST 3v3";
        }
        else
        {
            var rarity = parts.Length > 2 && Enum.TryParse(parts[2], true, out CardRarity r) ? r : CardRarity.God;
            seed = parts.Length > 3 && int.TryParse(parts[3], out int sd) ? sd : 1;
            name = parts.Length > 4 && parts[4].Length > 0 ? parts[4] : "sample_1v1";
            CardRuntime Make(string names, int uid)
            {
                var inst = new CardInstance { uid = uid, rarity = rarity, build = new BuildData { element = CardElement.Neutral } };
                var rt = CardRuntime.ForBuild(inst, inst.build);
                rt.talents.Clear();
                rt.talent = null;
                foreach (var n in (names ?? "").Split(','))
                    if (!string.IsNullOrWhiteSpace(n)) rt.AddTalent(db.FindTalent(n.Trim()));
                return rt;
            }
            p = Make(parts.Length > 0 ? parts[0] : "", 1);
            e = Make(parts.Length > 1 ? parts[1] : "", 2);
            mode = "test 1v1";
            headline = "TEST 1v1";
        }
        var engine = new BattleEngine(p, e, seed);
        engine.RunToEnd();
        string result = engine.State == BattleState.PlayerWon ? "VICTORY" : engine.State == BattleState.EnemyWon ? "DEFEAT" : "DRAW";
        var lines = new List<string>();
        foreach (var ev in engine.Events) if (!string.IsNullOrEmpty(ev.text) && ev.type != BattleEventType.TurnStart) lines.Add(ev.text);
        string text = BattleLogFile.Build(mode, $"{headline} - {result}", result, 0, 0, lines, engine, p, e);
        string dir = Path.Combine(Dir, "BattleLogs");
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, name + ".txt");
        File.WriteAllText(path, text);
        return $"battlelog: {result} after {engine.Round} rounds, {engine.Events.Count} events -> {path} ({text.Length / 1024} KB)";
    }

    // ---------------------------------------------------------------- edit-mode card previews (preview scene, nothing saved)

    /// <summary>Draws a temporary canvas in a preview scene and writes it to a PNG: the open scene and the save are not touched.</summary>
    static void RenderPreview(string file, int w, int h, Action<RectTransform> build)
    {
        var pscene = EditorSceneManager.NewPreviewScene();
        var camGoPv = new GameObject("PreviewCamera");
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(camGoPv, pscene);
        var pcam = camGoPv.AddComponent<Camera>();
        pcam.scene = pscene;
        pcam.clearFlags = CameraClearFlags.SolidColor;
        pcam.backgroundColor = new Color(0.05f, 0.06f, 0.1f, 1f);
        pcam.orthographic = true;
        pcam.cullingMask = 1 << 5;
        camGoPv.transform.position = new Vector3(0, 0, -100);
        var prt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
        pcam.targetTexture = prt;
        try
        {
            var cgo = new GameObject("PreviewCanvas") { layer = 5 };
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(cgo, pscene);
            var pcanvas = cgo.AddComponent<Canvas>();
            pcanvas.renderMode = RenderMode.ScreenSpaceCamera;
            pcanvas.worldCamera = pcam;
            pcanvas.planeDistance = 50f;
            var pscaler = cgo.AddComponent<UnityEngine.UI.CanvasScaler>();
            pscaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            pscaler.referenceResolution = new Vector2(1920, 1080);
            pscaler.matchWidthOrHeight = 0.5f;
            var bg = UIFactory.CreateImage(cgo.transform, "Bg", new Color(0.05f, 0.06f, 0.1f, 1f));
            UIFactory.Stretch(bg.rectTransform);
            build((RectTransform)cgo.transform);
            Canvas.ForceUpdateCanvases();
            pcam.Render();
            var prevActive = RenderTexture.active;
            RenderTexture.active = prt;
            var ptex = new Texture2D(w, h, TextureFormat.RGB24, false);
            ptex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            ptex.Apply();
            RenderTexture.active = prevActive;
            File.WriteAllBytes(file, ptex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(ptex);
        }
        finally
        {
            pcam.targetTexture = null;
            prt.Release();
            UnityEngine.Object.DestroyImmediate(prt);
            EditorSceneManager.ClosePreviewScene(pscene);
        }
    }

    static CardRuntime PreviewRuntime(CardDatabase db, CardInstance card, params string[] names)
    {
        var r = CardRuntime.ForBuild(card, card.build);
        r.talents.Clear();
        r.talent = null;
        foreach (var nm in names) { var t = db.FindTalent(nm); if (t != null) r.AddTalent(t); }
        return r;
    }

    /// <summary>A battle card bound to a fighter, with its effects drawn as they look at time t.</summary>
    static CardView PreviewCard(RectTransform parent, CardRuntime rt, Vector2 pos, float scale, string label, float t, bool defense)
    {
        var holder = UIFactory.CreateRect("Card" + pos, parent);
        UIFactory.Place(holder, new Vector2(0.5f, 0.5f), pos, new Vector2(CardView.Width, CardView.Height));
        holder.localScale = Vector3.one * scale;
        var v = CardView.Build(holder, "View");
        // fixed size like the battle screens (defense mode swaps it); the sign of x says which way it turns sideways
        UIFactory.Place((RectTransform)v.transform, new Vector2(0.5f, 0.5f), new Vector2(pos.x < 0 ? -0.01f : 0.01f, 0f), new Vector2(CardView.Width, CardView.Height));
        v.statusIconsHidden = true; // the side icons aren't part of this picture
        v.Bind(rt);
        if (v.StatusFx != null) { v.StatusFx.Apply(rt, null, false, true); v.StatusFx.Tick(t); }
        if (defense) v.SetDefenseMode(true, false);
        if (!string.IsNullOrEmpty(label))
        {
            var txt = UIFactory.CreateText(parent, "Label", label, 22, Color.white, TextAnchor.UpperCenter, FontStyle.Bold);
            UIFactory.Place(txt.rectTransform, new Vector2(0.5f, 0.5f), pos + new Vector2(0f, -CardView.Height * scale * 0.5f - 22f), new Vector2(310f, 40f));
        }
        return v;
    }

    struct FxCase { public string label; public CardRuntime rt; public float scale; public bool defense; }

    /// <summary>The buff / debuff picture cases: page a and b one effect per card, page c the worst cases.</summary>
    static List<FxCase> FxCases(string page, CardDatabase db, CardInstance card)
    {
        var list = new List<FxCase>();
        void Add(string label, Action<CardRuntime> set, params string[] talents)
        {
            var r = PreviewRuntime(db, card, talents);
            set(r);
            list.Add(new FxCase { label = label, rt = r, scale = 0.62f });
        }
        if (page == "a")
        {
            Add("Endurance", r => { r.hasEndurance = true; r.enduranceTurns = 2; });
            Add("Barrier", r => r.shield = 400);
            Add("Venus cloud", r => { r.shield = 300; r.cloudBurn = 1; });
            Add("Burn x1", r => r.burnStacks = 1);
            Add("Burn x4", r => r.burnStacks = 4);
            Add("Poison x2", r => r.poisonStacks = 2);
            Add("Bleed x3", r => r.bleedStacks = 3);
            Add("Frozen", r => r.frozen = true);
            Add("Stunned", r => r.isStunned = true);
            Add("Asleep", r => r.sleepTurns = 2);
            Add("Silenced", r => r.silenceTurns = 2);
            Add("Blinded", r => r.blindTurns = 2);
        }
        else if (page == "b")
        {
            Add("Regeneration", r => r.regenerationStacks = 2);
            Add("Hypnotized", r => r.hypnoStacks = 2);
            Add("Hexed", r => r.hexTurns = 1);
            Add("Marked (True Sight)", r => r.markedTurns = 2);
            Add("Mirror Coat", r => r.mirrorCoatTurns = 2);
            Add("Charged", r => r.chargeStrikeReady = true);
            Add("Immune (Purify)", r => r.debuffImmuneTurns = 2);
            Add("Saturn rings", r => r.saturnRings = 2, "Saturn");
            Add("Azure Dragon awake", r => r.dragonAwake = true, "Azure Dragon");
            Add("White Tiger awake", r => r.SetTalentState("WhiteTiger.awake", true), "White Tiger");
            Add("Vermilion Bird awake", r => r.SetTalentState("VermilionBird.awake", true), "Vermilion Bird");
            Add("Black Tortoise awake", r => r.SetTalentState("BlackTortoise.awake", true), "Black Tortoise");
        }
        else
        {
            Add("Nothing (clean card)", r => { });
            Add("Every debuff", r => { r.burnStacks = 4; r.poisonStacks = 4; r.bleedStacks = 8; r.frozen = true; r.isStunned = true; r.sleepTurns = 3; r.silenceTurns = 3; r.blindTurns = 3; r.hypnoStacks = 3; r.hexTurns = 1; r.markedTurns = 3; });
            Add("Every buff", r => { r.hasEndurance = true; r.shield = 999; r.cloudBurn = 1; r.regenerationStacks = 3; r.mirrorCoatTurns = 2; r.chargeStrikeReady = true; r.debuffImmuneTurns = 2; r.saturnRings = 4; r.dragonAwake = true; }, "Saturn", "Azure Dragon");
            Add("Burn + Poison + Bleed", r => { r.burnStacks = 3; r.poisonStacks = 2; r.bleedStacks = 5; });
            Add("Defense mode", r => { r.atkToDef = true; r.atkToDefCut = 0.8f; }, "Attacking Shield");
            Add("Defense + Endurance + Burn", r => { r.atkToDef = true; r.atkToDefCut = 0.8f; r.hasEndurance = true; r.burnStacks = 2; r.shield = 200; }, "Attacking Shield");
            list[4] = new FxCase { label = list[4].label, rt = list[4].rt, scale = 0.62f, defense = true };
            list[5] = new FxCase { label = list[5].label, rt = list[5].rt, scale = 0.62f, defense = true };
            Add("3v3 size: Frozen + Stun", r => { r.frozen = true; r.isStunned = true; });
            list[6] = new FxCase { label = list[6].label, rt = list[6].rt, scale = 0.6f * 0.62f / 0.62f * 0.62f };
            Add("3v3 size: defense", r => { r.atkToDef = true; }, "Attacking Shield");
            list[7] = new FxCase { label = list[7].label, rt = list[7].rt, scale = 0.6f * 0.62f, defense = true };
            Add("Barrier at 1 HP", r => { r.shield = 1; r.health = 1; });
            Add("Burn x99 (bad data)", r => r.burnStacks = 99);
            Add("Dead card", r => { r.health = 0; r.burnStacks = 2; r.isStunned = true; });
            Add("Long name", r => { r.nameOverride = "Supercalifragilistic Overlord of the Endless Night"; r.sleepTurns = 2; r.hasEndurance = true; });
        }
        return list;
    }

    static string TalentTest(string spec)
    {
        var db = CardDatabase.Instance;
        if (db == null) return "talenttest: no database";
        var parts = (spec ?? "").Split('|');
        var rarity = parts.Length > 2 && Enum.TryParse(parts[2], true, out CardRarity r) ? r : CardRarity.God;
        int n = parts.Length > 3 && int.TryParse(parts[3], out int c) ? c : 30;
        int pw = 0, ew = 0, dr = 0, rounds = 0, maxRounds = 0, events = 0;
        var sb = new System.Text.StringBuilder();
        CardRuntime Make(string names)
        {
            var inst = new CardInstance { uid = 1, rarity = rarity, build = new BuildData { element = CardElement.Neutral } };
            var rt = CardRuntime.ForBuild(inst, inst.build);
            rt.talents.Clear();
            rt.talent = null;
            foreach (var name in (names ?? "").Split(','))
            {
                if (string.IsNullOrWhiteSpace(name)) continue;
                var t = db.FindTalent(name.Trim());
                if (t == null) sb.AppendLine($"  unknown talent '{name}'");
                rt.AddTalent(t);
            }
            return rt;
        }
        for (int i = 0; i < n; i++)
        {
            var p = Make(parts[0]);
            var e = Make(parts.Length > 1 ? parts[1] : "");
            var engine = new BattleEngine(p, e, i + 1);
            var st = engine.RunToEnd();
            if (st == BattleState.PlayerWon) pw++; else if (st == BattleState.EnemyWon) ew++; else dr++;
            rounds += engine.Round; maxRounds = Mathf.Max(maxRounds, engine.Round); events += engine.Events.Count;
            if (i == 0)
                foreach (var ev in engine.Events.Take(140))
                    if (!string.IsNullOrEmpty(ev.text) && ev.type != BattleEventType.TurnStart)
                        sb.AppendLine("    " + System.Text.RegularExpressions.Regex.Replace(ev.text, "<.*?>", ""));
        }
        return $"talenttest {spec}: player {pw} / enemy {ew} / draw {dr} of {n}, avg rounds {rounds / (float)n:0.0} (max {maxRounds}), avg events {events / n}\n" + sb;
    }

    /// <summary>
    /// teamsim:battles[|attackScale][|avg 0/1][|slots] - 3v3 simulation. slots = 6 comma-separated entries
    /// "Active/Passive@Rarity" (any part may be empty = random). Full report in Logs/AniGameBridge/teamsim.txt.
    /// </summary>
    static string TeamSim(string spec)
    {
        var p = (spec ?? "").Split('|');
        var s = new TeamSimSettings();
        if (p.Length > 0 && int.TryParse(p[0], out int n)) s.battles = n;
        if (p.Length > 1 && float.TryParse(p[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float sc)) s.attackScale = sc;
        if (p.Length > 2) s.averageRolls = p[2] == "1";
        if (p.Length > 3)
        {
            var slots = p[3].Split(',');
            for (int i = 0; i < 6 && i < slots.Length; i++)
            {
                var x = slots[i];
                var at = x.Split('@');
                if (at.Length > 1 && Enum.TryParse(at[1], true, out CardRarity r)) { s.slots[i].setRarity = true; s.slots[i].rarity = r; }
                var tl = at[0].Split('/');
                s.slots[i].talent = tl[0].Trim();
                if (tl.Length > 1) s.slots[i].talent2 = tl[1].Trim();
            }
        }
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var report = TeamSimulator.Run(s);
        var text = report.Summary() + "\n" + report.sampleLog;
        File.WriteAllText(Path.Combine(Path.GetDirectoryName(StatusPath), "teamsim.txt"), System.Text.RegularExpressions.Regex.Replace(text, "<.*?>", ""));
        return $"teamsim {spec} ({watch.ElapsedMilliseconds} ms)\n" + System.Text.RegularExpressions.Regex.Replace(report.Summary(false), "<.*?>", "");
    }

    /// <summary>ui:Type.Method[:arg] calls a (private) method on the first object of that type in the open scene (play mode testing).</summary>
    static void InvokeUi(string spec)
    {
        string arg = null;
        int colon = spec.IndexOf(':');
        if (colon > 0) { arg = spec.Substring(colon + 1); spec = spec.Substring(0, colon); }
        int dot = spec.LastIndexOf('.');
        if (dot <= 0) { Append("ui: expected Type.Method[:arg]"); return; }
        string typeName = spec.Substring(0, dot), methodName = spec.Substring(dot + 1);
        var type = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(typeName)).FirstOrDefault(t => t != null);
        if (type == null) { Append($"ui: type {typeName} not found"); return; }
        var target = UnityEngine.Object.FindFirstObjectByType(type);
        if (target == null) { Append($"ui: no {typeName} in the scene"); return; }
        const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
        foreach (var m in type.GetMethods(flags).Where(m => m.Name == methodName))
        {
            var ps = m.GetParameters();
            object[] args;
            if (ps.Length == 0) args = new object[0];
            else if (ps.Length == 1 && arg != null)
            {
                var pt = ps[0].ParameterType;
                if (pt == typeof(string)) args = new object[] { arg };
                else if (pt == typeof(int)) args = new object[] { int.Parse(arg) };
                else if (pt == typeof(PackDefinition)) args = new object[] { Packs.Find(arg) };
                else continue;
            }
            else continue;
            var result = m.Invoke(target, args);
            Append($"ui: {typeName}.{methodName}({arg}) -> {result ?? "ok"}");
            return;
        }
        Append($"ui: no matching {typeName}.{methodName} overload");
    }

    static void Run(string command)
    {
        string arg = "";
        int colon = command.IndexOf(':');
        if (colon > 0)
        {
            arg = command.Substring(colon + 1).Trim();
            command = command.Substring(0, colon).Trim();
        }

        bool playing = EditorApplication.isPlaying;
        switch (command.ToLowerInvariant())
        {
            case "refresh":
                AssetDatabase.Refresh();
                break;
            case "build":
                if (playing) { Append("Stop play mode first."); return; }
                Append(AniGameSetup.BuildEverything());
                break;
            case "scenes":
                if (playing) { Append("Stop play mode first."); return; }
                Append(AniGameSetup.BuildScenes());
                break;
            case "render":
            {
                // render:name or render:name@WIDTHxHEIGHT (e.g. render:gacha@2130x1000 to check wide windows)
                string rname = string.IsNullOrEmpty(arg) ? "render" : arg;
                int rw = 1920, rh = 1080;
                int at = rname.IndexOf('@');
                if (at > 0)
                {
                    var dims = rname.Substring(at + 1).Split('x');
                    if (dims.Length == 2) { int.TryParse(dims[0], out rw); int.TryParse(dims[1], out rh); }
                    rname = rname.Substring(0, at);
                }
                RenderCanvas(Path.Combine(Dir, rname + ".png"), Mathf.Clamp(rw, 320, 4096), Mathf.Clamp(rh, 240, 4096));
                break;
            }
            case "tick":
                ticking = arg != "off";
                Append($"ticking={ticking}");
                break;
            case "status":
                var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
                int rects = UnityEngine.Object.FindObjectsByType<RectTransform>(FindObjectsSortMode.None).Length;
                Append($"status: scene={scene.name} playing={playing} paused={EditorApplication.isPaused} frame={Time.frameCount} " +
                       $"realtime={Time.realtimeSinceStartup:0.0} timeScale={Time.timeScale} appActive={UnityEditorInternal.InternalEditorUtility.isApplicationActive} rects={rects}");
                break;
            case "settings":
                Append(AniGameSetup.ApplyProjectSettings());
                break;
            case "campaign":
                if (playing) { Append("Stop play mode first."); return; }
                Append(CampaignGenerator.Generate(new CampaignGenerator.Options { downloadImages = arg != "nodownload" }).ToString());
                break;
            case "validate":
                Append(CampaignGenerator.Generate(new CampaignGenerator.Options { validateOnly = true }).ToString());
                break;
            case "database":
                Append(AniGameSetup.BuildCardDatabase());
                break;
            case "simulate":
                Append(AniGameSetup.SimulateBalance());
                break;
            case "savetest":
            {
                // Round trip: export, check, import the same file, compare
                var before = JsonUtility.ToJson(PlayerProfile.Data);
                string saveErr = SaveTransfer.Export(null, out string exportFile);
                if (saveErr != null) { Append("savetest export: " + saveErr); break; }
                saveErr = SaveTransfer.Peek(exportFile, out var info);
                Append($"savetest: exported {exportFile} ({new FileInfo(exportFile).Length / 1024} KB) peek={saveErr ?? "ok"} | {System.Text.RegularExpressions.Regex.Replace(SaveTransfer.Describe(info), "<.*?>", "")}");
                saveErr = SaveTransfer.Import(exportFile, out string warn);
                var after = JsonUtility.ToJson(PlayerProfile.Data);
                Append($"savetest: import={saveErr ?? "ok"} warning={warn ?? "none"} identical={before == after} cards={PlayerProfile.Data.cards.Count} character={PlayerProfile.CharacterName}");
                break;
            }
            case "art":
                if (playing) { Append("Stop play mode first."); return; }
                Append(AniGameSetup.GenerateUiArt());
                break;
            case "ui":
                InvokeUi(arg);
                break;
            case "cheat":
                PlayerProfile.Data.gold += 200000;
                PlayerProfile.Data.diamonds += 5000;
                PlayerProfile.Data.fusionOrbs += 60;
                PlayerProfile.Data.elementOrbs += 10;
                PlayerProfile.Data.talentOrbs += 10;
                PlayerProfile.Save();
                Append($"cheat: gold {PlayerProfile.Data.gold}, diamonds {PlayerProfile.Data.diamonds}");
                break;
            case "buff":
                if (arg == "all") { PlayerProfile.Data.buffs = Buffs.All.Select(b => b.id).ToList(); }
                else if (arg == "none") { PlayerProfile.Data.buffs.Clear(); }
                else if (Buffs.Find(arg) != null && !PlayerProfile.Has(arg)) PlayerProfile.Data.buffs.Add(arg);
                PlayerProfile.Save();
                Append($"buffs: {string.Join(", ", PlayerProfile.Data.buffs)}");
                break;
            case "character":
                // character:Name|gallery:KEY  (testing helper)
                var parts = arg.Split('|');
                Append("character: " + (PlayerProfile.SetCharacter(parts[0], parts.Length > 1 ? parts[1] : "gallery:L1F1") ?? "ok"));
                break;
            case "newgame":
                PlayerProfile.DeleteSave();
                PlayerProfile.Load();
                Append($"newgame: fresh save, {PlayerProfile.Data.cards.Count} card(s), {PlayerProfile.Data.gold} gold");
                break;
            case "open":
                if (playing) { Append("Stop play mode first."); return; }
                string path = arg.EndsWith(".unity") ? arg : $"Assets/Scenes/{arg}.unity";
                EditorSceneManager.OpenScene(path);
                break;
            case "play":
                EditorApplication.isPlaying = true;
                break;
            case "stop":
                EditorApplication.isPlaying = false;
                break;
            case "rect":
            {
                // rect:ObjectName - logs a UI element's RectTransform (debug layout in play mode)
                foreach (var t in UnityEngine.Object.FindObjectsByType<RectTransform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    if (t.name != arg) continue;
                    var corners = new Vector3[4];
                    t.GetWorldCorners(corners);
                    var comps = string.Join(",", t.GetComponents<Component>().Select(c => c.GetType().Name));
                    Append($"rect {t.name}: active={t.gameObject.activeInHierarchy} pos={t.anchoredPosition} size={t.sizeDelta} pivot={t.pivot} aMin={t.anchorMin} aMax={t.anchorMax} scale={t.localScale} world0={corners[0]} world2={corners[2]} parent={t.parent?.name} comps={comps}");
                }
                break;
            }
            case "talenttest":
                Append(TalentTest(arg));
                break;
            case "selftest":
                // selftest[:quick] - release self-test: data, descriptions, every talent's battles (1v1, pairs, 3v3, boss, extremes) checked
                // turn by turn, the buffs / debuffs drawn on cards, the save text. Headless, nothing saved. Report in Logs/AniGameBridge/selftest.txt
                if (playing) { Append("Stop play mode first."); break; }
                Append(SelfTest.Run(arg));
                break;
            case "battlelog":
                Append(BattleLogSample(arg));
                break;
            case "teamsim":
                Append(TeamSim(arg));
                break;
            case "talentsync":
                Append(TalentDescriptionSync.SyncAll());
                break;
            case "talentdesc":
            {
                // talentdesc[:Name] - prints the description of one talent (or all)
                foreach (string guid in AssetDatabase.FindAssets("t:Talent"))
                {
                    var t = AssetDatabase.LoadAssetAtPath<Talent>(AssetDatabase.GUIDToAssetPath(guid));
                    if (t == null || (!string.IsNullOrEmpty(arg) && t.DisplayName != arg)) continue;
                    Append($"[{(t.IsActive ? "A" : "P")}] {t.DisplayName} (auto={t.autoDescription}, synced={t.DescriptionInSync}): {t.Description}");
                    if (!string.IsNullOrEmpty(arg)) { Append("  Common: " + t.DescriptionFor(CardRarity.Common)); Append("  God: " + t.DescriptionFor(CardRarity.God)); }
                }
                break;
            }
            case "quality":
            {
                // quality[:index] - shows the quality levels, or sets the editor's active one and saves the project settings
                var names = QualitySettings.names;
                if (int.TryParse(arg, out int q) && q >= 0 && q < names.Length)
                {
                    QualitySettings.SetQualityLevel(q, true);
                    AssetDatabase.SaveAssets();
                    EditorApplication.ExecuteMenuItem("File/Save Project");
                }
                Append($"quality: {QualitySettings.GetQualityLevel()} = {names[QualitySettings.GetQualityLevel()]} (texture limit {QualitySettings.globalTextureMipmapLimit}, AA {QualitySettings.antiAliasing}) of [{string.Join(", ", names)}]");
                break;
            }
            case "statuspreview":
            {
                // statuspreview[:off] - shows a test card with many buffs/debuffs on the open canvas (no save changes)
                var old = GameObject.Find("StatusPreview");
                if (old != null) { if (Application.isPlaying) UnityEngine.Object.Destroy(old); else UnityEngine.Object.DestroyImmediate(old); }
                if (arg == "off") { Append("statuspreview: removed"); break; }
                var canvas = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None).FirstOrDefault(c => c.isRootCanvas && c.renderMode != RenderMode.WorldSpace);
                var card = PlayerProfile.Data.cards.FirstOrDefault();
                if (canvas == null || card == null) { Append("statuspreview: no canvas or card"); break; }
                var view = CardView.Build(canvas.transform, "StatusPreview");
                var rt = CardRuntime.ForBuild(card, card.build);
                rt.silenceTurns = 2; rt.burnStacks = 2; rt.healingReduction = 0.75f; rt.poisonStacks = 1; rt.blindTurns = 1; rt.hypnoStacks = 1;
                rt.defense = rt.baseDefense / 2; rt.attack = rt.baseAttack * 3 / 2;
                rt.shield = 400; rt.shieldTurns = 2; rt.regenerationStacks = 2; rt.hasEndurance = true; rt.enduranceTurns = 3; rt.lifesteal = 20; rt.frozen = arg == "frozen";
                view.Bind(rt);
                view.SetVitals(rt.maxHealth * 6 / 10, rt.maxHealth, 40, 100, true, rt.maxHealth / 4); // HP 60% + a 25% barrier
                if (!Application.isPlaying) foreach (var child in view.GetComponentsInChildren<Transform>(true)) child.gameObject.hideFlags = HideFlags.DontSave; // never saved into the scene
                ((RectTransform)view.transform).anchoredPosition = Vector2.zero;
                view.transform.SetAsLastSibling();
                Append($"statuspreview: shown ({rt.StatusSummary()})");
                break;
            }
            case "seriespreview":
            {
                // seriespreview[:name] - edit mode: two battle cards with the Solar System orbit badge and the Four Symbols / Attacking
                // Shield chips, drawn in a preview scene (the open scene and the save are not touched) to Logs/AniGameBridge/<name>.png.
                var pdb = CardDatabase.Instance;
                var pcard = PlayerProfile.Data.cards.FirstOrDefault();
                if (pdb == null || pcard == null) { Append("seriespreview: no database or card"); break; }
                string pfile = Path.Combine(Dir, (string.IsNullOrEmpty(arg) ? "series_preview" : arg) + ".png");
                string note = "";
                RenderPreview(pfile, 1920, 1080, canvasRt =>
                {
                    var a = PreviewRuntime(pdb, pcard, "Mars", "Mercury", "Saturn", "Azure Dragon");
                    foreach (var t in a.talents) if (t is IOrbitTalent ot) SolarSystem.Register(a, t, ot.OrbitRounds);
                    foreach (var o in a.orbits) o.left = o.talent is Mars ? 2 : o.talent is Saturn ? 4 : 1;
                    a.saturnRings = 2; a.saturnAbsorb = 0.72f; a.mercuryStacks = 3;
                    a.SetTalentState("AzureDragon.attacks", 2);
                    var b = PreviewRuntime(pdb, pcard, "Attacking Shield", "Black Tortoise", "White Tiger", "Venus");
                    b.atkToDef = true; b.atkToDefCut = 0.15f; b.tortoiseDef = 0.168f;
                    b.SetTalentState("BlackTortoise.awake", true); b.SetTalentState("WhiteTiger.crits", 0);
                    foreach (var t in b.talents) if (t is IOrbitTalent ot) SolarSystem.Register(b, t, ot.OrbitRounds);
                    b.shield = 300; b.cloudBurn = 1;
                    PreviewCard(canvasRt, a, new Vector2(-460, 0), 1f, "", 0f, false);
                    PreviewCard(canvasRt, b, new Vector2(460, 0), 1f, "", 0f, false);
                    note = $"A {SolarSystem.TurnsToAlign(a, null)} turns to align; B ATK {b.ShownAttack} DEF {b.TotalDefense}";
                });
                Append($"seriespreview: wrote {pfile}; {note}");
                break;
            }
            case "rerollpreview":
            {
                // rerollpreview - edit mode: the Collection's reroll pop-up for a God card (Venus + Overload ATK) with the TALENT REROLL
                // dropdown (closed; the options are listed in the log), to Logs/AniGameBridge/reroll_preview.png. Nothing is saved.
                string rfile = Path.Combine(Dir, "reroll_preview.png");
                var lines = new List<string>();
                RenderPreview(rfile, 1920, 1080, canvasRt =>
                {
                    var screen = CollectionScreen.BuildLayout(canvasRt);
                    var card = new CardInstance { uid = 999999, rarity = CardRarity.God, build = new BuildData { talent = "Venus", talent2 = "Overload ATK", element = CardElement.Water, hp = 20, atk = 20, def = 20, spd = 20 } };
                    var ct = typeof(CollectionScreen);
                    var bf = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
                    ct.GetField("selected", bf)?.SetValue(screen, card);
                    ct.GetField("viewBuild", bf)?.SetValue(screen, card.build);
                    ct.GetMethod("BuildTalentModeDropdown", bf)?.Invoke(screen, null);
                    screen.rerollPanel.SetActive(true);
                    screen.rerollPanel.transform.SetAsLastSibling();
                    ct.GetMethod("RefreshReroll", bf)?.Invoke(screen, null);
                    foreach (var o in PlayerProfile.TalentRerollOptions(card, card.build)) lines.Add($"  {o.label} ({o.orbs} orb{(o.orbs == 1 ? "" : "s")})");
                });
                Append($"rerollpreview: wrote {rfile}\n" + string.Join("\n", lines));
                break;
            }
            case "traypreview":
            {
                // traypreview[:1v1|3v3] - edit mode: the battle layout with Alchemy's pouch and Poker Hand's cards (sample contents and
                // banners) next to the cards, the log and the other HUD pieces, to Logs/AniGameBridge/tray_<mode>.png
                var pdb = CardDatabase.Instance;
                var pcard = PlayerProfile.Data.cards.FirstOrDefault();
                if (pdb == null || pcard == null) { Append("traypreview: no database or card"); break; }
                bool team = (arg ?? "").Trim() == "3v3";
                string tfile = Path.Combine(Dir, team ? "tray_3v3.png" : "tray_1v1.png");
                RenderPreview(tfile, 1920, 1080, canvasRt =>
                {
                    var mid = new Vector2(0.5f, 0.5f);
                    void Box(string n, Vector2 pos, Vector2 size, Color c) { var b = UIFactory.CreateImage(canvasRt, n, c, null); UIFactory.Place(b.rectTransform, mid, pos, size); }
                    var a = PreviewRuntime(pdb, pcard, "Metalloids", "Pigments", "Dealer", "Joker");
                    var b = PreviewRuntime(pdb, pcard, "Card Shark", "All In", "Song of Swiftness");
                    a.pouch = new List<int> { (int)Ingredient.Metalloids, (int)Ingredient.Pigments };
                    a.pokerHand = new List<int> { 12, 13 + 12, 26 + 3 }; a.pokerJoker = true; a.pokerBonus = 4f; a.pokerBonusHand = "FOUR OF A KIND";
                    b.pokerHand = new List<int> { 0, 14, 28, 42, 5 };
                    b.notes = 7;
                    SeriesHud hud;
                    if (!team)
                    {
                        Box("MockLog", new Vector2(0, -150), new Vector2(560, 380), new Color(0.1f, 0.1f, 0.2f, 0.85f));
                        Box("MockMatchup", new Vector2(0, 110), new Vector2(560, 64), new Color(0.2f, 0.2f, 0.3f, 0.6f));
                        Box("MockReserve", new Vector2(-500, -452), new Vector2(330, 140), new Color(0.2f, 0.3f, 0.2f, 0.6f));
                        PreviewCard(canvasRt, a, new Vector2(-500, 36), 1f, "", 0f, false);
                        PreviewCard(canvasRt, b, new Vector2(500, 36), 1f, "", 0f, false);
                        float edge = 700f, top = 36f + CardView.Height * 0.5f, hpY = top - 10f - 388f - 16f, bottom = 36f - CardView.Height * 0.5f;
                        Box("MockStatusP", new Vector2(-(edge + 61f), top - 175f), new Vector2(110f, 350f), new Color(0.4f, 0.2f, 0.2f, 0.4f));
                        Box("MockStatusE", new Vector2(edge + 61f, top - 175f), new Vector2(110f, 350f), new Color(0.4f, 0.2f, 0.2f, 0.4f));
                        hud = SeriesHud.Build(canvasRt, mid, new Vector2(0f, 300f), 100f, mid, new Vector2(-(edge + 90f), hpY), new Vector2(edge + 90f, hpY), new Vector2(160f, 84f));
                        hud.AddBalance(canvasRt, mid, new Vector2(0f, -372f), 500f);
                        hud.AddTrays(canvasRt, mid, new Vector2(-500f, bottom - 56f), new Vector2(500f, bottom - 56f), 0.85f);
                    }
                    else
                    {
                        var top = new Vector2(0.5f, 1f);
                        for (int i = 0; i < 3; i++)
                        {
                            PreviewCard(canvasRt, a, new Vector2(-480f + (i - 1) * 272f, 0f), 0.6f, "", 0f, false);
                            PreviewCard(canvasRt, b, new Vector2(480f + (i - 1) * 272f, 0f), 0.6f, "", 0f, false);
                        }
                        Box("MockLog", new Vector2(0, -540 + 116), new Vector2(1860, 200), new Color(0.1f, 0.1f, 0.2f, 0.85f));
                        Box("MockBarsP", new Vector2(-430, 540 - 238), new Vector2(720, 60), new Color(0.2f, 0.5f, 0.3f, 0.6f));
                        Box("MockBarsE", new Vector2(430, 540 - 238), new Vector2(720, 60), new Color(0.2f, 0.5f, 0.3f, 0.6f));
                        Box("MockStatusP", new Vector2(-430, 540 - 300), new Vector2(720, 46), new Color(0.4f, 0.2f, 0.2f, 0.4f));
                        Box("MockStatusE", new Vector2(430, 540 - 300), new Vector2(720, 46), new Color(0.4f, 0.2f, 0.2f, 0.4f));
                        hud = SeriesHud.Build(canvasRt, mid, new Vector2(0f, 10f), 110f, top, new Vector2(-870f, -248f), new Vector2(870f, -248f), new Vector2(140f, 72f));
                        hud.AddBalance(canvasRt, mid, new Vector2(0f, -255f), 600f);
                        hud.AddTrays(canvasRt, mid, new Vector2(-520f, -262f), new Vector2(520f, -262f), 0.85f);
                    }
                    hud.Setup(a, b);
                    var ev = new BattleEvent { playerPouch = Alchemy.Pack(a), enemyPouch = Alchemy.Pack(b), playerHand = PokerHand.Pack(a), enemyHand = PokerHand.Pack(b),
                                               playerPokerBonus = 400, playerNotes = 0, enemyNotes = 7, moonStep = -1 };
                    hud.Apply(ev, true);
                    hud.Apply(new BattleEvent { tag = "poker", actor = b, amount = (int)PokerRank.FullHouse, playerPouch = ev.playerPouch, enemyPouch = -1,
                                                playerHand = ev.playerHand, enemyHand = ev.enemyHand, playerPokerBonus = 400, enemyNotes = 7, moonStep = -1 }, false);
                    hud.Apply(new BattleEvent { tag = "brew", actor = a, amount = 2, playerPouch = ev.playerPouch, enemyPouch = -1,
                                                playerHand = ev.playerHand, enemyHand = ev.enemyHand, playerPokerBonus = 400, enemyNotes = 7, moonStep = -1 }, false);
                });
                Append($"traypreview: wrote {tfile}");
                break;
            }
            case "fxpreview":
            {
                // fxpreview[:page[|time]] - edit mode: every buff / debuff drawn on battle cards (CardStatusFx), page a / b / c (c = worst cases:
                // everything at once, all emblems, Attacking Shield's sideways card), at animation time t, to Logs/AniGameBridge/fx_<page>.png
                var pdb = CardDatabase.Instance;
                var pcard = PlayerProfile.Data.cards.FirstOrDefault();
                if (pdb == null || pcard == null) { Append("fxpreview: no database or card"); break; }
                var fp = (arg ?? "").Split('|');
                string page = fp.Length > 0 && fp[0].Length > 0 ? fp[0].Trim().ToLowerInvariant() : "a";
                float ft = fp.Length > 1 && float.TryParse(fp[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float tv) ? tv : 0.6f;
                string ffile = Path.Combine(Dir, $"fx_{page}.png");
                var report = new System.Text.StringBuilder();
                RenderPreview(ffile, 1920, 1080, canvasRt =>
                {
                    var cases = FxCases(page, pdb, pcard);
                    int cols = 6;
                    for (int i = 0; i < cases.Count; i++)
                    {
                        var c = cases[i];
                        float x = -800f + (i % cols) * 320f, y = 230f - (i / cols) * 500f;
                        var v = PreviewCard(canvasRt, c.rt, new Vector2(x, y), c.scale, c.label, ft, c.defense);
                        var shown = v.StatusFx != null ? v.StatusFx.Shown() : new List<string>();
                        report.Append($"\n  {c.label}: [{string.Join(",", shown)}]{(v.DefenseMode ? " sideways" : "")}");
                    }
                });
                Append($"fxpreview: wrote {ffile} (t={ft:0.##}){report}");
                break;
            }
            case "matrixtry":
                // matrixtry:Talent.field=value;... - talent matrix with numbers changed in memory only (restored after)
                Append(FloorCheck.MatrixTry(arg));
                break;
            case "floorsim":
                // floorsim[:battlesPerFloor][|fromLoc-toLoc][|max] - every talent alone (1v1 matrix card, or a max God card)
                // vs every campaign floor of the LOC range; runs in the background, CSVs in Logs/AniGameBridge/FloorSim
                Append(FloorCheck.StartFloorSim(arg));
                break;
            case "bosssim":
                // bosssim[:battles] - every boss gate vs your 3 build slots and vs random max God teams
                Append(FloorCheck.BossSim(arg));
                break;
            case "release":
            {
                // release[:patch|minor|major|same][|nosetup] - build the Windows game (+ Setup.exe with Inno Setup); the editor waits for it
                if (playing) { Append("Stop play mode first."); break; }
                var rp = (arg ?? "").ToLowerInvariant().Split('|');
                var bump = ReleaseBuilder.Bump.Patch;
                if (rp[0] == "minor") bump = ReleaseBuilder.Bump.Minor; else if (rp[0] == "major") bump = ReleaseBuilder.Bump.Major; else if (rp[0] == "same") bump = ReleaseBuilder.Bump.Same;
                bool setup = !rp.Contains("nosetup");
                Append($"release: building {ReleaseBuilder.Bumped(ReleaseBuilder.CurrentVersion, bump)}{(setup ? " + Setup.exe" : "")}...");
                Append(ReleaseBuilder.Build(bump, setup)); // blocks the editor until the build is done
                break;
            }
            case "makesetup":
            {
                string lv = string.IsNullOrEmpty(arg) ? ReleaseBuilder.LatestBuiltVersion() : arg;
                Append(lv == null ? "setup: no build yet" : ReleaseBuilder.MakeSetup(lv));
                break;
            }
            case "findiscc":
                // findiscc - where the Release Builder finds Inno Setup's ISCC.exe (read-only)
                Append("findiscc: " + (ReleaseBuilder.FindIscc() ?? "not found") + "  (custom path setting: '" + ReleaseBuilder.CustomIscc + "')");
                break;
            case "seticon":
                // seticon - applies Assets/Art/Icon (the Spire) as the game's Default Icon and Standalone icons
                Append(GameIconSetup.Apply());
                break;
            case "uniquetest":
                // uniquetest - checks the unique-cards save model, the old-save migration, the Clone Orb and the new
                // stat rolls on a FAKE save (the real save is swapped out and nothing is written)
                Append(PlayerProfile.DevTestUniqueCards());
                break;
            case "articon":
            {
                // articon - (re)generates the Clone Orb icon and puts it in the UITheme (no other art is touched)
                if (playing) { Append("Stop play mode first."); break; }
                var th = AssetDatabase.LoadAssetAtPath<UITheme>("Assets/Resources/UITheme.asset");
                if (th == null) { Append("articon: no Assets/Resources/UITheme.asset"); break; }
                AnimeArtGenerator.GenerateCloneOrbIcon(th);
                EditorUtility.SetDirty(th);
                AssetDatabase.SaveAssets();
                Append("articon: clone orb icon " + (th.cloneOrbIcon != null ? AssetDatabase.GetAssetPath(th.cloneOrbIcon) : "missing"));
                break;
            }
            case "campaigntalents":
                // campaigntalents[:apply] - LOC 41-100 enemies get talents from the full pool so every talent appears (LOC 1-40 untouched)
                if (playing) { Append("Stop play mode first."); break; }
                Append(CampaignGenerator.ReassignHighLocTalents(arg == "apply"));
                break;
            case "endlesstest":
            {
                // endlesstest[:battles] - the first endless Boss gates and Hidden floors, and how random max God teams do against them
                int nb = 100;
                if (!string.IsNullOrEmpty(arg)) int.TryParse(arg, out nb);
                var cfg = BossConfig.Current;
                var all = TeamSimulator.AllTalents();
                var act = all.Where(t => t.IsActive).ToList();
                var pas = all.Where(t => !t.IsActive).ToList();
                float Rate(Func<CardRuntime> enemyMaker)
                {
                    int won = 0;
                    var rng = new System.Random(5);
                    for (int i = 0; i < nb; i++)
                    {
                        var mine = new List<TeamMember>();
                        for (int k = 0; k < 3; k++) mine.Add(HiddenSimulator.MaxGod(rng, act, pas, k));
                        var e = new BattleEngine(CardRuntime.ForTeam("You", mine), enemyMaker(), 100 + i);
                        if (e.RunToEnd() == BattleState.PlayerWon) won++;
                    }
                    return won / (float)nb;
                }
                for (int n = Math.Max(1, cfg.gates.Count - 1); n <= cfg.gates.Count + 3; n++)
                {
                    var g = cfg.Gate(n);
                    if (g == null) continue;
                    var m = PlayerProfile.BossMember(g);
                    int gn = n;
                    Append($"gate {n}{(Endless.IsEndlessGate(n) ? $" (endless {Endless.GateIndex(n)}, x{Endless.GateMultiplier(n):0.###})" : "")}: {g.name} {g.element} {g.talent}/{g.talent2} HP {m.hp} ATK {m.atk} DEF {m.def} SPD {m.baseSpeed}  max God teams win {Rate(() => PlayerProfile.BossRuntime(gn)) * 100f:0}%");
                }
                for (int l = GameRules.HiddenLocationCount; l <= GameRules.HiddenLocationCount + 1; l++)
                    for (int f = 1; f <= GameRules.HiddenFloorsPerLocation; f++)
                    {
                        int ll = l, ff = f;
                        var team = PlayerProfile.HiddenEnemyRuntime(l, f);
                        if (team == null) { Append($"hidden {l}-{f}: missing"); continue; }
                        Append($"hidden {l}-{f}{(Endless.IsEndlessHidden(l) ? $" (endless x{Endless.HiddenMultiplier(l, f):0.###})" : "")}: " +
                               string.Join(", ", team.members.Select(x => $"{x.name} {x.element} {x.TalentNames} {x.hp}/{x.atk}/{x.def}/{x.baseSpeed}")) +
                               $"  max God teams win {Rate(() => PlayerProfile.HiddenEnemyRuntime(ll, ff)) * 100f:0}%");
                    }
                break;
            }
            case "termsreset":
                // termsreset - forgets that this PC agreed to the Terms (the gate shows again on the next Play)
                PlayerPrefs.DeleteKey(Legal.AcceptKey);
                PlayerPrefs.Save();
                Append($"termsreset: the Terms ({Legal.Version}) will be asked again");
                break;
            case "terms":
                // terms - opens TERMS & INFO (play mode)
                if (!playing) { Append("terms: play mode only"); break; }
                TermsPanel.Show();
                Append("terms: opened");
                break;
            case "loctalents":
            {
                // loctalents:FROM-TO[|seed=N][|apply][|reset][|noall] - random talents for the campaign enemies of LOC FROM..TO (preview unless apply)
                if (playing) { Append("Stop play mode first."); break; }
                var lp = (arg ?? "").Split('|');
                var rg = lp[0].Split('-', ',', ' ');
                int lf = 0, lt = 0, lseed = 0;
                if (rg.Length < 1 || !int.TryParse(rg[0].Trim(), out lf)) { Append("loctalents: give a range, e.g. loctalents:80-100|apply"); break; }
                if (rg.Length < 2 || !int.TryParse(rg[rg.Length - 1].Trim(), out lt)) lt = lf;
                bool lapply = false, lreset = false, lall = true;
                foreach (var part in lp.Skip(1))
                {
                    string q = part.Trim().ToLowerInvariant();
                    if (q == "apply") lapply = true;
                    else if (q == "reset") lreset = true;
                    else if (q == "noall") lall = false;
                    else if (q.StartsWith("seed=")) int.TryParse(q.Substring(5), out lseed);
                }
                Append(lreset ? LocTalentRandomizer.Reset(lf, lt, lapply) : LocTalentRandomizer.Run(lf, lt, lseed, lapply, lall));
                break;
            }
            case "legacyscope":
                // legacyscope[:on|off] - simulator switch: the 3v3 talent scope before 13 Dec 2026 (every talent team-wide); not saved
                if (arg == "on") CardRuntime.LegacyScope = true;
                else if (arg == "off") CardRuntime.LegacyScope = false;
                Append($"legacyscope: {(CardRuntime.LegacyScope ? "ON (old team-wide rules)" : "off (13 Dec rules)")}");
                break;
            case "skillscale":
            {
                // skillscale[:x] - simulator override of GameBalance.teamSkillScale (0 / empty = use the asset); not saved
                float v = 0f;
                if (!string.IsNullOrEmpty(arg)) float.TryParse(arg, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v);
                GameRules.TeamSkillScaleOverride = v > 0f ? v : -1f;
                Append($"skillscale: {GameRules.TeamSkillScale:0.###} ({(v > 0f ? "override" : "GameBalance.asset")})");
                break;
            }
            case "talenticons":
            {
                // talenticons - generates the icons of talents that have none yet (other art is not touched)
                if (playing) { Append("Stop play mode first."); break; }
                var th = AssetDatabase.LoadAssetAtPath<UITheme>("Assets/Resources/UITheme.asset");
                if (th == null) { Append("talenticons: no Assets/Resources/UITheme.asset"); break; }
                int made = AnimeArtGenerator.GenerateMissingTalentIcons(th);
                EditorUtility.SetDirty(th);
                AssetDatabase.SaveAssets();
                Append($"talenticons: {made} new icon(s), {th.talentIconNames.Length} talents in the theme");
                break;
            }
            case "configreload":
                // configreload - forget the cached configs so the next use reads Assets/Resources/Config/*.json again (after editing a file by hand)
                BossConfig.Reload(); MinigameConfig.Reload(); FarmConfig.Reload();
                Append($"configreload: bosses {BossConfig.Current.gates.Count} gates, {BossConfig.Current.characters?.Count ?? 0} custom characters");
                break;
            case "configsave":
                // configsave - writes the boss and minigame configs (or their defaults) to Assets/Resources/Config
                // configsave:reset - writes the built-in defaults instead
                if (arg == "reset")
                {
                    Append("configsave: " + JsonConfig.Save(BossConfig.FileName, BossConfig.Defaults()) + " | " + JsonConfig.Save(MinigameConfig.FileName, MinigameConfig.Defaults()) + " (defaults)");
                    BossConfig.Reload(); MinigameConfig.Reload();
                    break;
                }
                BossConfig.Reload(); MinigameConfig.Reload();
                Append("configsave: " + BossConfig.SaveCurrent() + " | " + MinigameConfig.SaveCurrent());
                break;
            case "floorcheck":
                // floorcheck[:Talent1,Talent2] - the slot cards vs every campaign floor (headless): casts and full-bar turns with no talent
                Append(FloorCheck.Run(arg));
                break;
            case "talentmatrix":
            {
                // talentmatrix[:battlesPerPair][|Rarity] - every talent vs every talent; CSVs in Logs/AniGameBridge/TalentMatrix
                var tp = (arg ?? "").Split('|');
                var ms = new TalentMatrixSettings();
                if (tp.Length > 0 && int.TryParse(tp[0], out int per)) ms.battlesPerPair = per;
                if (tp.Length > 1 && Enum.TryParse(tp[1], true, out CardRarity mr)) ms.rarity = mr;
                var mres = TalentMatrix.Run(ms);
                string matrixDir = Path.Combine(Path.GetDirectoryName(StatusPath), "TalentMatrix");
                TalentMatrixWindow.Export(mres, matrixDir);
                Append(mres.SummaryText(12));
                // Battle Log Analyzer: its committed copy of the matrix (used online) follows the newest run
                string analyzerData = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Tools", "BattleLogAnalyzer", "data"));
                if (Directory.Exists(Path.GetDirectoryName(analyzerData)))
                {
                    Directory.CreateDirectory(analyzerData);
                    File.Copy(Path.Combine(matrixDir, "talent_matrix.csv"), Path.Combine(analyzerData, "talent_matrix.csv"), true);
                    File.WriteAllText(Path.Combine(analyzerData, "talent_matrix_meta.json"),
                        $"{{\"battlesPerPair\": {ms.battlesPerPair}, \"rarity\": \"{ms.rarity}\", \"generated\": \"{DateTime.UtcNow:yyyy-MM-ddTHH:mm:ssZ}\", \"game\": \"{Application.version}\"}}");
                    Append("Battle Log Analyzer: matrix copied to Tools/BattleLogAnalyzer/data (commit it to update the online copy)");
                }
                break;
            }
            case "hiddentest":
                // hiddentest[:on|off] - the Test Mode switch for the Hidden Location (PlayerPrefs, not the save)
                if (arg == "on" || arg == "off") PlayerProfile.HiddenTestMode = arg == "on";
                Append($"hiddentest: {(PlayerProfile.HiddenTestMode ? "on" : "off")}");
                break;
            case "hiddengen":
                // hiddengen[:refetch] - builds the Hidden Location (fetches characters from AniList the first time)
                Append(HiddenLocationGenerator.Generate(arg == "refetch"));
                break;
            case "hiddensim":
            {
                // hiddensim[:battlesPerFloor] - every Hidden Location floor vs random teams of 3 max-stat God cards
                var hs = new HiddenSimSettings();
                if (int.TryParse(arg, out int hb)) hs.battlesPerFloor = hb;
                var hr = HiddenSimulator.Run(hs);
                string dir = Path.Combine(Path.GetDirectoryName(StatusPath), "HiddenSim");
                Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "hidden_floors.csv"), hr.FloorsCsv(), new System.Text.UTF8Encoding(true));
                File.WriteAllText(Path.Combine(dir, "hidden_talents.csv"), hr.TalentsCsv(), new System.Text.UTF8Encoding(true));
                File.WriteAllText(Path.Combine(dir, "hidden_samples.csv"), hr.SamplesCsv(), new System.Text.UTF8Encoding(true));
                Append(hr.SummaryText());
                break;
            }
            case "menu":
                Append(EditorApplication.ExecuteMenuItem(arg) ? $"menu: {arg}" : $"menu: '{arg}' not found");
                break;
            case "click":
            {
                // click:GameObjectName - presses the first active Button with that name (play mode testing)
                var btn = UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Button>(FindObjectsSortMode.None).FirstOrDefault(b => b.name == arg && b.isActiveAndEnabled);
                if (btn == null) Append($"click: no active button '{arg}'");
                else { btn.onClick.Invoke(); Append($"click: {arg}"); }
                break;
            }
            case "testbattle":
            {
                // testbattle:PlayerTalents|EnemyTalents (play mode): fights the next floor with those talents
                var tp = (arg ?? "").Split('|');
                GameSession.TestPlayerTalents = tp[0];
                GameSession.TestEnemyTalents = tp.Length > 1 ? tp[1] : null;
                GameSession.StartBattle(PlayerProfile.HighestUnlockedLocation, PlayerProfile.NextFloor(PlayerProfile.HighestUnlockedLocation));
                Append($"testbattle: {arg}");
                break;
            }
            case "balance":
            {
                // balance[:quick|thorough][|rounds=N][|tol=0.05][|lock=A,B] - talent balancer in the background (1v1 + 3v3, every rarity)
                var bs = new TalentBalancerSettings();
                foreach (var part in (arg ?? "").Split('|'))
                {
                    string p = part.Trim().ToLowerInvariant();
                    if (p == "quick") { var q = TalentBalancerSettings.Quick(); q.locked = bs.locked; bs = q; }
                    else if (p == "thorough") { bs.pairBattles = 27; bs.teamBattles = 400; bs.rounds = 4; bs.maxSteps = 5; }
                    else if (p.StartsWith("rounds=") && int.TryParse(p.Substring(7), out int rr)) bs.rounds = rr;
                    else if (p.StartsWith("pair=") && int.TryParse(p.Substring(5), out int pb)) bs.pairBattles = pb;
                    else if (p.StartsWith("team=") && int.TryParse(p.Substring(5), out int tb)) bs.teamBattles = tb;
                    else if (p.StartsWith("tol=") && float.TryParse(p.Substring(4), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float tol)) { bs.tolerance1v1 = tol; bs.tolerance3v3 = tol; }
                    else if (p.StartsWith("lock=")) bs.locked = part.Trim().Substring(5).Split(',').Select(x => x.Trim()).Where(x => x.Length > 0).ToList();
                }
                Append(TalentBalancer.Start(bs));
                break;
            }
            case "balancestatus":
                if (TalentBalancer.Last == null) TalentBalancer.Load();
                Append("balance: " + TalentBalancer.Status() + (TalentBalancer.Running || TalentBalancer.Last == null ? "" : "\n" + TalentBalancer.Summary(TalentBalancer.Last, 40)));
                break;
            case "balancestop":
                Append(TalentBalancer.Stop());
                break;
            case "balanceapply":
                Append(TalentBalancer.Apply());
                break;
            case "balancerevert":
                Append(TalentBalancer.Revert());
                break;
            case "buildscene":
            {
                // buildscene:Buffs = rebuild one generated scene (<Name>Screen.BuildLayout) without touching the others
                if (playing) { Append("Stop play mode first."); break; }
                var st = typeof(TownScreen).Assembly.GetType(arg + "Screen");
                var bm = st != null ? st.GetMethod("BuildLayout", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static) : null;
                if (bm == null) { Append($"buildscene: no {arg}Screen.BuildLayout"); break; }
                AniGameSetup.BuildScene(arg, c => bm.Invoke(null, new object[] { c }));
                Append($"buildscene: {arg} rebuilt");
                break;
            }
            case "npctalk":
            {
                var ts = UnityEngine.Object.FindFirstObjectByType<TownScreen>();
                Append("npctalk: " + (ts != null ? ts.TalkToNearestNpc() : "no TownScreen"));
                break;
            }
            case "worldshot":
                RenderCanvas(Path.Combine(Dir, (string.IsNullOrEmpty(arg) ? "worldshot" : arg) + ".png"), 1920, 1080, true);
                break;
            case "townwarp":
            {
                // townwarp:x,y = reload the town with the hero standing at tile (x, y) (play mode)
                var xy = arg.Split(',');
                if (!playing || xy.Length != 2 || !float.TryParse(xy[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float wx) || !float.TryParse(xy[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float wy)) { Append("townwarp: play mode and x,y needed"); break; }
                GameSession.TownSpawn = null;
                GameSession.TeleportTo = null;
                GameSession.TownFeet = new Vector2(wx, wy);
                UnityEngine.SceneManagement.SceneManager.LoadScene(SceneNames.Town);
                Append($"townwarp: {wx}, {wy}");
                break;
            }
            case "shot":
                string file = Path.Combine(Dir, (string.IsNullOrEmpty(arg) ? "screenshot" : arg) + ".png");
                ScreenCapture.CaptureScreenshot(file);
                Append($"Screenshot requested: {file}");
                break;
            default:
                Append($"Unknown command '{command}'");
                break;
        }
    }
}
