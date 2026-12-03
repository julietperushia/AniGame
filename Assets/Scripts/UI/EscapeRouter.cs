using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Escape everywhere: closes the top open dialog (its CLOSE / X / CANCEL / OK button), otherwise presses the screen's
/// BACK button. Dialogs with their own Escape handling (PromptKeys) and the guided tours handle it themselves.
/// Created automatically and kept across scenes.
/// </summary>
[DefaultExecutionOrder(-1000)] // before PromptKeys, so a dialog closing this frame doesn't also send us BACK
public class EscapeRouter : MonoBehaviour
{
    static readonly HashSet<string> CloseNames = new HashSet<string> { "Close", "CloseX", "Cancel", "RR Close", "Ok", "NotNow", "CloseButton" };
    static EscapeRouter instance;
    float readyAt;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (instance != null) return;
        var go = new GameObject("EscapeRouter");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<EscapeRouter>();
    }

    void Update()
    {
        var kb = Keyboard.current;
        if (kb == null || !kb.escapeKey.wasPressedThisFrame) return;
        if (Time.unscaledTime < readyAt) return;
        if (TutorialRunner.IsRunning) return;

        // typing in a field: Escape only leaves the field
        var es = EventSystem.current;
        if (es != null && es.currentSelectedGameObject != null)
        {
            var field = es.currentSelectedGameObject.GetComponent<InputField>();
            if (field != null && field.isFocused) { es.SetSelectedGameObject(null); return; }
        }

        // a dialog that closes itself on Escape is open
        foreach (var pk in FindObjectsByType<PromptKeys>(FindObjectsSortMode.None))
            if (pk != null && pk.isActiveAndEnabled && pk.onEscape != null) return;

        Button best = null;
        List<int> bestKey = null;
        Button back = null;
        foreach (var b in FindObjectsByType<Button>(FindObjectsSortMode.None))
        {
            if (b == null || !b.isActiveAndEnabled || !b.interactable) continue;
            if (CloseNames.Contains(b.name))
            {
                var key = DrawKey(b.transform);
                if (best == null || Compare(key, bestKey) > 0) { best = b; bestKey = key; }
            }
            else if (b.name == "BackButton" && back == null) back = b;
        }
        var press = best != null ? best : back;
        if (press == null) return;
        readyAt = Time.unscaledTime + 0.35f;
        press.onClick.Invoke();
    }

    /// <summary>Canvas sorting order, then the sibling index of every parent: bigger = drawn later = on top.</summary>
    static List<int> DrawKey(Transform t)
    {
        var key = new List<int>();
        var canvas = t.GetComponentInParent<Canvas>();
        key.Add(canvas != null ? canvas.rootCanvas.sortingOrder : 0);
        var path = new List<int>();
        for (var p = t; p != null; p = p.parent) path.Add(p.GetSiblingIndex());
        path.Reverse();
        key.AddRange(path);
        return key;
    }

    static int Compare(List<int> a, List<int> b)
    {
        for (int i = 0; i < Mathf.Min(a.Count, b.Count); i++)
            if (a[i] != b[i]) return a[i].CompareTo(b[i]);
        return a.Count.CompareTo(b.Count);
    }
}
