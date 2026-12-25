// AniGame Battle Simulator (Dec 2026): a tiny stand-in for the parts of UnityEngine the game's battle code uses, so the real
// battle engine (Assets/Scripts) runs on the analyzer server without Unity. Only what the battle needs; nothing draws.
#pragma warning disable CS1591
using System;
using System.Collections.Generic;

namespace UnityEngine
{
    public static class Mathf
    {
        public const float PI = (float)Math.PI;
        public const float Epsilon = 1.401298E-45f;
        public const float Deg2Rad = PI / 180f, Rad2Deg = 180f / PI;
        public const float Infinity = float.PositiveInfinity, NegativeInfinity = float.NegativeInfinity;
        public static int Max(int a, int b) => a > b ? a : b;
        public static float Max(float a, float b) => a > b ? a : b;
        public static int Max(params int[] v) { int m = v[0]; foreach (var x in v) if (x > m) m = x; return m; }
        public static float Max(params float[] v) { float m = v[0]; foreach (var x in v) if (x > m) m = x; return m; }
        public static int Min(int a, int b) => a < b ? a : b;
        public static float Min(float a, float b) => a < b ? a : b;
        public static int Min(params int[] v) { int m = v[0]; foreach (var x in v) if (x < m) m = x; return m; }
        public static float Min(params float[] v) { float m = v[0]; foreach (var x in v) if (x < m) m = x; return m; }
        public static int Clamp(int v, int min, int max) => v < min ? min : v > max ? max : v;
        public static float Clamp(float v, float min, float max) => v < min ? min : v > max ? max : v;
        public static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
        public static float Abs(float v) => Math.Abs(v);
        public static int Abs(int v) => Math.Abs(v);
        public static int RoundToInt(float v) => (int)Math.Round(v, MidpointRounding.ToEven);
        public static float Round(float v) => (float)Math.Round(v, MidpointRounding.ToEven);
        public static int CeilToInt(float v) => (int)Math.Ceiling(v);
        public static int FloorToInt(float v) => (int)Math.Floor(v);
        public static float Ceil(float v) => (float)Math.Ceiling(v);
        public static float Floor(float v) => (float)Math.Floor(v);
        public static float Sqrt(float v) => (float)Math.Sqrt(v);
        public static float Pow(float a, float b) => (float)Math.Pow(a, b);
        public static float Exp(float v) => (float)Math.Exp(v);
        public static float Log(float v) => (float)Math.Log(v);
        public static float Log(float v, float b) => (float)Math.Log(v, b);
        public static float Log10(float v) => (float)Math.Log10(v);
        public static float Sin(float v) => (float)Math.Sin(v);
        public static float Cos(float v) => (float)Math.Cos(v);
        public static float Sign(float v) => v >= 0f ? 1f : -1f;
        public static float Lerp(float a, float b, float t) => a + (b - a) * Clamp01(t);
        public static float LerpUnclamped(float a, float b, float t) => a + (b - a) * t;
        public static float InverseLerp(float a, float b, float v) => a != b ? Clamp01((v - a) / (b - a)) : 0f;
        public static float MoveTowards(float c, float t, float d) => Math.Abs(t - c) <= d ? t : c + Math.Sign(t - c) * d;
        public static float Repeat(float t, float l) => Clamp(t - Floor(t / l) * l, 0f, l);
        public static float PingPong(float t, float l) { t = Repeat(t, l * 2f); return l - Math.Abs(t - l); }
        public static float SmoothStep(float a, float b, float t) { t = Clamp01(t); t = -2f * t * t * t + 3f * t * t; return b * t + a * (1f - t); }
        public static bool Approximately(float a, float b) => Math.Abs(b - a) < Math.Max(1E-06f * Math.Max(Math.Abs(a), Math.Abs(b)), Epsilon * 8f);
    }

    public static class Debug
    {
        public static Action<string> Sink;
        public static void Log(object m) { }
        public static void Log(object m, Object ctx) { }
        public static void LogWarning(object m) { }
        public static void LogWarning(object m, Object ctx) { }
        public static void LogError(object m) => Sink?.Invoke("error: " + m);
        public static void LogError(object m, Object ctx) => Sink?.Invoke("error: " + m);
        public static void LogException(Exception e) => Sink?.Invoke("exception: " + e);
        public static void LogException(Exception e, Object ctx) => Sink?.Invoke("exception: " + e);
        public static void Assert(bool c) { }
    }

    /// <summary>UnityEngine.Random for the few non-battle draws (battles use BattleRandom). Seeded per server thread.</summary>
    public static class Random
    {
        [ThreadStatic] static System.Random rng;
        static System.Random R => rng ??= new System.Random(Environment.TickCount ^ Environment.CurrentManagedThreadId);
        public static int Range(int min, int max) => max <= min ? min : R.Next(min, max);
        public static float Range(float min, float max) => min + (float)R.NextDouble() * (max - min);
        public static float value => (float)R.NextDouble();
        public static void InitState(int seed) => rng = new System.Random(seed);
    }

    [Flags] public enum HideFlags { None = 0, HideInHierarchy = 1, HideInInspector = 2, DontSaveInEditor = 4, NotEditable = 8, DontSaveInBuild = 16, DontUnloadUnusedAsset = 32, DontSave = 52, HideAndDontSave = 61 }

    public class Object
    {
        static int nextId;
        readonly int id = System.Threading.Interlocked.Increment(ref nextId);
        public string name;
        public HideFlags hideFlags;
        public int GetInstanceID() => id;
        public override string ToString() => name ?? GetType().Name;
        public static implicit operator bool(Object o) => o is not null;
        public static void Destroy(Object o) { }
        public static void DestroyImmediate(Object o) { }
        /// <summary>A shallow copy with its own instance id (talent duplicates in 3v3).</summary>
        public static T Instantiate<T>(T original) where T : Object
        {
            var copy = (T)Activator.CreateInstance(original.GetType());
            foreach (var f in original.GetType().GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.FlattenHierarchy))
                if (f.Name != "id") f.SetValue(copy, f.GetValue(original));
            for (var t = original.GetType().BaseType; t != null && t != typeof(object); t = t.BaseType)
                foreach (var f in t.GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic))
                    if (f.Name != "id" && !f.IsInitOnly) f.SetValue(copy, f.GetValue(original));
            return copy;
        }
    }

    public class ScriptableObject : Object
    {
        public static T CreateInstance<T>() where T : ScriptableObject => (T)Activator.CreateInstance(typeof(T));
        public static ScriptableObject CreateInstance(Type t) => (ScriptableObject)Activator.CreateInstance(t);
    }

    public class MonoBehaviour : Object { }
    public class Sprite : Object { }
    public class Texture2D : Object { }
    public class AudioClip : Object { }
    public class GameObject : Object { }

    public struct Color
    {
        public float r, g, b, a;
        public Color(float r, float g, float b, float a = 1f) { this.r = r; this.g = g; this.b = b; this.a = a; }
        public static Color white => new Color(1, 1, 1, 1);
        public static Color black => new Color(0, 0, 0, 1);
        public static Color clear => new Color(0, 0, 0, 0);
        public static Color gray => new Color(0.5f, 0.5f, 0.5f, 1);
        public static Color red => new Color(1, 0, 0, 1);
        public static Color green => new Color(0, 1, 0, 1);
        public static Color blue => new Color(0, 0, 1, 1);
        public static Color yellow => new Color(1, 0.92f, 0.016f, 1);
        public static Color Lerp(Color a, Color b, float t) { t = Mathf.Clamp01(t); return new Color(a.r + (b.r - a.r) * t, a.g + (b.g - a.g) * t, a.b + (b.b - a.b) * t, a.a + (b.a - a.a) * t); }
        public static Color operator *(Color c, float f) => new Color(c.r * f, c.g * f, c.b * f, c.a * f);
    }

    public struct Vector2
    {
        public float x, y;
        public Vector2(float x, float y) { this.x = x; this.y = y; }
        public static Vector2 zero => new Vector2(0, 0);
        public static Vector2 one => new Vector2(1, 1);
    }

    public struct Vector2Int
    {
        public int x, y;
        public Vector2Int(int x, int y) { this.x = x; this.y = y; }
    }

    public struct Vector3
    {
        public float x, y, z;
        public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
    }

    public static class ColorUtility
    {
        public static string ToHtmlStringRGB(Color c) => $"{(int)(Mathf.Clamp01(c.r) * 255):X2}{(int)(Mathf.Clamp01(c.g) * 255):X2}{(int)(Mathf.Clamp01(c.b) * 255):X2}";
        public static bool TryParseHtmlString(string s, out Color c) { c = Color.white; return false; }
    }

    public static class Application
    {
        public static bool isPlaying => true;
        public static bool isEditor => false;
        public static string dataPath = "";
        public static string persistentDataPath = "";
        public static string version = "";
    }

    public static class Time
    {
        public static float realtimeSinceStartup => (float)(Environment.TickCount64 / 1000.0);
        public static float time => realtimeSinceStartup;
        public static float unscaledTime => realtimeSinceStartup;
        public static float deltaTime => 0f;
        public static float unscaledDeltaTime => 0f;
        public static float timeScale { get; set; } = 1f;
    }

    public static class Resources
    {
        public static Func<string, Type, Object> Loader;
        public static T Load<T>(string path) where T : Object => Loader?.Invoke(path, typeof(T)) as T;
        public static Object Load(string path) => Loader?.Invoke(path, typeof(Object));
    }

    public static class PlayerPrefs
    {
        static readonly Dictionary<string, object> d = new Dictionary<string, object>();
        public static int GetInt(string k, int def = 0) => d.TryGetValue(k, out var v) && v is int i ? i : def;
        public static void SetInt(string k, int v) => d[k] = v;
        public static string GetString(string k, string def = "") => d.TryGetValue(k, out var v) && v is string s ? s : def;
        public static void SetString(string k, string v) => d[k] = v;
        public static float GetFloat(string k, float def = 0f) => d.TryGetValue(k, out var v) && v is float f ? f : def;
        public static void SetFloat(string k, float v) => d[k] = v;
        public static bool HasKey(string k) => d.ContainsKey(k);
        public static void DeleteKey(string k) => d.Remove(k);
        public static void Save() { }
    }

    public interface ISerializationCallbackReceiver { void OnBeforeSerialize(); void OnAfterDeserialize(); }

    [AttributeUsage(AttributeTargets.All, AllowMultiple = true)] public class TooltipAttribute : Attribute { public TooltipAttribute(string t) { } }
    [AttributeUsage(AttributeTargets.All, AllowMultiple = true)] public class HeaderAttribute : Attribute { public HeaderAttribute(string t) { } }
    [AttributeUsage(AttributeTargets.All, AllowMultiple = true)] public class SpaceAttribute : Attribute { public SpaceAttribute() { } public SpaceAttribute(float h) { } }
    [AttributeUsage(AttributeTargets.All)] public class RangeAttribute : Attribute { public RangeAttribute(float a, float b) { } }
    [AttributeUsage(AttributeTargets.All)] public class MinAttribute : Attribute { public MinAttribute(float a) { } }
    [AttributeUsage(AttributeTargets.All)] public class TextAreaAttribute : Attribute { public TextAreaAttribute() { } public TextAreaAttribute(int a, int b) { } }
    [AttributeUsage(AttributeTargets.All)] public class MultilineAttribute : Attribute { public MultilineAttribute() { } public MultilineAttribute(int a) { } }
    [AttributeUsage(AttributeTargets.All)] public class SerializeField : Attribute { }
    [AttributeUsage(AttributeTargets.All)] public class HideInInspector : Attribute { }
    [AttributeUsage(AttributeTargets.All)] public class SerializeReference : Attribute { }
    [AttributeUsage(AttributeTargets.All)] public class ContextMenu : Attribute { public ContextMenu(string n) { } }
    [AttributeUsage(AttributeTargets.All)] public class DisallowMultipleComponent : Attribute { }
    [AttributeUsage(AttributeTargets.All)] public class RequireComponent : Attribute { public RequireComponent(Type t) { } }
    [AttributeUsage(AttributeTargets.Class)] public class CreateAssetMenuAttribute : Attribute { public string menuName, fileName; public int order; }
}

namespace UnityEngine.Serialization
{
    [AttributeUsage(AttributeTargets.Field, AllowMultiple = true)] public class FormerlySerializedAsAttribute : Attribute { public FormerlySerializedAsAttribute(string n) { } }
}
