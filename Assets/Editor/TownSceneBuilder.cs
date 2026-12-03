using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Builds the Town and Tower scenes (Tools > AniGame > Steps > Build Town Scenes) without touching the other scenes.
/// Runs once by itself after a script reload when the pixel art is there but the scenes are missing.
/// </summary>
[InitializeOnLoad]
public static class TownSceneBuilder
{
    const string ScenesFolder = "Assets/Scenes";
    const string LayoutPath = "Assets/Resources/Pixel/town_layout.json";

    static TownSceneBuilder()
    {
        EditorApplication.delayCall += AutoBuild;
    }

    static string PathOf(string scene) => $"{ScenesFolder}/{scene}.unity";

    static bool Ready(string scene) =>
        File.Exists(PathOf(scene)) && EditorBuildSettings.scenes.Any(s => s.path == PathOf(scene) && s.enabled);

    static void AutoBuild()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            EditorApplication.delayCall += AutoBuild; // try again when the editor is idle
            return;
        }
        if (!File.Exists(LayoutPath)) return;
        if (Ready(SceneNames.Town) && Ready(SceneNames.Tower)) { EnsureTownFirst(); return; }
        Debug.Log("[AniGame] " + Build());
    }

    /// <summary>The game starts in the town: it is the first scene of the build.</summary>
    static void EnsureTownFirst()
    {
        var list = EditorBuildSettings.scenes.ToList();
        int i = list.FindIndex(s => s.path == PathOf(SceneNames.Town));
        if (i <= 0) return;
        var town = list[i];
        list.RemoveAt(i);
        list.Insert(0, new EditorBuildSettingsScene(town.path, true));
        EditorBuildSettings.scenes = list.ToArray();
        Debug.Log("[AniGame] The town is now the first scene: the game starts there.");
    }

    [MenuItem("Tools/AniGame/Steps/Build Town Scenes")]
    public static void BuildMenu() => Debug.Log("[AniGame] " + Build());

    public static string Build()
    {
        if (EditorApplication.isPlaying) return "Stop Play mode first.";
        for (int i = 0; i < SceneManager.sceneCount; i++)
            if (string.IsNullOrEmpty(SceneManager.GetSceneAt(i).path))
                return "Town scenes not built: save or close the untitled scene first, then Tools > AniGame > Steps > Build Town Scenes.";
        Directory.CreateDirectory(ScenesFolder);
        var keep = SceneManager.GetActiveScene();
        Make(SceneNames.Town, c => TownScreen.BuildLayout(c));
        Make(SceneNames.Tower, c => TowerScreen.BuildLayout(c));
        if (keep.IsValid() && keep.isLoaded) SceneManager.SetActiveScene(keep);

        var list = EditorBuildSettings.scenes.ToList();
        foreach (var name in new[] { SceneNames.Town, SceneNames.Tower })
        {
            int i = list.FindIndex(s => s.path == PathOf(name));
            if (i >= 0) list[i] = new EditorBuildSettingsScene(PathOf(name), true);
            else list.Add(new EditorBuildSettingsScene(PathOf(name), true));
        }
        EditorBuildSettings.scenes = list.ToArray();
        EnsureTownFirst();
        return "Town and Tower scenes built and added to the build settings.";
    }

    /// <summary>Same setup as AniGameSetup.BuildScene, but additive so the open scene stays open.</summary>
    static void Make(string name, Action<RectTransform> build)
    {
        for (int i = 0; i < SceneManager.sceneCount; i++)
            if (SceneManager.GetSceneAt(i).path == PathOf(name))
            {
                Debug.Log($"[AniGame] {name} is open in the editor: not rebuilt (open another scene to rebuild it).");
                return;
            }
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        try
        {
        SceneManager.SetActiveScene(scene);

        var camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        var cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = UIFactory.BgDark;
        cam.orthographic = true;
        camGo.transform.position = new Vector3(0f, 0f, -10f);
        camGo.AddComponent<AudioListener>();

        new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));

        var canvasGo = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGo.layer = 5;
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<AdaptiveCanvasScaler>();

        build((RectTransform)canvasGo.transform);

        new GameObject("SFX").AddComponent<SfxSynth>();

        EditorSceneManager.SaveScene(scene, PathOf(name));
        }
        finally
        {
            EditorSceneManager.CloseScene(scene, true); // never leave the temporary scene open
        }
    }
}
