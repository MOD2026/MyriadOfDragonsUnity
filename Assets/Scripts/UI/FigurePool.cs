using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// CR-491: a pool of reusable instances with a hard cap on how many are in use at once. Plain logic (no Unity objects): the battle figures use it with GameObjects, EditMode tests it with strings.
    /// <see cref="Acquire"/> hands back an idle instance of the key, or creates one, or returns null when <see cref="LiveCap"/> are already out. <see cref="Release"/> takes it back. <see cref="Trim"/> drops the idle instances of keys that are not wanted any more.
    /// </summary>
    public sealed class InstancePool<T> where T : class
    {
        public const int DefaultLiveCap = 18;
        public readonly int LiveCap;
        private readonly Dictionary<string, Stack<T>> _idle = new Dictionary<string, Stack<T>>();
        private readonly HashSet<T> _live = new HashSet<T>();
        public int LiveCount => _live.Count;
        public int IdleCount { get { int n = 0; foreach (var kv in _idle) n += kv.Value.Count; return n; } }
        public int Created { get; private set; }

        public InstancePool(int liveCap = DefaultLiveCap) { LiveCap = Math.Max(0, liveCap); }

        public T Acquire(string key, Func<T> create)
        {
            if (_live.Count >= LiveCap || string.IsNullOrEmpty(key)) return null;
            T item = null;
            if (_idle.TryGetValue(key, out Stack<T> stack) && stack.Count > 0) item = stack.Pop();
            else { item = create != null ? create() : null; if (item != null) Created++; }
            if (item != null) _live.Add(item);
            return item;
        }

        public bool Release(string key, T item)
        {
            if (item == null || string.IsNullOrEmpty(key) || !_live.Remove(item)) return false;
            if (!_idle.TryGetValue(key, out Stack<T> stack)) _idle[key] = stack = new Stack<T>();
            stack.Push(item);
            return true;
        }

        /// <summary>Drops every idle instance whose key is not kept; each dropped one is handed to <paramref name="destroy"/>. Instances in use are never touched. Returns how many were dropped.</summary>
        public int Trim(Func<string, bool> keep, Action<T> destroy)
        {
            int dropped = 0;
            var keys = new List<string>(_idle.Keys);
            foreach (string k in keys)
            {
                if (keep != null && keep(k)) continue;
                foreach (T item in _idle[k]) { destroy?.Invoke(item); dropped++; }
                _idle.Remove(k);
            }
            return dropped;
        }
    }

    /// <summary>CR-491: which prefabs to unload when a battle ends: every loaded card that is not in the keep set.</summary>
    public static class FigureResidency
    {
        public static List<string> ToUnload(IEnumerable<string> loaded, ICollection<string> keep)
        {
            var gone = new List<string>();
            if (loaded == null) return gone;
            foreach (string id in loaded) if (keep == null || !keep.Contains(id)) gone.Add(id);
            return gone;
        }

        /// <summary>The model ids a battle may need for these card ids: the base figure of each card (the premium one is requested only when a unit evolves).</summary>
        public static List<string> IdsFor(IEnumerable<string> cardIds)
        {
            var ids = new List<string>(); var seen = new HashSet<string>();
            if (cardIds != null) foreach (string c in cardIds) if (!string.IsNullOrEmpty(c) && seen.Add(c)) ids.Add(c);
            return ids;
        }
    }

    /// <summary>
    /// CR-491: loads figure prefabs ASYNCHRONOUSLY (Resources.LoadAsync): <see cref="Request"/> starts a load, <see cref="IsReady"/> says whether it is done and has a prefab. While a prefab is not ready the caller keeps the 2D standee, so the first placement has no frame hitch.
    /// A card with no baked prefab ends as "missing" after its two lookups (Baked3D/Figures, then BattleFigures) and is never asked again until <see cref="UnloadAll"/>.
    /// </summary>
    public static class FigurePrefabCache
    {
        private sealed class Entry { public ResourceRequest Request; public AssetBundleRequest PackRequest; public int Stage; public GameObject Prefab; public bool Missing; public float StartedAt; public bool PackOnly; }
        private static readonly Dictionary<string, Entry> Entries = new Dictionary<string, Entry>();
        private static readonly HashSet<string> Warmed = new HashSet<string>();
        private static AssetBundleCreateRequest _packRequest;
        private static AssetBundle _pack;
        private static bool _packUnavailable;
        private static int _packOk;
        private static int _packMissing;

        public static void Request(string id)
        {
            if (string.IsNullOrEmpty(id) || Entries.ContainsKey(id)) return;
            Entry entry = new Entry { StartedAt = Time.realtimeSinceStartup, PackOnly = FigurePackPolicy.AndroidPackRequested };
            if (!entry.PackOnly) entry.Request = Resources.LoadAsync<GameObject>(BattleFigure3D.FirstRoot + id);
            Entries[id] = entry;
        }

        private static void Poll(string id, Entry e)
        {
            if (e.Prefab != null || e.Missing) return;
            if (e.PackOnly)
            {
                PollPack(id, e);
                return;
            }
            if (e.Request == null || !e.Request.isDone) return;
            GameObject found = e.Request.asset as GameObject;
            if (found != null) { e.Prefab = found; Debug.Log("[FIGPACK] source=resources id=" + id + " ms=" + ((Time.realtimeSinceStartup - e.StartedAt) * 1000f).ToString("0")); return; }
            if (e.Stage == 0) { e.Stage = 1; e.Request = Resources.LoadAsync<GameObject>(BattleFigure3D.SecondRoot + id); }
            else { e.Missing = true; Debug.Log("[FIGPACK] source=resources id=" + id + " ms=" + ((Time.realtimeSinceStartup - e.StartedAt) * 1000f).ToString("0") + " fallback=2d"); }
        }

        private static void PollPack(string id, Entry e)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (_packUnavailable) { e.Missing = true; return; }
            if (_pack == null && _packRequest == null)
            {
                string root = UnityEngine.Android.AndroidAssetPacks.GetAssetPackPath(FigurePackPolicy.PackFileName);
                if (string.IsNullOrEmpty(root)) { _packUnavailable = true; e.Missing = true; _packMissing++; LogPackSummary(); return; }
                _packRequest = AssetBundle.LoadFromFileAsync(Path.Combine(root, "figures"));
            }
            if (_pack == null)
            {
                if (!_packRequest.isDone) return;
                _pack = _packRequest.assetBundle;
                _packRequest = null;
                if (_pack == null) { _packUnavailable = true; e.Missing = true; _packMissing++; LogPackSummary(); return; }
            }
            if (e.PackRequest == null) e.PackRequest = _pack.LoadAssetAsync<GameObject>(id);
            if (!e.PackRequest.isDone) return;
            e.Prefab = e.PackRequest.asset as GameObject;
            e.PackRequest = null;
            if (e.Prefab != null) { _packOk++; Debug.Log("[FIGPACK] source=pack id=" + id + " ms=" + ((Time.realtimeSinceStartup - e.StartedAt) * 1000f).ToString("0")); LogPackSummary(); }
            else { e.Missing = true; _packMissing++; LogPackSummary(); }
#else
            e.Missing = true;
#endif
        }

        private static void LogPackSummary()
        {
            Debug.Log("[FIGPACK] source=pack ok=" + _packOk + " missing=" + _packMissing);
        }

        public static bool IsReady(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            if (!Entries.TryGetValue(id, out Entry e)) { Request(id); return false; }
            Poll(id, e);
            return e.Prefab != null;
        }

        public static bool TryGet(string id, out GameObject prefab)
        {
            prefab = null;
            if (!IsReady(id)) return false;
            prefab = Entries[id].Prefab; return true;
        }

        public static IEnumerable<string> Loaded() { foreach (var kv in Entries) if (kv.Value.Prefab != null) yield return kv.Key; }

        /// <summary>Formation warm-up: briefly enables each ready prefab once so shader, mesh and skinning setup is not paid on the first battle frame.</summary>
        public static int WarmupReady()
        {
            int warmed = 0;
            foreach (var kv in Entries)
            {
                if (kv.Value.Prefab == null || !Warmed.Add(kv.Key)) continue;
                GameObject instance = UnityEngine.Object.Instantiate(kv.Value.Prefab);
                instance.SetActive(true);
                instance.SetActive(false);
                UnityEngine.Object.Destroy(instance);
                warmed++;
            }
            return warmed;
        }

        /// <summary>Forgets every prefab except those in <paramref name="keep"/> and lets Unity unload what nothing uses any more.</summary>
        public static void Unload(ICollection<string> keep)
        {
            foreach (string id in FigureResidency.ToUnload(new List<string>(Entries.Keys), keep)) { Entries.Remove(id); Warmed.Remove(id); }
            Resources.UnloadUnusedAssets();
        }

        public static void UnloadAll() { Unload(null); }
    }

    /// <summary>CR-491: the live figure instances of a battle: at most 18 out at once, reused across clashes instead of being instantiated and destroyed per unit.</summary>
    public static class BattleFigurePool
    {
        private static readonly InstancePool<GameObject> Pool = new InstancePool<GameObject>(InstancePool<GameObject>.DefaultLiveCap);
        private static Transform _root;
        public static int LiveCount => Pool.LiveCount;
        public static int IdleCount => Pool.IdleCount;

        private static Transform Root()
        {
            if (_root != null) return _root;
            var go = new GameObject("BattleFigurePool"); go.SetActive(false); UnityEngine.Object.DontDestroyOnLoad(go); _root = go.transform;
            return _root;
        }

        /// <summary>An instance of the prefab under <paramref name="parent"/>, reused when one is idle; null when 18 are already live.</summary>
        public static GameObject Take(string id, GameObject prefab, Transform parent)
        {
            GameObject g = Pool.Acquire(id, () => UnityEngine.Object.Instantiate(prefab));
            if (g == null) return null;
            g.transform.SetParent(parent, false); g.transform.localPosition = Vector3.zero; g.transform.localRotation = Quaternion.identity; g.transform.localScale = Vector3.one;
            g.SetActive(true);
            return g;
        }

        /// <summary>Takes the instance back: switched off, its flash cleared, parked under the pool root.</summary>
        public static void Give(string id, GameObject model)
        {
            if (model == null) return;
            foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true)) foreach (Material m in r.sharedMaterials) if (m != null && m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", Color.black);
            if (!Pool.Release(id, model)) { TransientUiDestroy.Now(model); return; }
            model.SetActive(false); model.transform.SetParent(Root(), false);
        }

        /// <summary>Destroys every idle instance (a battle ended); instances still in use stay.</summary>
        public static void ClearIdle() { Pool.Trim(k => false, g => { if (g != null) TransientUiDestroy.Now(g); }); }

        public static void Clear()
        {
            ClearIdle();
            if (_root != null) { TransientUiDestroy.Now(_root.gameObject); _root = null; }
        }
    }
}
