using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>Reusable 3D figure billboard for non-battle screens. It owns only the view shell; model instances return to BattleFigurePool.</summary>
    public sealed class FigureBillboard : IDisposable
    {
        private const int TextureSize = 256;
        private const int TexturePoolCap = 8;
        private static readonly List<FigureBillboard> Live = new List<FigureBillboard>(4);
        private static readonly Stack<RenderTexture> TexturePool = new Stack<RenderTexture>(4);
        private GameObject _root, _model;
        private RenderTexture _texture;
        private Camera _camera;
        private Animator _animator;
        private string _figureId;
        private bool _disposed;

        public RawImage View { get; private set; }
        public static int LiveCount => Live.Count;

        public static bool CanCreate(DeviceTier tier, int liveCount) => liveCount < (tier == DeviceTier.Low ? 2 : 4);

        public static FigureBillboard Create(Transform parent, string figureId, string clipName, float sizePx, bool loop)
        {
            if (parent == null || string.IsNullOrEmpty(figureId)) return null;
            DeviceTier tier = DeviceTiers.Current;
            if (!CanCreate(tier, Live.Count))
            {
                Debug.Log("[BILLBOARD] cap tier=" + tier + " live=" + Live.Count);
                return null;
            }
            FigurePrefabCache.Request(figureId);
            if (!FigurePrefabCache.TryGet(figureId, out GameObject prefab)) return null;
            FigureBillboard billboard = new FigureBillboard();
            if (!billboard.Build(parent, figureId, clipName, sizePx, loop, prefab)) { billboard.Dispose(); return null; }
            Live.Add(billboard);
            Debug.Log("[BILLBOARD] created id=" + figureId + " live=" + Live.Count + " cap=" + (tier == DeviceTier.Low ? 2 : 4));
            return billboard;
        }

        public void SetClip(string clipName)
        {
            SetClip(clipName, 0f);
        }

        public void SetClip(string clipName, float normalizedOffset)
        {
            if (_disposed || _animator == null || string.IsNullOrEmpty(clipName)) return;
            AnimationClip clip = ResolveClip(clipName);
            if (clip == null) return;
            RuntimeAnimatorController controller = _animator.runtimeAnimatorController;
            if (controller == null) return;
            AnimatorOverrideController overrides = controller as AnimatorOverrideController ?? new AnimatorOverrideController(controller);
            AnimationClip[] slots = controller.animationClips;
            for (int i = 0; i < slots.Length; i++)
                if (slots[i] != null && slots[i].name.ToLowerInvariant().Contains("idle")) overrides[slots[i]] = clip;
            _animator.runtimeAnimatorController = overrides;
            _animator.CrossFadeInFixedTime(BattleFigureAnim.StateIdle, 0.15f, 0, Mathf.Clamp01(normalizedOffset));
            _animator.Update(0f);
        }

        /// <summary>Faces a march heading without mirroring the rendered figure. Reduced Motion keeps the same yaw and freezes the first frame.</summary>
        public void SetYaw(float degrees)
        {
            if (_disposed || _model == null) return;
            _model.transform.localRotation = Quaternion.Euler(0f, degrees, 0f);
        }

        public void SetSpeed(float speed)
        {
            if (_disposed || _animator == null) return;
            _animator.speed = MotionPolicy.ReduceMotion ? 0f : Mathf.Clamp(speed, 1f, 1.6f);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            if (_animator != null) _animator.enabled = false;
            if (_model != null) { BattleFigurePool.Give(_figureId, _model); _model = null; }
            if (_camera != null)
            {
                if (_camera.targetTexture == _texture) _camera.targetTexture = null;
                UnityEngine.Object.Destroy(_camera.gameObject);
            }
            if (_root != null) UnityEngine.Object.Destroy(_root);
            if (_texture != null)
            {
                _texture.Release();
                if (_texture.width == TextureSize && _texture.height == TextureSize && _texture.format == RenderTextureFormat.ARGB32 && _texture.depth == 24 && TexturePool.Count < TexturePoolCap) TexturePool.Push(_texture);
                else UnityEngine.Object.Destroy(_texture);
                _texture = null;
            }
            Live.Remove(this);
            Debug.Log("[BILLBOARD] disposed id=" + _figureId + " live=" + Live.Count);
        }

        private bool Build(Transform parent, string figureId, string clipName, float sizePx, bool loop, GameObject prefab)
        {
            _figureId = figureId;
            _root = new GameObject("FigureBillboard_" + figureId, typeof(RectTransform), typeof(RawImage));
            _root.transform.SetParent(parent, false);
            RectTransform rootRect = (RectTransform)_root.transform;
            rootRect.sizeDelta = new Vector2(sizePx, sizePx);
            View = _root.GetComponent<RawImage>(); View.raycastTarget = false;
            _texture = TakeTexture();
            _texture.name = "FigureBillboardRT"; _texture.filterMode = FilterMode.Bilinear; _texture.Create(); View.texture = _texture;
            GameObject cameraObject = new GameObject("FigureBillboardCamera"); _camera = cameraObject.AddComponent<Camera>();
            _camera.orthographic = true; _camera.orthographicSize = 1.35f; _camera.clearFlags = CameraClearFlags.SolidColor; _camera.backgroundColor = new Color(0f, 0f, 0f, 0f); _camera.targetTexture = _texture; _camera.cullingMask = 1 << BattleFigureStage.FigureLayer; _camera.nearClipPlane = 0.01f; _camera.farClipPlane = 100f;
            cameraObject.transform.position = new Vector3(22000f, 0f, -10f);
            _model = BattleFigurePool.Take(figureId, prefab, cameraObject.transform);
            if (_model == null) return false;
            SetLayer(_model, BattleFigureStage.FigureLayer);
            _model.transform.localPosition = Vector3.zero; SetYaw(FigureFacing.ExtraYaw(figureId));
            _animator = _model.GetComponentInChildren<Animator>(true);
            if (_animator != null) { _animator.applyRootMotion = false; _animator.cullingMode = AnimatorCullingMode.AlwaysAnimate; _animator.enabled = !MotionPolicy.ReduceMotion; }
            SetClip(clipName); SetSpeed(loop && !MotionPolicy.ReduceMotion ? 1f : 0f);
            _camera.transform.LookAt(new Vector3(22000f, 0.9f, 0f));
            return true;
        }

        private static RenderTexture TakeTexture()
        {
            while (TexturePool.Count > 0)
            {
                RenderTexture pooled = TexturePool.Pop();
                if (pooled != null && pooled.width == TextureSize && pooled.height == TextureSize && pooled.format == RenderTextureFormat.ARGB32 && pooled.depth == 24) return pooled;
                if (pooled != null) UnityEngine.Object.Destroy(pooled);
            }
            return new RenderTexture(TextureSize, TextureSize, 24, RenderTextureFormat.ARGB32);
        }

        private static AnimationClip ResolveClip(string clipName)
        {
            string key = clipName.StartsWith("clip_", StringComparison.OrdinalIgnoreCase) ? clipName : "clip_" + clipName;
            AnimationClip direct = Resources.Load<AnimationClip>("BattleFigureSource/clips2/" + key);
            if (direct != null) return direct;
            AnimationClip[] clips = Resources.LoadAll<AnimationClip>("BattleFigureSource/clips2");
            for (int i = 0; i < clips.Length; i++)
                if (clips[i] != null && (string.Equals(clips[i].name, clipName, StringComparison.OrdinalIgnoreCase) || string.Equals(clips[i].name, key, StringComparison.OrdinalIgnoreCase))) return clips[i];
            direct = Resources.Load<AnimationClip>("BattleFigureSource/clips3/" + key);
            if (direct != null) return direct;
            clips = Resources.LoadAll<AnimationClip>("BattleFigureSource/clips3");
            for (int i = 0; i < clips.Length; i++)
                if (clips[i] != null && (string.Equals(clips[i].name, clipName, StringComparison.OrdinalIgnoreCase) || string.Equals(clips[i].name, key, StringComparison.OrdinalIgnoreCase))) return clips[i];
            direct = Resources.Load<AnimationClip>("BattleFigureSource/clips4/" + key);
            if (direct != null) return direct;
            clips = Resources.LoadAll<AnimationClip>("BattleFigureSource/clips4");
            for (int i = 0; i < clips.Length; i++)
                if (clips[i] != null && (string.Equals(clips[i].name, clipName, StringComparison.OrdinalIgnoreCase) || string.Equals(clips[i].name, key, StringComparison.OrdinalIgnoreCase))) return clips[i];
            direct = Resources.Load<AnimationClip>("BattleFigureSource/clips5/" + key);
            if (direct != null) return direct;
            clips = Resources.LoadAll<AnimationClip>("BattleFigureSource/clips5");
            for (int i = 0; i < clips.Length; i++)
                if (clips[i] != null && (string.Equals(clips[i].name, clipName, StringComparison.OrdinalIgnoreCase) || string.Equals(clips[i].name, key, StringComparison.OrdinalIgnoreCase))) return clips[i];
            direct = Resources.Load<AnimationClip>("BattleFigureSource/clips6/" + key);
            if (direct != null) return direct;
            clips = Resources.LoadAll<AnimationClip>("BattleFigureSource/clips6");
            for (int i = 0; i < clips.Length; i++)
                if (clips[i] != null && (string.Equals(clips[i].name, clipName, StringComparison.OrdinalIgnoreCase) || string.Equals(clips[i].name, key, StringComparison.OrdinalIgnoreCase))) return clips[i];
            direct = Resources.Load<AnimationClip>("BattleFigureSource/clips7/" + key);
            if (direct != null) return direct;
            clips = Resources.LoadAll<AnimationClip>("BattleFigureSource/clips7");
            for (int i = 0; i < clips.Length; i++)
                if (clips[i] != null && (string.Equals(clips[i].name, clipName, StringComparison.OrdinalIgnoreCase) || string.Equals(clips[i].name, key, StringComparison.OrdinalIgnoreCase))) return clips[i];
            return null;
        }

        private static void SetLayer(GameObject root, int layer)
        {
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true)) child.gameObject.layer = layer;
        }
    }
}
