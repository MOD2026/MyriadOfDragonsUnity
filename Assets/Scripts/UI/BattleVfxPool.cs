using System.Collections.Generic;
using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>Small presentation-only pool for the high-frequency battle VFX roots.</summary>
    public sealed class BattleVfxPoolItem : MonoBehaviour
    {
        public string Key;
    }

    public static class BattleVfxPool
    {
        private static readonly Dictionary<string, Stack<GameObject>> Pools = new Dictionary<string, Stack<GameObject>>();
        private static GameObject _poolRoot;
        public static int Hits { get; private set; }
        public static int Misses { get; private set; }

        public static void RecordHitMiss(bool hit) { if (hit) Hits++; else Misses++; }
        public static void ResetAccounting() { Hits = 0; Misses = 0; }

        public static void Warmup(Transform parent)
        {
            if (parent == null) return;
            string[] keys = { "Effect", "FloatingText", "ArrowStreak", "AttackBolt", "AttackTrail", "SynergyIcon_affinity", "SynergyIcon_classhook" };
            for (int i = 0; i < keys.Length; i++)
            {
                GameObject go = Take(keys[i], parent);
                ReleaseOrDestroy(go);
            }
        }

        private static Transform PoolRoot
        {
            get
            {
                if (_poolRoot == null)
                {
                    _poolRoot = new GameObject("BattleVfxPool");
                    _poolRoot.SetActive(false);
                    Object.DontDestroyOnLoad(_poolRoot);
                }
                return _poolRoot.transform;
            }
        }

        private static void ResetForReuse(GameObject go, string key)
        {
            foreach (MonoBehaviour mb in go.GetComponentsInChildren<MonoBehaviour>(true)) if (mb != null) mb.StopAllCoroutines();
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            foreach (CanvasGroup group in go.GetComponentsInChildren<CanvasGroup>(true))
            {
                group.alpha = 1f; group.interactable = false; group.blocksRaycasts = false;
            }
            foreach (UnityEngine.UI.Graphic graphic in go.GetComponentsInChildren<UnityEngine.UI.Graphic>(true))
            {
                Color c = graphic.color; c.a = 1f; graphic.color = c; graphic.canvasRenderer.SetAlpha(1f);
            }
            for (int i = 0; i < go.transform.childCount; i++)
            {
                Transform child = go.transform.GetChild(i);
                if (key == "FloatingText" && child.name == "Text") child.gameObject.SetActive(true);
                else child.gameObject.SetActive(false);
            }
        }

        public static GameObject Take(string key, Transform parent)
        {
            BattleSpikeLogger.Mark("VFX pool Take");
            if (!Pools.TryGetValue(key, out Stack<GameObject> pool))
                Pools[key] = pool = new Stack<GameObject>();
            GameObject go = null;
            while (pool.Count > 0 && go == null) go = pool.Pop();
            RecordHitMiss(go != null);
            if (go == null) go = new GameObject(key, typeof(RectTransform), typeof(BattleVfxPoolItem));
            BattleVfxPoolItem item = go.GetComponent<BattleVfxPoolItem>();
            if (item == null) item = go.AddComponent<BattleVfxPoolItem>();
            item.Key = key;
            go.name = key;
            go.transform.SetParent(parent, false);
            ResetForReuse(go, key);
            go.SetActive(true);
            return go;
        }

        public static bool ReleaseOrDestroy(GameObject go)
        {
            if (go == null) return true;
            BattleVfxPoolItem item = go.GetComponent<BattleVfxPoolItem>();
            if (item == null || string.IsNullOrEmpty(item.Key)) return false;
            if (!Pools.TryGetValue(item.Key, out Stack<GameObject> pool))
                Pools[item.Key] = pool = new Stack<GameObject>();
            go.SetActive(false);
            go.transform.SetParent(PoolRoot, false);
            pool.Push(go);
            return true;
        }

        public static void Clear()
        {
            foreach (Stack<GameObject> pool in Pools.Values)
                while (pool.Count > 0)
                {
                    GameObject go = pool.Pop();
                    if (go != null) Object.Destroy(go);
                }
            Pools.Clear();
            if (_poolRoot != null) { Object.Destroy(_poolRoot); _poolRoot = null; }
        }

        public static string Summary() => "[POOL] hit=" + Hits + " miss=" + Misses;
    }
}
