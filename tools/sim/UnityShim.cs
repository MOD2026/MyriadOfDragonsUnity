// Minimal UnityEngine shim for the simulation harness (CR-198): only what the game's pure logic touches.
using System;
namespace UnityEngine
{
    public class Object { public string name; }
    public class MonoBehaviour : Object { public GameObject gameObject; protected static void Destroy(Object o) { } protected static void DontDestroyOnLoad(Object o) { } }
    public class ScriptableObject : Object { }
    [AttributeUsage(AttributeTargets.All, AllowMultiple = true)] public sealed class SerializeField : Attribute { }
    [AttributeUsage(AttributeTargets.All, AllowMultiple = true)] public sealed class HeaderAttribute : Attribute { public HeaderAttribute(string s) { } }
    [AttributeUsage(AttributeTargets.All, AllowMultiple = true)] public sealed class TooltipAttribute : Attribute { public TooltipAttribute(string s) { } }
    [AttributeUsage(AttributeTargets.All, AllowMultiple = true)] public sealed class RangeAttribute : Attribute { public RangeAttribute(float a, float b) { } }
    [AttributeUsage(AttributeTargets.All, AllowMultiple = true)] public sealed class SpaceAttribute : Attribute { public SpaceAttribute() { } public SpaceAttribute(float f) { } }
    [AttributeUsage(AttributeTargets.All, AllowMultiple = true)] public sealed class HideInInspector : Attribute { }
    [AttributeUsage(AttributeTargets.All, AllowMultiple = true)] public sealed class RequireComponent : Attribute { public RequireComponent(Type t) { } }
    public static class Mathf
    {
        public const float PI = (float)Math.PI;
        public static int Clamp(int v, int a, int b) => v < a ? a : v > b ? b : v;
        public static float Clamp(float v, float a, float b) => v < a ? a : v > b ? b : v;
        public static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
        public static int Max(int a, int b) => a > b ? a : b;
        public static float Max(float a, float b) => a > b ? a : b;
        public static int Max(params int[] v) { int m = v[0]; foreach (int x in v) if (x > m) m = x; return m; }
        public static int Min(int a, int b) => a < b ? a : b;
        public static float Min(float a, float b) => a < b ? a : b;
        public static int Min(params int[] v) { int m = v[0]; foreach (int x in v) if (x < m) m = x; return m; }
        public static int Abs(int a) => a < 0 ? -a : a;
        public static float Abs(float a) => a < 0f ? -a : a;
        public static int RoundToInt(float f) => (int)Math.Round(f, MidpointRounding.ToEven);
        public static int FloorToInt(float f) => (int)Math.Floor(f);
        public static int CeilToInt(float f) => (int)Math.Ceiling(f);
        public static float Floor(float f) => (float)Math.Floor(f);
        public static float Ceil(float f) => (float)Math.Ceiling(f);
        public static float Round(float f) => (float)Math.Round(f, MidpointRounding.ToEven);
        public static float Sqrt(float f) => (float)Math.Sqrt(f);
        public static float Pow(float a, float b) => (float)Math.Pow(a, b);
        public static float Lerp(float a, float b, float t) => a + (b - a) * Clamp01(t);
        public static float InverseLerp(float a, float b, float v) => a == b ? 0f : Clamp01((v - a) / (b - a));
        public static float Sign(float f) => f >= 0f ? 1f : -1f;
        public static bool Approximately(float a, float b) => Math.Abs(a - b) < 1e-6f;
        public static float Min(params float[] v) { float m = v[0]; foreach (float x in v) if (x < m) m = x; return m; }
        public static float Max(params float[] v) { float m = v[0]; foreach (float x in v) if (x > m) m = x; return m; }
        public static float Lerp2(float a, float b, float t) => Lerp(a, b, t);
        public static int Sign(int f) => f >= 0 ? 1 : -1;
    }
    public static class Random
    {
        private static System.Random _r = new System.Random(12345);
        public static void InitState(int seed) { _r = new System.Random(seed); }
        public static int Range(int a, int b) => _r.Next(a, b);
        public static float Range(float a, float b) => a + (float)_r.NextDouble() * (b - a);
        public static float value => (float)_r.NextDouble();
    }
    public static class Debug
    {
        public static void Log(object o) { }
        public static void LogWarning(object o) { }
        public static void LogError(object o) { }
        public static void LogFormat(string f, params object[] a) { }
    }
    public struct Color { public float r, g, b, a; public Color(float r, float g, float b, float a = 1f) { this.r = r; this.g = g; this.b = b; this.a = a; } public static Color white => new Color(1, 1, 1, 1); public static Color black => new Color(0, 0, 0, 1); public static Color clear => new Color(0, 0, 0, 0); }
    public struct Vector2 { public float x, y; public Vector2(float x, float y) { this.x = x; this.y = y; } public float magnitude => (float)Math.Sqrt(x * x + y * y); public float sqrMagnitude => x * x + y * y; public static Vector2 Lerp(Vector2 a, Vector2 b, float t) => new Vector2(a.x + (b.x - a.x) * t, a.y + (b.y - a.y) * t); public static Vector2 one => new Vector2(1, 1); public static Vector2 operator /(Vector2 a, float f) => new Vector2(a.x / f, a.y / f); public static Vector2 operator +(Vector2 a, Vector2 b) => new Vector2(a.x + b.x, a.y + b.y); public static Vector2 operator -(Vector2 a, Vector2 b) => new Vector2(a.x - b.x, a.y - b.y); public static Vector2 operator *(Vector2 a, float f) => new Vector2(a.x * f, a.y * f); public static Vector2 zero => new Vector2(0, 0); }
    public struct Vector2Int : IEquatable<Vector2Int> { public int x, y; public Vector2Int(int x, int y) { this.x = x; this.y = y; } public bool Equals(Vector2Int o) => x == o.x && y == o.y; public override bool Equals(object o) => o is Vector2Int v && Equals(v); public override int GetHashCode() => x * 73856093 ^ y; public static Vector2Int operator +(Vector2Int a, Vector2Int b) => new Vector2Int(a.x + b.x, a.y + b.y); public static Vector2Int operator -(Vector2Int a, Vector2Int b) => new Vector2Int(a.x - b.x, a.y - b.y); public static bool operator ==(Vector2Int a, Vector2Int b) => a.Equals(b); public static bool operator !=(Vector2Int a, Vector2Int b) => !a.Equals(b); public static Vector2Int zero => new Vector2Int(0, 0); }
    public struct RectInt { public int x, y, width, height; public RectInt(int x, int y, int w, int h) { this.x = x; this.y = y; width = w; height = h; } public int xMin => x; public int yMin => y; public int xMax => x + width; public int yMax => y + height; public bool Overlaps(RectInt o) => x < o.xMax && xMax > o.x && y < o.yMax && yMax > o.y; public bool Contains(Vector2Int p) => p.x >= x && p.x < xMax && p.y >= y && p.y < yMax; }
    public struct Rect { public float x, y, width, height; public Rect(float x, float y, float w, float h) { this.x = x; this.y = y; width = w; height = h; } public Rect(Vector2 p, Vector2 s) { x = p.x; y = p.y; width = s.x; height = s.y; } public Vector2 position => new Vector2(x, y); public float xMin => x; public float yMin => y; public float xMax => x + width; public float yMax => y + height; public static Rect MinMaxRect(float a, float b, float c, float d) => new Rect(a, b, c - a, d - b); public bool Overlaps(Rect o) => x < o.xMax && xMax > o.x && y < o.yMax && yMax > o.y; public bool Contains(Vector2 p) => p.x >= x && p.x < xMax && p.y >= y && p.y < yMax; public Vector2 center => new Vector2(x + width * 0.5f, y + height * 0.5f); public Vector2 size => new Vector2(width, height); }
    public class Sprite : Object { public static Sprite Create(Texture2D t, Rect r, Vector2 p, float ppu, uint ex = 0, SpriteMeshType m = SpriteMeshType.Tight) => new Sprite(); }
    public class Texture2D : Object { public int width, height; }
    public enum SpriteMeshType { FullRect, Tight }
    public class TextAsset : Object { public string text; }
    public static class Resources
    {
        public static string Root = System.IO.Path.GetFullPath(System.IO.Path.Combine(AppContext.BaseDirectory, "../../../../../Assets/Resources"));
        public static T Load<T>(string path) where T : class
        {
            if (typeof(T) != typeof(TextAsset)) return null;
            foreach (string ext in new[] { ".json", ".txt", ".csv" }) { string f = System.IO.Path.Combine(Root, path + ext); if (System.IO.File.Exists(f)) return new TextAsset { text = System.IO.File.ReadAllText(f) } as T; }
            return null;
        }
    }
    public static class JsonUtility
    {
        public static T FromJson<T>(string json) => System.Text.Json.JsonSerializer.Deserialize<T>(json, new System.Text.Json.JsonSerializerOptions { IncludeFields = true, PropertyNameCaseInsensitive = true });
        public static string ToJson(object o, bool prettyPrint) => ToJson(o);
        public static string ToJson(object o) => System.Text.Json.JsonSerializer.Serialize(o, new System.Text.Json.JsonSerializerOptions { IncludeFields = true });
    }
    public static class Application { public static bool isPlaying => false; public static string persistentDataPath => System.IO.Path.GetTempPath(); }
}
namespace UnityEngine.Events { public class UnityEvent { public void AddListener(Action a) { } public void Invoke() { } } public class UnityEvent<T> { public void AddListener(Action<T> a) { } public void Invoke(T t) { } } }

namespace MyriadOfDragons.Data
{
    /// <summary>Sim shim: an in-memory profile only; the harness never reads or writes a save file.</summary>
    public static class SaveManager
    {
        public static MyriadOfDragons.Save.PlayerProfile SaveData = new MyriadOfDragons.Save.PlayerProfile();
        public static void Save() { }
    }
}

namespace UnityEngine
{
    public enum TextAnchor { UpperLeft, UpperCenter, UpperRight, MiddleLeft, MiddleCenter, MiddleRight, LowerLeft, LowerCenter, LowerRight }
    public enum FontStyle { Normal, Bold, Italic, BoldAndItalic }
    public class Component : Object { public GameObject gameObject; public Transform transform; }
    public class Transform : Component { }
    public class RectTransform : Transform { }
    public class GameObject : Object { }
}
namespace UnityEngine.UI
{
    public class Graphic : UnityEngine.Component { }
    public class MaskableGraphic : Graphic { protected virtual void OnPopulateMesh(VertexHelper vh) { } }
    public class Text : MaskableGraphic { }
    public class Image : MaskableGraphic { }
    public class Button : UnityEngine.Component { }
    public class VertexHelper { }
}

namespace MyriadOfDragons.Metagame { public class RetentionTelemetryOutbox { } }
namespace MyriadOfDragons.UI { public class MetagameWalletStrip { } public class TutorialPresentationMotionAdapter { } }

namespace UnityEngine
{
    public struct Vector3 { public float x, y, z; public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; } public static Vector3 zero => new Vector3(0, 0, 0); }
    public class AudioClip : Object { }
    public class AudioSource : Component { public static void PlayClipAtPoint(AudioClip c, Vector3 p) { } }
}
namespace MyriadOfDragons.UI
{
    public static class CardFaceArt
    {
        public enum Source { Figure, Painting, CardBack }
        public static readonly System.Collections.Generic.HashSet<string> RetiredPaintings = new System.Collections.Generic.HashSet<string>();
        public static UnityEngine.Sprite FigureSprite(string id) => null;
        public static Source Resolve(string id, bool figure, bool painting) => Source.CardBack;
        public static void LogFallbackOnce(string id) { }
    }
    public static class ArcaneUiSprites { public static UnityEngine.Sprite CardBack() => null; }
    /// <summary>Sim shim: the Campaign stage table comes from the engine export (artifacts/sim/stages.json), never re-typed.</summary>
    public static class CampaignMapPresenter
    {
        public static System.Collections.Generic.IReadOnlyList<CampaignStageData> GetAllStagesForTests() => SimData.Stages;
    }
    public static class GameBootstrap { public const int CampaignStaminaCostPerAttempt = 1; }
}
public static class SimData { public static System.Collections.Generic.List<MyriadOfDragons.UI.CampaignStageData> Stages = new System.Collections.Generic.List<MyriadOfDragons.UI.CampaignStageData>(); }
