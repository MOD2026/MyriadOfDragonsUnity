using System;
using System.Collections.Generic;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Combat;
using MyriadOfDragons.Metagame;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>Stable board slot identity for a unit tile; unlike sibling order it survives child UI and retry objects.</summary>
    internal sealed class BattleFigurePlacement : MonoBehaviour
    {
        public bool Enemy;
        public int Row;
        public int Column;
    }

    /// <summary>CR-430 slice 1 (plan docs/BATTLE_3D_FIGURES_PLAN_2026-10-24.md, approved by CC13): which 3D model a card shows. Evolution steps 0 to 2 use the base model <c>&lt;card_id&gt;</c>, step 3 the <c>&lt;card_id&gt;_premium</c> model;
    /// a missing premium falls back to the base model, a missing base model to nothing (the caller then keeps the 2D standee). Pure: the lookup is passed in.</summary>
    public static class FigureModelId
    {
        public const int PremiumStep = 3;
        public const string PremiumSuffix = "_premium", V3Suffix = "_v3";

        public static string Resolve(string cardId, int evolutionStep, Func<string, bool> modelExists)
        {
            if (string.IsNullOrEmpty(cardId) || modelExists == null) return null;
            if (modelExists(cardId + V3Suffix)) return cardId + V3Suffix;      // CR-1707: ANY card with a "<cardId>_v3" model uses it, before the premium step and the base model (this includes dragon_rider and iron_dragon, as before); no _v3 model = nothing changes
            if (evolutionStep >= PremiumStep && modelExists(cardId + PremiumSuffix)) return cardId + PremiumSuffix;
            return modelExists(cardId) ? cardId : null;
        }
    }

    /// <summary>CR-430: how many figures are live per tier (High: all 18 on the board; Mid: the front row of each lane only; Low: none, every unit keeps its sprite). A unit beyond its tier's cap keeps the sprite impostor.</summary>
    public static class BattleFigurePolicy
    {
        public const int HighCap = 18, MidCap = 6;

        /// <summary>FR: the tier the 3D figures obey. A Windows standalone player is a PC (never "Low" because SystemInfo reports 4 cores or a small graphics budget), so it always runs the High policy; mobile keeps its detected tier (Mid front row, Low stays 2D).</summary>
        public static DeviceTier FigureTier(DeviceTier detected, RuntimePlatform platform)
        {
            bool pc = platform == RuntimePlatform.WindowsPlayer || platform == RuntimePlatform.WindowsEditor || platform == RuntimePlatform.OSXPlayer || platform == RuntimePlatform.LinuxPlayer;
            return pc ? DeviceTier.High : detected;
        }

        /// <summary>The figure tier of this device right now.</summary>
        public static DeviceTier FigureTierNow => FigureTier(DeviceTiers.Current, Application.platform);

        public static bool LiveAllowed(DeviceTier tier, int row, int liveCount)
        {
            return liveCount < DeviceTiers.MaxAnimatedFigures(tier);
        }

        /// <summary>Whole-body idle motion only (the models are static meshes): a slow rise and a sway in pixels and degrees at time t, with a per-figure phase so a row does not move in step.</summary>
        public static void Idle(float t, float phase, out float risePx, out float swayDeg)
        {
            risePx = Mathf.Sin((t + phase) * (Mathf.PI * 2f / 2.4f)) * 2f; swayDeg = 0f;      // P2364: a small vertical breath only: the roll (+-2 degrees) and the pitch below rocked the figures like a boat
        }

        public static float IdleSwayX(float t, float phase) => 0f;      // P2364: was +-4 degrees of pitch with the period of the roll: no sideways or rocking idle

        /// <summary>FR: breathing scale around 1 (plus or minus 1 percent, about a 3 second cycle), with the per-figure phase.</summary>
        public static float Breath(float t, float phase) => 1f + 0.0125f * (Mathf.Sin((t + phase) * (Mathf.PI * 2f / 2.4f)) + 1f);

        /// <summary>An attack lunge: 0 to 1 over the wind-up and back, as a fraction of the lunge distance.</summary>
        public static float Lunge01(float u) => u <= 0f || u >= 1f ? 0f : Mathf.Sin(u * Mathf.PI);
    }

    /// <summary>CR-430: the ONE figure camera and its RenderTexture. Live 3D figures stand at the far-away stage origin on a dedicated layer; the camera is orthographic (1 world unit = 1 canvas pixel of the 1920x1080 reference), so a figure is placed over its tile by
    /// pixel position. The RenderTexture shows in one RawImage above the tiles and below the HUD. Not a fake depth: the figures are real meshes lit by one real light.</summary>
    public sealed class BattleFigureStage : MonoBehaviour
    {
        public const int FigureLayer = 30;
        public static readonly Vector3 Origin = new Vector3(20000f, 0f, 0f);

        public static BattleFigureStage Instance { get; private set; }
        public Camera Cam { get; private set; }
        public RenderTexture Target { get; private set; }
        public RawImage View { get; private set; }
        public int LiveCount => _figures.Count;
        private readonly List<BattleFigure3D> _figures = new List<BattleFigure3D>();
        private Material _gradeMaterial;

        public static BattleFigureStage Ensure(Transform viewParent)
        {
            if (Instance != null) { if (Instance.View != null && viewParent != null && Instance.View.transform.parent != viewParent) Instance.View.transform.SetParent(viewParent, false); return Instance; }
            var go = new GameObject("BattleFigureStage");
            Instance = go.AddComponent<BattleFigureStage>();
            Instance.Build(viewParent);
            BattleFrameSampler.Begin();      // CR-481: development builds only
            return Instance;
        }

        public static void Close()
        {
            if (Instance == null) return;
            BattleFigureStage s = Instance; Instance = null;
            foreach (BattleFigure3D figure in s._figures) if (figure != null) figure.ReleasePremiumPresenceForStage();
            if (s.Target != null) { s.Target.Release(); DestroyImmediate(s.Target); }
            if (s._gradeMaterial != null) DestroyImmediate(s._gradeMaterial);
            if (s.View != null) DestroyImmediate(s.View.gameObject);
            DestroyImmediate(s.gameObject);
        }

        private void Build(Transform viewParent)
        {
            Target = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32) { antiAliasing = DeviceTiers.Current == DeviceTier.High ? 4 : 2, name = "BattleFigureRT" };
            var camGo = new GameObject("BattleFigureCamera"); camGo.transform.SetParent(transform, false);
            Cam = camGo.AddComponent<Camera>();
            Cam.orthographic = true; Cam.orthographicSize = 540f; Cam.nearClipPlane = 0.1f; Cam.farClipPlane = 4000f;
            Cam.clearFlags = CameraClearFlags.SolidColor; Cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            Cam.cullingMask = 1 << FigureLayer; Cam.targetTexture = Target; Cam.allowMSAA = true; Cam.depth = -50;
            camGo.transform.position = Origin + new Vector3(0f, 0f, -1000f);
            var lightGo = new GameObject("BattleFigureLight"); lightGo.transform.SetParent(transform, false); lightGo.layer = FigureLayer;
            var light = lightGo.AddComponent<Light>(); light.type = LightType.Directional; light.intensity = 0.72f; light.shadows = LightShadows.None; light.cullingMask = 1 << FigureLayer;
            light.color = Color.white;
            lightGo.transform.rotation = Quaternion.Euler(28f, -22f, 0f);
            var rimGo = new GameObject("BattleFigureRimLight"); rimGo.transform.SetParent(transform, false); rimGo.layer = FigureLayer;
            var rim = rimGo.AddComponent<Light>(); rim.type = LightType.Directional; rim.intensity = 0.10f; rim.color = new Color(0.55f, 0.72f, 1f); rim.shadows = LightShadows.None; rim.cullingMask = 1 << FigureLayer;
            rimGo.transform.rotation = Quaternion.Euler(18f, 148f, 0f);
            var viewGo = new GameObject("BattleFigureView", typeof(RectTransform), typeof(RawImage));
            if (viewParent != null) viewGo.transform.SetParent(viewParent, false);
            var rt = (RectTransform)viewGo.transform; rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            View = viewGo.GetComponent<RawImage>(); View.texture = Target; View.raycastTarget = false;
            _gradeMaterial = BattleFigureGrade.Apply(View, out bool shaderOk);
            BattleFigureGrade.LogOnce(shaderOk);
        }

        public void Register(BattleFigure3D f)
        {
            if (_figures.Contains(f)) return;
            _figures.Add(f);
            if (!_perfLogged && _figures.Count >= BattleFigurePolicy.HighCap) LogPerformanceBudget();
        }
        public void BeginGangFight(int clashIndex)
        {
            if (!GangFightConfig.Enabled) return;
            int player = 0, enemy = 0;
            foreach (BattleFigure3D figure in _figures)
            {
                if (figure == null || !figure.isActiveAndEnabled) continue;
                int index = figure.Enemy ? enemy++ : player++;
                float spread = (index - 1f) * 150f;
                float x = (figure.Enemy ? 260f : -260f) + spread * 0.28f;
                float y = (index % 3 - 1) * 80f;
                figure.BeginGangFight(Origin + new Vector3(x, -y, figure.Enemy ? -1.5f : -2.5f));
            }
            Debug.Log("[GANGFIGHT] clash=" + clashIndex + " enabled=true figures=" + (player + enemy));
        }
        public void Unregister(BattleFigure3D f) { _figures.Remove(f); }
        public void ReleasePremiumPresence()
        {
            foreach (BattleFigure3D figure in _figures) if (figure != null) figure.ReleasePremiumPresenceForStage();
        }
        public void PlayOutcome(bool playerWon, int clashIndex)
        {
            foreach (BattleFigure3D f in _figures)
            {
                if (f == null || !f.isActiveAndEnabled) continue;
                if (f.Enemy == playerWon) f.PlayDie();
                else f.PlayVictory(clashIndex);
            }
        }
        public void ResetCombatAnimationCounts()
        {
            foreach (BattleFigure3D f in _figures) if (f != null) { f._attacks = 0; f._hits = 0; f._deaths = 0; }
        }
        public void LogCombatAnimationCounts()
        {
            foreach (BattleFigure3D f in _figures)
                if (f != null) Debug.Log("[COMBATANIM] id=" + f.ModelId + " attacks=" + f._attacks + " hits=" + f._hits + " deaths=" + f._deaths);
        }
        public void LogCombatIdle()
        {
            int figures = 0, looping = 0;
            foreach (BattleFigure3D f in _figures)
            {
                if (f == null || !f.isActiveAndEnabled || !f.HasSkeleton) continue;
                figures++;
                if (f.IsIdleLooping) looping++;
            }
            Debug.Log("[COMBATIDLE] figures=" + figures + " looping=" + looping);
        }
        public void BeginCombatIdle()
        {
            int seed = 0;
            foreach (BattleFigure3D f in _figures)
                if (f != null && f.isActiveAndEnabled && f.HasSkeleton) f.BeginCombatIdle(seed++);
        }
        public int ActiveFigureCount() { int count = 0; foreach (BattleFigure3D f in _figures) if (f != null && f.isActiveAndEnabled) count++; return count; }
        public void GetPerformance(out int figures, out int triangles, out int skinnedMeshes, out float textureMb)
        {
            figures = triangles = skinnedMeshes = 0; textureMb = 0f;
            var textures = new HashSet<Texture2D>();
            foreach (BattleFigure3D f in _figures)
            {
                if (f == null || !f.isActiveAndEnabled || f.Model == null) continue;
                figures++;
                foreach (Renderer renderer in f.Model.GetComponentsInChildren<Renderer>(true))
                {
                    MeshFilter filter = renderer.GetComponent<MeshFilter>();
                    Mesh mesh = filter != null ? filter.sharedMesh : (renderer as SkinnedMeshRenderer)?.sharedMesh;
                    if (renderer is SkinnedMeshRenderer) skinnedMeshes++;
                    if (mesh != null)
                    {
                        for (int subMesh = 0; subMesh < mesh.subMeshCount; subMesh++)
                            triangles += (int)(mesh.GetIndexCount(subMesh) / 3u);
                    }
                    foreach (Material material in renderer.sharedMaterials)
                    {
                        Texture2D tex = material != null ? material.mainTexture as Texture2D : null;
                        if (tex != null) textures.Add(tex);
                    }
                }
            }
            foreach (Texture2D tex in textures) textureMb += tex.width * tex.height * 4f / (1024f * 1024f);
        }
        private void LogPerformanceBudget()
        {
            _perfLogged = true;
            GetPerformance(out int figures, out int triangles, out int skinnedMeshes, out float textureMb);
            Debug.Log("[PERF] figures=" + figures + " tris=" + triangles + " skinned=" + skinnedMeshes + " texMB=" + textureMb.ToString("0.0") + " avgMs=unmeasured worstMs=unmeasured cap=" + BattleFigurePolicy.HighCap);
        }
        public void LogMotionSummaryOnce()
        {
            if (_motionLogged) return;
            _motionLogged = true;
            int active = 0, attack = 0, hit = 0, death = 0, nonHumanoid = 0;
            foreach (BattleFigure3D f in _figures)
            {
                if (f == null || !f.isActiveAndEnabled) continue;
                active++; attack++; hit++; death++;
                if (f.IsNonHumanoidMotion) nonHumanoid++;
            }
            Debug.Log($"[MOTION] idle={(MotionPolicy.ReduceMotion ? 0 : active)} attack={attack} hit={hit} death={death} nonHumanoid={nonHumanoid}");
        }
        private bool _motionLogged;
        private bool _perfLogged;
    }

    /// <summary>CR-430: one live figure over one unit tile. Whole-body animation only (breathe / sway, lunge, flinch): the Hunyuan models are static meshes. The 2D standee under it is hidden while the figure lives and is the fallback for everything else.</summary>
    public sealed class BattleFigure3D : MonoBehaviour
    {
        public const string ResourceRoot = "BattleFigures/";
        public string ModelId;
        public RectTransform Tile; public GameObject Model; public Image HiddenStandee; public bool Enemy;
        public float Depth = 1f, Phase; public float ModelHeight = 1f, ModelWidth = 1f;
        private Vector2 _snap; private float _capH = float.MaxValue;      // _capH: bounded by row pitch and 1.5 x the ring width
        private float _capW = float.MaxValue, _ringWidth, _rowPitch;
        private static readonly bool[] FigureSizeLogged = new bool[3];
        private static readonly System.Collections.Generic.HashSet<string> FigureSizeIdsLogged = new System.Collections.Generic.HashSet<string>();
        private float _lunge = -1f, _flinch = -1f; private Vector2 _lungeDir;
        private float _attackFacing;
        private float _impactT = -1f;
        private int _hitStopFrames;
        private bool _nonHumanoid;
        private int _nonHumanoidKind;
        private string _creatureMotionType;
        private CreatureMotionProfiles.Entry _creatureProfile;
        public bool IsNonHumanoidMotion => _nonHumanoid;
        public bool IsProceduralCreature => _nonHumanoid && _anim == null;
        private float _deathT = -1f;
        private int _deathVariant;
        private float _proceduralT = -1f, _proceduralHitT = -1f, _proceduralDir;
        private bool _proceduralIdleLogged;
        private Renderer[] _renderers; private bool _emissionOn, _dissolveOn;
        private Image _premiumRing; private float _premiumIntro; private float _premiumAuraElapsed; private Vector3 _premiumBaseScale;
        private Renderer _castRing; private Color _castRingBaseColor; private Color _castRingGlowColor;
        private static readonly Stack<Image> PremiumRingPool = new Stack<Image>(4);
        private static readonly HashSet<string> PremiumIdsSeen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private Animator _anim; private BattleFigureEvents _relay; public string WeaponFigureId;
        private bool _holdNamedClip;
        private float _castTelegraphT = -1f;
        private bool _enemyPlacementLogged;
        private bool _figureFitLogged;
        private float _ringY;
        private bool _placementLogged;
        private Vector3 _gangStart, _gangTarget;
        private float _gangT = -1f;
        private bool _gangPinned; private float _gangHoldT, _gangBackT, _lastOffsetValue, _staleOffsetT;
        private const float GangHoldSeconds = 0.45f, GangBackSeconds = 0.4f;
        private bool _wasOffset;
        private Vector3 _restFrom;
        private float _restT = -1f;
        private float _appearT = -1f; private bool _appearStarted;      // P2671: a short drop-in when the figure first stands on its ring (never a fly-in from off the board)
        public const float AppearSeconds = 0.30f;
        /// <summary>0 at the first frame of a figure, 1 once it has settled on its ring: eased, 0.30 s.</summary>
        public static float AppearEase(float t01) { float u = Mathf.Clamp01(t01); return 1f - (1f - u) * (1f - u); }
        public float Appear01 { get; private set; } = 1f;
        private int _fitRow = -1, _fitColumn = -1;
        private bool _animLogged;
        private float _animLogAt;
        internal int _attacks;
        internal int _hits;
        internal int _deaths;

        /// <summary>CR-449: finds the skeletal figure's Animator (a prefab made from the Mixamo FBX has one), gives it the shared controller when it has none, and switches it OFF: every unit holds a static pose until it is the featured attacker or target (BS-92).
        /// A figure without an Animator (the static baked meshes) leaves everything here a no-op and keeps the code-driven Phase 1 motion.</summary>
        private void BindAnimator()
        {
            BattleFigureRoleConfig.LogClips(ModelId);
            _anim = Model != null && ReleaseFlags.BattleSkeletalEnabled ? Model.GetComponentInChildren<Animator>(true) : null;      // CR-524: the flag off = no Animator is ever used
            if (_anim == null) return;
            if (_anim.runtimeAnimatorController == null) _anim.runtimeAnimatorController = Resources.Load<RuntimeAnimatorController>(BattleFigureAnim.ControllerResource);
            if (_anim.runtimeAnimatorController == null) { _anim = null; return; }
            _anim.applyRootMotion = false; _anim.cullingMode = AnimatorCullingMode.AlwaysAnimate; _anim.updateMode = AnimatorUpdateMode.Normal;
            _relay = _anim.GetComponent<BattleFigureEvents>();
            if (_relay == null)
            {
                _relay = _anim.gameObject.AddComponent<BattleFigureEvents>();
                Debug.Log("[RIGGED] runtime-added BattleFigureEvents id=" + WeaponFigureId);
            }
            BattleFigureWeapon.Attach(WeaponFigureId, _anim);      // CR-451: the separate weapon mesh on the hand bone (no-op without data / prefab / hand bone)
            _anim.enabled = !MotionPolicy.ReduceMotion; _anim.Update(0f); _animLogAt = Time.unscaledTime + 1f;      // FR-422: valid rigs keep their Idle loop instead of holding the evaluated bind/T-pose
        }

        public bool HasSkeleton => _anim != null;
        public bool IsPremium => ModelId != null && ModelId.EndsWith(FigureModelId.PremiumSuffix, StringComparison.OrdinalIgnoreCase);
        public bool IsIdleLooping => _anim != null && _anim.enabled && _anim.GetCurrentAnimatorStateInfo(0).IsName(BattleFigureAnim.StateIdle);
        public BattleFigureEvents Relay => _relay;
        public bool HasAttackVariant(int clashIndex) => _anim != null && BattleFigureRoleConfig.PickAttack(ModelId, clashIndex) != null;
        /// <summary>P2687: why a figure is where it is (for the stuck-figure hunt): the gang-fight, lunge, rest and hit-stop state.</summary>
        public string DebugStateForTests()
        {
            StageOffset so = Tile != null ? Tile.GetComponent<StageOffset>() : null;
            return $"gangT={_gangT:F2} gangHold={_gangHoldT:F2} gangBack={_gangBackT:F2} pinned={_gangPinned} lunge={_lunge:F2} restT={_restT:F2} hitStop={_hitStopFrames} staleOff={_staleOffsetT:F2} tileLunge={(so != null ? so.Lunge : 0f):F1} tileKnock={(so != null ? so.Knock : 0f):F1} lastClashAge={Time.unscaledTime - LastClashStartTime:F1} tileActive={(Tile != null && Tile.gameObject.activeInHierarchy)} snap={_snap}";
        }

        /// <summary>P2687: the feet point of the ring this figure's tile is bound to (canvas px, y down), for the "figure stands on its ring centre" proof. False when the tile has no board slot.</summary>
        public bool TryRingFeet(out Vector2 feet)
        {
            feet = default;
            BattleFigurePlacement pl = Tile != null ? Tile.GetComponent<BattleFigurePlacement>() : null;
            if (pl == null) return false;
            BattleOvals.Oval ov = BoardMap.RingFor(pl.Enemy, (Lane)Mathf.Clamp(pl.Row, 0, 2), Mathf.Clamp(pl.Column, 0, 2));
            if (ov.W <= 0f) return false;
            feet = BattleOvals.FeetPoint(ov); return true;
        }

        public Vector2 FigureFootCanvas
        {
            get
            {
                Vector3 p = transform.position - BattleFigureStage.Origin;
                return new Vector2(p.x + 960f, 540f - p.y);
            }
        }

        /// <summary>BS-92: only the featured attacker and target run their Animator.</summary>
        public void SetFeatured(bool featured)
        {
            if (_anim == null) return;
            _anim.enabled = !MotionPolicy.ReduceMotion;
            if (_anim.enabled) { _anim.SetBool(BattleFigureAnim.ParamFeatured, featured); _anim.SetFloat(BattleFigureAnim.ParamSpeed, BattleFigureAnim.AnimatorSpeed(BattleSpeed.Multiplier)); }
        }

        public void BeginCombatIdle(int seed)
        {
            if (_anim == null || MotionPolicy.ReduceMotion) return;
            _anim.enabled = true;
            BattleFigureRoleConfig.ApplyStance(_anim, ModelId, "battleIdle", seed);
            _anim.speed = BattleFigureRoleConfig.IdleSpeed(ModelId, seed);
            _anim.CrossFadeInFixedTime(BattleFigureAnim.StateIdle, 0.12f, 0, BattleFigureRoleConfig.IdleOffset(ModelId, seed));
            AnimationClip clip = BattleFigureRoleConfig.PickStance(ModelId, "battleIdle", seed);
            Debug.Log("[STANCE] id=" + ModelId + " state=battleIdle clip=" + (clip != null ? clip.name : "fallback"));
        }

        public bool SetStance(string stance, int seed)
        {
            if (_anim == null || MotionPolicy.ReduceMotion) return false;
            _anim.enabled = true;
            AnimationClip selected = BattleFigureRoleConfig.PickStance(ModelId, stance, seed);
            _holdNamedClip = selected != null && BattleFigureRoleConfig.IsOneShotHoldClip(selected.name);
            _anim.speed = BattleFigureAnim.AnimatorSpeed(BattleSpeed.Multiplier);
            bool applied = BattleFigureRoleConfig.ApplyStance(_anim, ModelId, stance, seed);
            if (applied)
            {
                AnimationClip clip = BattleFigureRoleConfig.PickStance(ModelId, stance, seed);
                Debug.Log("[STANCE] id=" + ModelId + " state=" + stance + " clip=" + (clip != null ? clip.name : "fallback"));
            }
            return applied;
        }

        private void Fire(BattleFigureEvent ev)
        {
            if (_anim == null || !_anim.enabled) return;
            _anim.SetFloat(BattleFigureAnim.ParamSpeed, BattleFigureAnim.AnimatorSpeed(BattleSpeed.Multiplier));
            _anim.SetTrigger(BattleFigureAnim.TriggerFor(ev));
        }

        public void PlayAttack() { _attacks++; string gangClip = GangFightClipProfiles.ClipFor(ModelId, (_attacks & 1) == 0 ? "meleeB" : "meleeA"); if (!string.IsNullOrEmpty(gangClip) && !PlayNamedClip("attack", gangClip)) BattleFigureRoleConfig.ApplyAnimatorVariants(_anim, ModelId, _attacks); else if (string.IsNullOrEmpty(gangClip)) BattleFigureRoleConfig.ApplyAnimatorVariants(_anim, ModelId, _attacks); _lunge = 0f; _lungeDir = Enemy ? Vector2.left : Vector2.right; Fire(BattleFigureEvent.Attack); }
        public void BeginProceduralAttack(float direction)
        {
            if (!IsProceduralCreature) return;
            _proceduralDir = Mathf.Sign(direction == 0f ? (Enemy ? -1f : 1f) : direction);
            _proceduralT = 0f;
            Debug.Log("[CREATUREMOTION] id=" + ModelId + " phase=anticipation");
            Debug.Log("[CREATUREMOTION] id=" + ModelId + " phase=strike");
        }
        public void BeginProceduralHit()
        {
            if (!IsProceduralCreature) return;
            _proceduralHitT = 0f;
            Debug.Log("[CREATUREMOTION] id=" + ModelId + " phase=hit");
        }
        public void PlayAttackWindow(float startNorm, float speed)
        {
            PlayAttack();
            if (_anim == null || !_anim.enabled) return;
            _anim.speed = Mathf.Clamp(speed, 1f, 1.6f);
            _anim.CrossFadeInFixedTime(BattleFigureAnim.StateAttack, 0.12f, 0, Mathf.Clamp01(startNorm));
        }
        public bool PlayNamedClip(string slot, string clipName)
        {
            _holdNamedClip = BattleFigureRoleConfig.IsOneShotHoldClip(clipName);
            if (_anim != null) _anim.speed = BattleFigureAnim.AnimatorSpeed(BattleSpeed.Multiplier);
            return BattleFigureRoleConfig.ApplyNamedClip(_anim, slot, clipName);
        }
        public void BeginCastTelegraph(float seconds)
        {
            _castTelegraphT = Mathf.Max(0.05f, seconds);
            Debug.Log("[CASTTELEGRAPH] id=" + ModelId + " team=" + (Enemy ? "enemy" : "player") + " seconds=" + _castTelegraphT.ToString("0.00"));
        }
        public void SetCastRingGlow(Color school)
        {
            _castRingGlowColor = school;
            if (_castRing != null) _castRing.material.color = new Color(school.r, school.g, school.b, 0.95f);
        }
        public bool PlayEntrance(string clipName) => PlayNamedClip("entrance", clipName) || PlayNamedClip("idle", clipName);
        public void PlayHit() { _hits++; string gangClip = GangFightClipProfiles.ClipFor(ModelId, "hitReact"); if (!string.IsNullOrEmpty(gangClip) && !PlayNamedClip("hit", gangClip)) BattleFigureRoleConfig.ApplyAnimatorVariants(_anim, ModelId, _hits); else if (string.IsNullOrEmpty(gangClip)) BattleFigureRoleConfig.ApplyAnimatorVariants(_anim, ModelId, _hits); _hitStopFrames = 2; _flinch = 0f; _impactT = 0f; BeginProceduralHit(); Fire(BattleFigureEvent.Hit); }
        public void PlayDie()
        {
            if (_deathT >= 0f) return;
            _deaths++; _deathT = 0f;
            _deathVariant = Mathf.Abs((ModelId ?? string.Empty).GetHashCode()) % 3;
            Debug.Log("[DEATHSTYLE] id=" + ModelId + " style=" + (_deathVariant == 0 ? "topple" : _deathVariant == 1 ? "dissolve" : "sink"));
            if (IsProceduralCreature) Debug.Log("[CREATUREMOTION] id=" + ModelId + " phase=death");
            string gangClip = GangFightClipProfiles.ClipFor(ModelId, "die");
            if (!string.IsNullOrEmpty(gangClip)) PlayNamedClip("death", gangClip);
            Fire(BattleFigureEvent.Die);
        }

        public void PlayVictory(int clashIndex)
        {
            if (_anim == null || !_anim.enabled || MotionPolicy.ReduceMotion) return;
            string gangClip = GangFightClipProfiles.ClipFor(ModelId, "victory");
            if (string.IsNullOrEmpty(gangClip) || !PlayNamedClip("victory", gangClip)) BattleFigureRoleConfig.ApplyVictoryVariant(_anim, ModelId, clashIndex);
            _anim.CrossFadeInFixedTime(BattleFigureAnim.StateIdle, 0.12f, 0, 0f);
        }

        // the one-line call sites for the combat code (applied in GameBootstrap after the CR-445 hold is lifted: strike start, HitRoutine start, the death branch). Each is a no-op for a unit with no live skeletal figure.
        public static void OnAttack(RectTransform tile) { BattleFigure3D f = For(tile); if (f == null) return; f.SetFeatured(true); f.PlayAttack(); }
        public static void OnAttackWindow(RectTransform tile, float startNorm, float speed) { BattleFigure3D f = For(tile); if (f == null) return; f.SetFeatured(true); f.PlayAttackWindow(startNorm, speed); }
        public static void SetFacing(RectTransform tile, float direction) { BattleFigure3D f = For(tile); if (f != null) f.SetAttackFacing(direction); }
        public static void ClearFacing(RectTransform tile) { BattleFigure3D f = For(tile); if (f != null) f.ClearAttackFacing(); }
        public static void OnHit(RectTransform tile) { BattleFigure3D f = For(tile); if (f == null) return; f.SetFeatured(true); f.PlayHit(); }
        public static void OnDie(RectTransform tile) { BattleFigure3D f = For(tile); if (f == null) return; f.SetFeatured(true); f.PlayDie(); }
        public static void OnOutcome(bool playerWon, int clashIndex)
        {
            if (BattleFigureStage.Instance != null) BattleFigureStage.Instance.PlayOutcome(playerWon, clashIndex);
        }
        public static void BeginCombat()
        {
            BattleSpikeLogger.BeginBattle();
            for (int i = 0; i < FigureSizeLogged.Length; i++) FigureSizeLogged[i] = false;
            FigureSizeIdsLogged.Clear();
            PremiumIdsSeen.Clear();
            BattleFigureRoleConfig.BeginBattle();
            if (BattleFigureStage.Instance != null) { BattleFigureStage.Instance.ResetCombatAnimationCounts(); BattleFigureStage.Instance.BeginCombatIdle(); BattleFigureStage.Instance.LogCombatIdle(); }
            if (PremiumPresenceConfig.Current.enabled && DeviceTiers.Current != DeviceTier.Low && BattleFigureStage.Instance != null)
            {
                foreach (BattleFigure3D figure in BattleFigureStage.Instance.GetComponentsInChildren<BattleFigure3D>(true))
                    if (figure != null && figure.IsPremium) PremiumIdsSeen.Add(figure.ModelId);
                Debug.Log("[PREMIUM] ids=" + PremiumIdsSeen.Count);
            }
        }

        /// <summary>P2687: when the latest clash presentation began (unscaled seconds); a figure still out at the gang-fight contact point 3.5 s later is sent home.</summary>
        public static float LastClashStartTime = -100f;

        public static void BeginClash(int clashIndex)
        {
            LastClashStartTime = Time.unscaledTime;
            BattleFigureRoleConfig.BeginClash(clashIndex);
            // Spotlight mode owns the lane presentation. The gang-fight run-out is a separate
            // presentation and would move every figure to the centre before the lane scheduler.
            if (BattleFigureStage.Instance != null && !(BattleSpotlightConfig.Current.enabled && !MotionPolicy.ReduceMotion)) BattleFigureStage.Instance.BeginGangFight(clashIndex);
        }

        public static void EndCombat()
        {
            if (BattleFigureStage.Instance != null) BattleFigureStage.Instance.LogCombatAnimationCounts();
            BattleSpikeLogger.EndBattle();
        }
        private static readonly System.Collections.Generic.Dictionary<RectTransform, BattleFigure3D> ByTile = new System.Collections.Generic.Dictionary<RectTransform, BattleFigure3D>();

        /// <summary>The live figure standing over this unit tile, or null (the unit keeps its 2D standee).</summary>
        public static BattleFigure3D For(RectTransform tile) { if (tile == null) return null; ByTile.TryGetValue(tile, out BattleFigure3D f); return f != null ? f : null; }

        /// <summary>CR-448: the hit flash as an emission colour on the figure's own materials (no overlay, so the 3D figure flashes by its own shape). Needs a material with an emission input (Standard-class); the first call makes the material instances.</summary>
        public void SetFlash(float amount, Color colour)
        {
            if (Model == null) return;
            if (_renderers == null) _renderers = Model.GetComponentsInChildren<Renderer>(true);
            if (!_emissionOn && amount <= 0f) return;
            if (!_emissionOn) { foreach (Renderer r in _renderers) foreach (Material m in r.materials) m.EnableKeyword("_EMISSION"); _emissionOn = true; }
            Color e = BattleMotion.EmissionColour(amount, colour);
            foreach (Renderer r in _renderers) foreach (Material m in r.sharedMaterials) if (m != null && m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", e);
        }

        /// <summary>CR-526: the death dissolve on the figure's own materials (the PilotBuilding shader's _Dissolve, 0 = whole, 1 = gone; the edge glows in <paramref name="edge"/>). A material without the property is left alone, so a figure on another shader simply does not dissolve. Returns true when at least one material took it.</summary>
        public bool SetDissolve(float amount, Color edge)
        {
            if (Model == null) return false;
            if (_renderers == null) _renderers = Model.GetComponentsInChildren<Renderer>(true);
            if (!_dissolveOn)
            {
                if (amount <= 0f) return false;
                if (Application.isPlaying) foreach (Renderer r in _renderers) { Material[] instances = r.materials; }      // reading .materials makes this figure's own instances, so the shared asset is never changed
                _dissolveOn = true;
            }
            bool any = false;
            foreach (Renderer r in _renderers) foreach (Material m in r.sharedMaterials) if (m != null && m.HasProperty("_Dissolve")) { m.SetFloat("_Dissolve", Mathf.Clamp01(amount)); m.SetColor("_DissolveColor", edge); any = true; }
            return any;
        }

        /// <summary>CR-481b: the baked card figures (Resources/Baked3D/Figures, from Baked3DBuilder) first, then the earlier BattleFigures folder (the skeletal pilot).</summary>
        public const string BakedRoot = "Baked3D/Figures/";
        public static GameObject LoadPrefab(string modelId)
        {
            if (string.IsNullOrEmpty(modelId)) return null;
            BattleSpikeLogger.Mark("figure prefab Resources.Load");
            return Resources.Load<GameObject>(FirstRoot + modelId) ?? Resources.Load<GameObject>(SecondRoot + modelId);
        }

        /// <summary>CR-524: with battle_skeletal ON a rigged figure (Resources/BattleFigures/&lt;id&gt;) is preferred over the static baked mesh of the same card; a card with no rig falls through to the baked mesh, exactly as before. With the flag OFF the order is the earlier one (baked first).</summary>
        public static string FirstRoot => ReleaseFlags.BattleSkeletalEnabled ? ResourceRoot : BakedRoot;
        public static string SecondRoot => ReleaseFlags.BattleSkeletalEnabled ? BakedRoot : ResourceRoot;

        public static bool ModelExists(string modelId) => LoadPrefab(modelId) != null;

        /// <summary>The fallback chain: flag off, tier cap, no model = null (the caller keeps the 2D standee and nothing else changes).</summary>
        public static BattleFigure3D TryAttach(RectTransform tile, string cardId, int evolutionStep, bool enemy, Image standeeImage, float depth, int row, Transform viewParent)
        {
            if (tile == null || !tile.gameObject.activeInHierarchy || !ReleaseFlags.Battle3dFiguresEnabled) return null;
            BattleFigurePlacement placement = tile.GetComponent<BattleFigurePlacement>();
            if (placement != null && (placement.Column < 0 || placement.Column > 2)) return null;
            BattleFigureStage existing = BattleFigureStage.Instance;
            int live = existing != null ? existing.LiveCount : 0;
            if (!BattleFigurePolicy.LiveAllowed(BattleFigurePolicy.FigureTierNow, row, live)) return null;
            // CR-491: the prefab is loaded ASYNCHRONOUSLY; until it is ready (or when the card has none) this returns null and the unit keeps its 2D standee, so the first placement has no frame hitch. The same path serves player and enemy units.
            string id = FigureModelId.Resolve(cardId, evolutionStep, FigurePrefabCache.IsReady);
            if (id == null) { FigurePrefabCache.Request(cardId); return null; }
            if (!FigurePrefabCache.TryGet(id, out GameObject prefab)) return null;
            BattleFigureStage stage = BattleFigureStage.Ensure(viewParent);
            var holder = new GameObject("Figure_" + id); holder.transform.SetParent(stage.transform, false);
            GameObject model = BattleFigurePool.Take(id, prefab, holder.transform);      // CR-491: reused across clashes; null once 18 are live (the unit keeps its 2D standee)
            if (model == null) { TransientUiDestroy.Now(holder); return null; }
            var f = holder.AddComponent<BattleFigure3D>();
            f.Model = model; f.ModelId = id; f.Enemy = enemy;
            f._nonHumanoidKind = NonHumanoidKind(cardId);
            f._creatureMotionType = CreatureMotionProfiles.TypeFor(cardId);
            f._creatureProfile = CreatureMotionProfiles.For(cardId);
            f._nonHumanoid = f._nonHumanoidKind != 0 || !string.Equals(f._creatureMotionType, "none", StringComparison.OrdinalIgnoreCase);
            if (f._nonHumanoid) Debug.Log("[CREATUREMOTION] id=" + cardId + " type=" + f._creatureMotionType + " shader=" + CreatureMotionProfiles.ShaderLabel);
            f.WeaponFigureId = id;
            f.TuneBattleExposure();
            f.ApplyTeamRim();
            f.BindAnimator();
            SetLayerDeep(holder, BattleFigureStage.FigureLayer);
            f.Tile = tile; f.Depth = depth; f.HiddenStandee = standeeImage; f.Phase = (id.GetHashCode() & 0xFF) / 40f;
            f.ModelHeight = Mathf.Max(0.0001f, HeightOf(f.Model)); f.ModelWidth = Mathf.Max(0.0001f, WidthOf(f.Model));
            f.BuildContactShadow(holder.transform);
            f.BuildPremiumPresence(tile);
            f._attackFacing = enemy ? 270f : 90f;
            f.Model.transform.rotation = Quaternion.Euler(0f, f._attackFacing + FigureFacing.ExtraYaw(cardId), 0f);      // player faces right, enemy faces left; models arrive upright
            f.BuildTeamDisc(tile);
            f.BuildTeamMarker(holder.transform);
            if (standeeImage != null) standeeImage.enabled = false;
            stage.Register(f); ByTile[tile] = f;
            f.Sync();
            stage.LogMotionSummaryOnce();
            return f;
        }

        private void TuneBattleExposure()
        {
            if (Model == null) return;
            if (_renderers == null) _renderers = Model.GetComponentsInChildren<Renderer>(true);
            foreach (Renderer renderer in _renderers)
            {
                Material[] materials = renderer.materials;
                foreach (Material material in materials)
                {
                    if (material == null) continue;
                    // FR-1659: both teams use the same prefab/shader path, but the shared
                    // battle light overexposes the enemy-side material in the board camera.
                    // Apply the same conservative exposure reduction to both sides, with a
                    // slightly stronger enemy correction; this is an instance material, not the
                    // source prefab asset.
                    float tone = Enemy ? 0.92f : 1f;      // P2687/P2691: was 0.68 / 0.82 - every figure was multiplied 18-32% darker the moment it was deployed ("shaded when deployed"); now at most a 8% trim on the enemy side
                    if (material.HasProperty("_Color"))
                    {
                        Color c = material.color;
                        material.color = new Color(c.r * tone, c.g * tone, c.b * tone, c.a);
                    }
                    if (material.HasProperty("_BaseColor"))
                    {
                        Color c = material.GetColor("_BaseColor");
                        material.SetColor("_BaseColor", new Color(c.r * tone, c.g * tone, c.b * tone, c.a));
                    }
                    if (material.HasProperty("_EmissionColor")) material.SetColor("_EmissionColor", Color.black);
                    if (material.HasProperty("_Exposure")) material.SetFloat("_Exposure", 0f);
                }
            }
        }

        private void ApplyTeamRim()
        {
            if (_renderers == null) _renderers = Model != null ? Model.GetComponentsInChildren<Renderer>(true) : new Renderer[0];
            Color rim = Enemy ? new Color(0.95f, 0.18f, 0.16f, 1f) : new Color(0.18f, 0.48f, 1f, 1f);
            foreach (Renderer renderer in _renderers)
            foreach (Material material in renderer.materials)
                if (material != null && material.HasProperty("_EmissionColor"))
                {
                    material.EnableKeyword("_EMISSION");
                    material.SetColor("_EmissionColor", rim * 0.12f);
                }
        }

        private static Material _shadowMat;
        /// <summary>CR-491: a soft dark ellipse on the ground under the figure's feet (no slab, no plinth): a flat quad behind the model with a generated round falloff.</summary>
        private void BuildContactShadow(Transform holder)
        {
            if (_shadowMat == null)
            {
                const int s = 32; var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                float c = (s - 1) * 0.5f;
                for (int y = 0; y < s; y++) for (int x = 0; x < s; x++) { float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c; tex.SetPixel(x, y, new Color(0f, 0f, 0f, Mathf.Clamp01(1f - Mathf.SmoothStep(0.2f, 1f, d)) * 0.45f)); }
                tex.Apply();
                _shadowMat = new Material(Shader.Find("Sprites/Default") ?? Shader.Find("Standard")) { mainTexture = tex, color = new Color(0f, 0f, 0f, 0.35f) };
            }
            GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad); q.name = "ContactShadow";
            TransientUiDestroy.Now(q.GetComponent<Collider>());
            q.transform.SetParent(holder, false);
            q.transform.localScale = new Vector3(ModelHeight * 0.60f, ModelHeight * 0.18f, 1f);
            q.transform.localPosition = new Vector3(0f, ModelHeight * 0.015f, ModelHeight * 0.2f);      // behind the model (the camera looks along +z)
            Renderer r = q.GetComponent<Renderer>(); r.sharedMaterial = _shadowMat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            q.layer = BattleFigureStage.FigureLayer;
            GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Quad); ring.name = "RingDarkening"; TransientUiDestroy.Now(ring.GetComponent<Collider>());
            ring.transform.SetParent(holder, false); ring.transform.localScale = new Vector3(ModelHeight * 0.84f, ModelHeight * 0.23f, 1f); ring.transform.localPosition = new Vector3(0f, ModelHeight * 0.012f, ModelHeight * 0.18f);
            Renderer rr = ring.GetComponent<Renderer>(); rr.sharedMaterial = _shadowMat; rr.material.color = Enemy ? new Color(0.85f, 0.12f, 0.12f, 0.42f) : new Color(0.10f, 0.34f, 0.95f, 0.42f); _castRing = rr; _castRingBaseColor = rr.material.color; rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; rr.receiveShadows = false; ring.layer = BattleFigureStage.FigureLayer;
            Debug.Log("[SHADOW] id=" + ModelId + " screen=Battle");
        }

        private void BuildTeamDisc(RectTransform tile)
        {
            if (tile == null) return;
            GameObject go = new GameObject("TeamDisc", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(tile, false);
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0.5f); rt.anchoredPosition = new Vector2(0f, 20f); rt.sizeDelta = new Vector2(150f, 54f);
            Image image = go.GetComponent<Image>(); image.sprite = CombatFx.Glow(); image.raycastTarget = false;
            image.color = Enemy ? new Color(0.90f, 0.12f, 0.12f, 0.72f) : new Color(0.12f, 0.40f, 1f, 0.72f);
            go.transform.SetAsFirstSibling();
        }

        private static Texture2D _markerTex;
        private void BuildTeamMarker(Transform holder)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Quad); go.name = "TeamMarker";
            TransientUiDestroy.Now(go.GetComponent<Collider>()); go.transform.SetParent(holder, false);
            go.transform.localPosition = new Vector3(0f, ModelHeight * 1.08f, 0.12f);
            go.transform.localScale = new Vector3(ModelHeight * 0.16f, ModelHeight * 0.11f, 1f);
            Material mat = new Material(Shader.Find("Sprites/Default") ?? Shader.Find("Unlit/Color"));
            if (_markerTex == null)
            {      // P2687: the marker was a plain solid rectangle (the "red rectangles above their heads"): a soft downward-pointing chevron instead
                const int s = 32; _markerTex = new Texture2D(s, s, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                for (int y = 0; y < s; y++) for (int x = 0; x < s; x++) { float half = (s * 0.5f) * (y / (float)s); float dx = Mathf.Abs(x + 0.5f - s * 0.5f); float a = Mathf.Clamp01((half - dx) / 2.5f); _markerTex.SetPixel(x, y, new Color(1f, 1f, 1f, a)); }
                _markerTex.Apply();
            }
            mat.mainTexture = _markerTex;
            mat.color = Enemy ? new Color(0.95f, 0.12f, 0.12f, 0.95f) : new Color(0.12f, 0.42f, 1f, 0.95f);
            go.GetComponent<Renderer>().sharedMaterial = mat; go.layer = BattleFigureStage.FigureLayer;
        }

        internal void BeginGangFight(Vector3 target)
        {
            _gangStart = transform.position; _gangTarget = target; _gangT = 0f; _gangPinned = false; _gangHoldT = 0f; _gangBackT = 0f;
            string gangClip = GangFightClipProfiles.ClipFor(ModelId, "runOut");
            if (!string.IsNullOrEmpty(gangClip)) PlayNamedClip("runOut", gangClip);
        }

        internal void PinGangFight() { _gangPinned = true; _gangT = 1f; }

        /// <summary>CR-491: hands the model back to the pool (once).</summary>
        public void ReleaseModel()
        {
            if (Model == null) return;
            ReleasePremiumPresence();
            GameObject m = Model; Model = null; _renderers = null; _anim = null; _relay = null;
            BattleFigurePool.Give(ModelId, m);
        }

        internal void ReleasePremiumPresenceForStage() { ReleasePremiumPresence(); }

        public void PlayLunge(Vector2 towardPx) { _lungeDir = towardPx; _lunge = 0f; }
        public void SetAttackFacing(float direction) { _attackFacing = direction < 0f ? 180f : 0f; }
        public void ClearAttackFacing() { _attackFacing = 0f; }
        public void PlayFlinch() { _flinch = 0f; }

        private void LateUpdate()
        {
            if (Tile == null || !Tile.gameObject.activeInHierarchy) { ReleaseModel(); Destroy(gameObject); return; }
            if (_deathT >= 0f && _deathT >= (_creatureProfile != null ? Mathf.Max(0.8f, _creatureProfile.deathSeconds) : 0.6f)) { if (HiddenStandee != null) HiddenStandee.enabled = false; ReleaseModel(); gameObject.SetActive(false); return; }
            if (_holdNamedClip && _anim != null && _anim.enabled && _anim.GetCurrentAnimatorStateInfo(0).normalizedTime >= 0.98f) _anim.speed = 0f;
            Sync();
        }

        private void OnDestroy()
        {
            ReleaseModel();      // CR-491: the instance goes back to the pool, it is not destroyed with the holder
            var gone = new System.Collections.Generic.List<RectTransform>(); foreach (var kv in ByTile) if (kv.Value == this || kv.Key == null) gone.Add(kv.Key); foreach (RectTransform g in gone) ByTile.Remove(g);
            if (BattleFigureStage.Instance != null) BattleFigureStage.Instance.Unregister(this);
            if (HiddenStandee != null) HiddenStandee.enabled = true;      // the tile outlived the figure: the sprite comes back
        }

        public void Sync()
        {
            if (Tile == null || Model == null) return;
            var c = new Vector3[4]; Tile.GetWorldCorners(c);
            float k = 1920f / Mathf.Max(1f, Screen.width);
            float x = (c[0].x + c[2].x) * 0.5f * k - 960f, y = c[0].y * k - 540f;      // bottom centre of the tile, canvas pixels from the screen centre
            // CR-536: the feet stand ON the ring centre (plus the plate's own feet drop): the tile's bottom lies a fixed share of its height below the ring centre
            float tileH = (c[1].y - c[0].y) * k;
            y += tileH * BattleArenaV3Layout.TileBottomBelowCentre - BattlePlateSlots.Current.FeetDrop * BattlePlateSlots.Current.Rings[2].y * Depth;
            // FR: the feet stand ON the ring centre (x = ring.X, y = ring.Y + ring.H * FeetDrop). A double-slot unit's tile stands midway between two rings; the offset to its first ring is taken while the tile is at rest (a lunge or knock moves the tile and keeps the last offset).
            StageOffset so = Tile.GetComponent<StageOffset>();
            bool hasOffset = so != null && Mathf.Abs(so.Lunge) + Mathf.Abs(so.Knock) >= 0.01f;
            {      // P2687: a lunge/knock offset that has not changed for over a second is a stale one (the tile was left displaced after its clash): the figure was left standing ~100 px off its ring for whole clashes. Treat it as zero so the figure walks back onto the ring centre.
                float off = so != null ? so.Lunge + so.Knock : 0f;
                if (hasOffset && Mathf.Abs(off - _lastOffsetValue) < 0.01f) _staleOffsetT += Time.unscaledDeltaTime; else _staleOffsetT = 0f;
                _lastOffsetValue = off;
                if (hasOffset && _staleOffsetT > 1f) hasOffset = false;
            }
            if (!hasOffset && _wasOffset && !MotionPolicy.ReduceMotion) { _restFrom = transform.position; _restT = 0f; }
            _wasOffset = hasOffset;
            if (!hasOffset)
            {
                _snap = Vector2.zero;
                Vector2 feetCanvas = new Vector2(x + 960f, 540f - y);
                bool enemySlot = Enemy && Tile.parent != null && Tile.parent.name.StartsWith("EnemyUnits_");
                int row = Depth >= 0.97f ? 0 : Depth >= 0.9f ? 1 : 2;
                BattleFigurePlacement placement = Tile.GetComponent<BattleFigurePlacement>();
                int column = enemySlot ? Mathf.Clamp(placement != null ? placement.Column : Tile.GetSiblingIndex(), 0, 2) : -1;
                if (placement != null) row = Mathf.Clamp(placement.Row, 0, 2);
                BattleOvals.Oval ov = default;
                bool found;
                if (placement != null)
                {
                    column = Mathf.Clamp(placement.Column, 0, 2);
                    ov = BoardMap.RingFor(placement.Enemy, (Lane)row, column);
                    found = ov.W > 0f;
                }
                else found = BattleOvals.TryNearest(Enemy, feetCanvas, out ov) || BattleOvals.TryNearestRing(Enemy, feetCanvas, out ov);
                if (found)
                {
                    Vector2 target = BattleOvals.FeetPoint(ov);
                    if (placement != null && !_placementLogged)
                    {
                        Debug.Log((placement.Enemy ? "[BATTLEENEMY]" : "[BATTLEPLAYER]") + " slot=" + placement.Row + ":" + placement.Column + " column=" + placement.Column + " ringCentre=" + target + " feet=" + target);
                        _placementLogged = true;
                    }
                    // Place the tile's bottom centre directly on the CR-owned ring feet point.
                    // Do not accumulate the tile-height/depth approximation above: that offset
                    // is only a pre-pin estimate and put figures below the painted rings when
                    // the tile and plate used different scaled heights.
                    x = target.x - 960f;
                    y = 540f - target.y;
                    _snap = Vector2.zero;
                    _capH = BattleOvals.MaxFigureHeight(ov, Enemy);
                    _capW = BattleOvals.MaxFigureWidth(ov, Enemy);
                    _ringWidth = ov.W;
                    _rowPitch = BattleOvals.RowPitch(Enemy, ov);
                    for (int candidateRow = 0; candidateRow < 3; candidateRow++)
                        for (int candidateColumn = 0; candidateColumn < 3; candidateColumn++)
                        {
                            BattleOvals.Oval candidate = Enemy
                                ? BoardMap.RingFor(true, (Lane)(placement != null ? placement.Row : 0), candidateColumn)
                                : BattleOvals.Get(false, candidateRow, candidateColumn);
                            if (Mathf.Abs(candidate.X - ov.X) < 0.5f && Mathf.Abs(candidate.Y - ov.Y) < 0.5f)
                            { _fitRow = candidateRow; _fitColumn = candidateColumn; }
                        }
                    _ringY = BattleOvals.FeetPoint(ov).y;
                }
            }
            x += _snap.x; y += _snap.y;
            float dt = Time.unscaledDeltaTime, t = Time.unscaledTime; BattleFigurePolicy.Idle(t, Phase, out float rise, out float sway); if (_anim != null) rise = 0f;      // P2364: a rigged figure has its skeletal idle clip: no procedural breath on top
            if (_castTelegraphT >= 0f)
            {
                _castTelegraphT -= dt;
                if (_castRing != null)
                {
                    float pulse = MotionPolicy.ReduceMotion ? 1f : 0.82f + 0.18f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 18f));
                    Color glow = _castRingGlowColor; glow.a = 0.95f * pulse; _castRing.material.color = glow;
                }
                if (_castTelegraphT < 0f && _castRing != null) _castRing.material.color = _castRingBaseColor;
            }
            float swayX = MotionPolicy.ReduceMotion ? 0f : BattleFigurePolicy.IdleSwayX(t, Phase);
            if (_hitStopFrames > 0 && !MotionPolicy.ReduceMotion) { _hitStopFrames--; return; }
            float attack01 = 0f, attackLean = 0f, attackY = 1f, attackX = 1f;
            if (!MotionPolicy.ReduceMotion && _lunge >= 0f)
            {
                _lunge += dt;
                if (_lunge < 0.12f) { float u = _lunge / 0.12f; attackLean = -8f * u; attackY = 1f - 0.04f * u; }
                else if (_lunge < 0.20f) { float u = (_lunge - 0.12f) / 0.08f; attack01 = Mathf.SmoothStep(0f, 1f, u); attackLean = -8f + 8f * u; attackY = 0.96f + 0.06f * u; attackX = 1.06f; }
                else if (_lunge < 0.35f) { float u = (_lunge - 0.20f) / 0.15f; attack01 = 1f - Mathf.SmoothStep(0f, 1f, u); attackX = 1.06f - 0.06f * u; attackY = 1.02f - 0.02f * u; }
                else _lunge = -1f;
            }
            float lunge = attack01 * 28f; Vector2 lx = _lungeDir.sqrMagnitude > 0f ? _lungeDir.normalized * lunge : Vector2.zero;
            float flinch = 0f;
            if (!MotionPolicy.ReduceMotion && _flinch >= 0f) { _flinch += dt; flinch = Mathf.Clamp01(_flinch / 0.12f); if (_flinch >= 0.12f) _flinch = -1f; }
            float death01 = _deathT >= 0f ? Mathf.Clamp01(_deathT / (_creatureProfile != null ? Mathf.Max(0.8f, _creatureProfile.deathSeconds) : 0.6f)) : 0f;
            if (_deathT >= 0f) _deathT += dt;
            float deathDrop = _deathVariant == 2 ? 24f : 16f;
            float proceduralX = 0f, proceduralY = 0f, proceduralScale = 1f, proceduralTilt = 0f;
            if (IsProceduralCreature)
            {
                if (!_proceduralIdleLogged) { _proceduralIdleLogged = true; Debug.Log("[CREATUREMOTION] id=" + ModelId + " phase=idle"); }
                if (_proceduralT >= 0f)
                {
                    _proceduralT += dt;
                    float attackSeconds = (_attacks & 1) == 0 ? (_creatureProfile != null ? _creatureProfile.attackBSeconds : 0.6f) : (_creatureProfile != null ? _creatureProfile.attackASeconds : 0.6f);
                    float u = Mathf.Clamp01(_proceduralT / Mathf.Max(0.1f, attackSeconds));
                    float wave = u < 0.5f ? u / 0.5f : 1f - (u - 0.5f) / 0.5f;
                    proceduralX = _proceduralDir * (u < 0.25f ? -18f * (u / 0.25f) : u < 0.5f ? Mathf.Lerp(-18f, 30f, (u - 0.25f) / 0.25f) : Mathf.Lerp(30f, 0f, (u - 0.5f) / 0.5f));
                    float bob = (_creatureProfile != null ? _creatureProfile.bobCm * 100f : 4f);
                    float tilt = _creatureProfile != null ? _creatureProfile.tiltDegrees : 4f;
                    proceduralY = _creatureMotionType == "griffin" || _creatureMotionType == "harpy" ? bob * 5f * wave
                        : _creatureMotionType == "dragon" || _creatureMotionType == "phoenix" ? 12f * wave
                        : _creatureMotionType == "serpent" ? 10f * wave
                        : _creatureMotionType == "centaur" ? 8f * wave : bob * wave;
                    proceduralScale = u < 0.25f ? Mathf.Lerp(1f, 0.96f, u / 0.25f) : Mathf.Lerp(0.96f, 1.04f, Mathf.Clamp01((u - 0.25f) / 0.75f));
                    proceduralTilt = _creatureMotionType == "serpent" ? 8f * wave
                        : _creatureMotionType == "centaur" ? 10f * wave
                        : _creatureMotionType == "griffin" || _creatureMotionType == "harpy" ? 7f * wave : tilt * wave;
                    if (_proceduralT >= Mathf.Max(0.1f, attackSeconds)) _proceduralT = -1f;
                }
                if (_proceduralHitT >= 0f)
                {
                    _proceduralHitT += dt;
                    float hitSeconds = _creatureProfile != null ? _creatureProfile.hitSeconds : 0.3f;
                    float hit = Mathf.Clamp01(_proceduralHitT / Mathf.Max(0.1f, hitSeconds));
                    float recoil = (_creatureProfile != null ? _creatureProfile.recoilCm * 100f : 10f) * Mathf.Sin(hit * Mathf.PI);
                    proceduralX -= recoil * (_proceduralDir == 0f ? (Enemy ? -1f : 1f) : _proceduralDir);
                    proceduralScale *= 1f - 0.05f * Mathf.Sin(hit * Mathf.PI);
                    proceduralTilt += (_creatureProfile != null ? _creatureProfile.tiltDegrees : 6f) * Mathf.Sin(hit * Mathf.PI) * (_proceduralDir == 0f ? 1f : -_proceduralDir);
                    if (_proceduralHitT >= Mathf.Max(0.1f, hitSeconds)) _proceduralHitT = -1f;
                }
            }
            float rowDepth = _fitRow < 0 ? 0f : -_fitRow * 0.5f;
            if (!_appearStarted) { _appearStarted = true; _appearT = MotionPolicy.ReduceMotion ? -1f : 0f; }
            if (_appearT >= 0f) { _appearT += dt; if (_appearT >= AppearSeconds) _appearT = -1f; }
            Appear01 = _appearT < 0f ? 1f : AppearEase(_appearT / AppearSeconds);
            float appearDrop = (1f - Appear01) * 34f;      // starts 34 canvas px above its ring and settles onto the ring centre
            Vector3 desiredPosition = BattleFigureStage.Origin + new Vector3(x + lx.x + proceduralX - (Enemy ? -1f : 1f) * flinch * 14f, y + rise + lx.y + proceduralY - deathDrop * death01 + appearDrop, rowDepth);
            if (_restT >= 0f && !MotionPolicy.ReduceMotion)
            {
                _restT += dt;
                transform.position = Vector3.Lerp(_restFrom, desiredPosition, Mathf.Clamp01(_restT / 0.18f));
                if (_restT >= 0.18f) _restT = -1f;
            }
            else transform.position = desiredPosition;
            if (_gangT >= 0f && !_gangPinned && Time.unscaledTime - LastClashStartTime > 3.5f / Mathf.Max(0.5f, Time.timeScale)) _gangT = -1f;      // P2687: safety net - the clash is long over: end the run-out
            if (_gangT >= 0f && !_gangPinned)
            {
                float runOut = _creatureProfile != null ? _creatureProfile.runOutSeconds : 0.45f; _gangT = Mathf.Min(1f, _gangT + Time.unscaledDeltaTime / Mathf.Max(0.1f, runOut));
                if (_gangT < 1f) transform.position = Vector3.Lerp(_gangStart, _gangTarget, Mathf.SmoothStep(0f, 1f, _gangT));
                else
                {      // P2687: the clash is over: hold the contact point briefly, then walk BACK onto the ring centre and stop overriding the position (the figure used to stay out at the contact point for several clashes at 1920)
                    _gangHoldT += Time.unscaledDeltaTime;
                    if (_gangHoldT < GangHoldSeconds) transform.position = _gangTarget;
                    else
                    {
                        _gangBackT = Mathf.Min(1f, _gangBackT + Time.unscaledDeltaTime / GangBackSeconds);
                        transform.position = Vector3.Lerp(_gangTarget, desiredPosition, Mathf.SmoothStep(0f, 1f, _gangBackT));
                        if (_gangBackT >= 1f) _gangT = -1f;
                    }
                }
            }
            float laneScale = Depth >= 0.97f ? 1f : Depth >= 0.9f ? 0.94f : 0.88f;
            float targetHeight = (_ringWidth > 0f ? _ringWidth : 205f) * 1.4f * laneScale * FigureHeightFactor(ModelId);
            float height = Mathf.Min(targetHeight, _capH);      // FR-407: the cap is ring-width based, not a legacy 150 px fallback
            float widthAtHeight = ModelWidth / Mathf.Max(0.0001f, ModelHeight) * height;
            float widthScale = widthAtHeight > _capW ? _capW / widthAtHeight : 1f;
            int sizeRow = Depth >= 0.97f ? 0 : Depth >= 0.9f ? 1 : 2;
            if (!FigureSizeLogged[sizeRow])
            {
                FigureSizeLogged[sizeRow] = true;
                Debug.Log($"[FIGSIZE] row={sizeRow} rowPitch={_rowPitch:0} cap={_capH:0} target={targetHeight:0} capSource=ringWidth/rowPitch/HUD final={height:0} ringW={_ringWidth:0} ratio={(height / Mathf.Max(1f, _ringWidth)):0.00} widthCap={_capW:0} widthScale={widthScale:0.00}");
            }
            if (!string.IsNullOrEmpty(ModelId) && FigureSizeIdsLogged.Add(ModelId))
                Debug.Log($"[FIGSIZE] id={ModelId} factor={FigureHeightFactor(ModelId):0.00} ringW={_ringWidth:0} rowPitch={_rowPitch:0} cap={_capH:0} final={height:0} widthCap={_capW:0}");
            if (_impactT >= 0f) { _impactT += dt; if (_impactT >= 0.08f) _impactT = -1f; }
            float impactScale = MotionPolicy.ReduceMotion || _impactT < 0f ? 1f : 1.05f;
            float breath = MotionPolicy.ReduceMotion ? 1f : BattleFigurePolicy.Breath(t, Phase);
            float nonHumanoidScale = 1f, nonHumanoidTilt = 0f;
            if (!MotionPolicy.ReduceMotion && _nonHumanoid)
            {
                if (string.Equals(_creatureMotionType, "griffin", StringComparison.OrdinalIgnoreCase) || string.Equals(_creatureMotionType, "harpy", StringComparison.OrdinalIgnoreCase))
                {
                    float flap = Mathf.Sin((t + Phase) * 7.2f);
                    nonHumanoidTilt = flap * 4.5f;
                    nonHumanoidScale = 1f + 0.025f * flap;
                }
                else if (string.Equals(_creatureMotionType, "dragon", StringComparison.OrdinalIgnoreCase))
                {
                    float flap = Mathf.Sin((t + Phase) * 4.6f);
                    nonHumanoidTilt = flap * 3f + Mathf.Sin((t + Phase) * 1.8f) * 1.5f;
                    nonHumanoidScale = 1f + 0.018f * flap;
                    proceduralY += 4f * Mathf.Sin((t + Phase) * 1.8f);
                }
                else if (string.Equals(_creatureMotionType, "phoenix", StringComparison.OrdinalIgnoreCase))
                {
                    float flame = Mathf.Max(0f, Mathf.Sin((t + Phase) * 9f));
                    nonHumanoidTilt = Mathf.Sin((t + Phase) * 5.8f) * 3.5f;
                    nonHumanoidScale = 1f + 0.035f * flame;
                }
                else if (string.Equals(_creatureMotionType, "serpent", StringComparison.OrdinalIgnoreCase))
                {
                    nonHumanoidTilt = Mathf.Sin((t + Phase) * 5.2f) * 5f;
                    nonHumanoidScale = 1f + 0.018f * Mathf.Sin((t + Phase) * 5.2f);
                }
                else if (string.Equals(_creatureMotionType, "beast", StringComparison.OrdinalIgnoreCase))
                {
                    nonHumanoidTilt = Mathf.Sin((t + Phase) * 3.4f) * 1.8f;
                    nonHumanoidScale = 1f + 0.018f * Mathf.Sin((t + Phase) * 3.4f);
                }
                else if (string.Equals(_creatureMotionType, "centaur", StringComparison.OrdinalIgnoreCase))
                {
                    float stomp = Mathf.Max(0f, Mathf.Sin((t + Phase) * 3.2f));
                    nonHumanoidTilt = stomp * 3f;
                    nonHumanoidScale = 1f + 0.012f * stomp;
                    proceduralY += stomp * 3f;
                }
                else if (string.Equals(_creatureMotionType, "blob", StringComparison.OrdinalIgnoreCase))
                {
                    nonHumanoidTilt = Mathf.Sin((t + Phase) * 2.4f) * 3f;
                    nonHumanoidScale = 1f + 0.035f * Mathf.Max(0f, Mathf.Sin((t + Phase) * 2.4f));
                }
                else if (string.Equals(_creatureMotionType, "statue-humanoid", StringComparison.OrdinalIgnoreCase))
                {
                    nonHumanoidTilt = Mathf.Sin((t + Phase) * 4.2f) * 2.5f;
                    nonHumanoidScale = 1f + 0.02f * Mathf.Sin((t + Phase) * 3.6f);
                }
                else if (_nonHumanoidKind == 1) { nonHumanoidTilt = Mathf.Sin((t + Phase) * 8f) * 2.5f; nonHumanoidScale = 1f + 0.025f * Mathf.Sin((t + Phase) * 8f); }
                else if (_nonHumanoidKind == 2) nonHumanoidTilt = Mathf.Sin((t + Phase) * 25f) * 4f;
                else if (_nonHumanoidKind == 3) nonHumanoidScale = 1f + 0.035f * Mathf.Max(0f, Mathf.Sin((t + Phase) * 5f));
            }
            float appearScale = Mathf.Lerp(0.6f, 1f, Appear01);      // P2671: grows in as it drops
            impactScale *= appearScale;
            _premiumBaseScale = new Vector3(height / ModelHeight * breath * nonHumanoidScale * proceduralScale * attackX * widthScale * impactScale * (1f - death01), height / ModelHeight * breath * proceduralScale * attackY * impactScale * (1f - death01), height / ModelHeight * breath * nonHumanoidScale * proceduralScale * widthScale * impactScale * (1f - death01));
            transform.localScale = _premiumBaseScale;
            if (_castTelegraphT >= 0f && !MotionPolicy.ReduceMotion) { float pulse = 1f + 0.08f * Mathf.Sin((Time.unscaledTime + Phase) * 24f); transform.localScale *= pulse; transform.rotation *= Quaternion.Euler(0f, 0f, 5f * Mathf.Sin((Time.unscaledTime + Phase) * 18f)); }
            if (!_figureFitLogged && _rowPitch > 0f)
            {
                _figureFitLogged = true;
                Debug.Log($"[FIGUREFIT] id={ModelId} row={_fitRow} col={_fitColumn} heightPx={height:0} rowPitchPx={_rowPitch:0} footY={FigureFootCanvas.y:0} ringY={_ringY:0}");
            }
            if (!MotionPolicy.ReduceMotion) UpdatePremiumPresence(dt, death01);
            float deathTilt = _deathVariant == 1 ? 12f : 40f;
            transform.rotation = Quaternion.Euler(swayX + attackLean, _attackFacing, sway + nonHumanoidTilt + proceduralTilt - flinch * 6f - deathTilt * death01);
            if (_anim != null && !_animLogged && !MotionPolicy.ReduceMotion && Time.unscaledTime >= _animLogAt)
            {
                _animLogged = true;
                AnimatorStateInfo state = _anim.GetCurrentAnimatorStateInfo(0);
                string stateName = state.IsName(BattleFigureAnim.StateIdle) ? BattleFigureAnim.StateIdle : "other";
                Debug.Log("[FIGANIM] id=" + ModelId + " controller=" + (_anim.runtimeAnimatorController != null ? _anim.runtimeAnimatorController.name : "null") + " avatarValid=" + (_anim.avatar != null && _anim.avatar.isValid) + " isHuman=" + (_anim.avatar != null && _anim.avatar.isHuman) + " state=" + stateName + " normalizedTime=" + state.normalizedTime.ToString("0.00"));
            }
            if (Enemy && !_enemyPlacementLogged)
            {
                _enemyPlacementLogged = true;
                int placementRow = Depth >= 0.97f ? 0 : Depth >= 0.9f ? 1 : 2;
                BattleFigurePlacement placement = Tile != null ? Tile.GetComponent<BattleFigurePlacement>() : null;
                int placementColumn = placement != null ? Mathf.Clamp(placement.Column, 0, 2) : (Tile != null ? Mathf.Clamp(Tile.GetSiblingIndex(), 0, 2) : 0);
                if (placement != null) placementRow = Mathf.Clamp(placement.Row, 0, 2);
                Vector2 ring = BattleOvals.FeetPoint(BoardMap.RingFor(true, (Lane)(placement != null ? placement.Row : 0), placementColumn));
                Debug.Log($"[BATTLEENEMY] slot={placementRow}/{placementColumn} foot={FigureFootCanvas} ring={ring} height={height:0} idle={(_anim != null ? _anim.enabled : false)}");
            }
            SetDeathAlpha(1f - death01);
        }

        private void SetDeathAlpha(float alpha)
        {
            if (_deathT < 0f || _renderers == null) return;
            foreach (Renderer r in _renderers) foreach (Material m in r.materials)
                if (m != null && m.HasProperty("_Color")) { Color c = m.color; c.a = alpha; m.color = c; }
        }

        private void BuildPremiumPresence(RectTransform tile)
        {
            if (!IsPremium || !PremiumPresenceConfig.Current.enabled || DeviceTiers.Current == DeviceTier.Low || tile == null) return;
            _premiumRing = PremiumRingPool.Count > 0 ? PremiumRingPool.Pop() : null;
            if (_premiumRing == null)
            {
                GameObject go = new GameObject("PremiumGroundRing", typeof(RectTransform), typeof(Image));
                _premiumRing = go.GetComponent<Image>();
            }
            _premiumRing.transform.SetParent(tile, false);
            _premiumRing.rectTransform.anchorMin = _premiumRing.rectTransform.anchorMax = new Vector2(0.5f, 0.05f);
            _premiumRing.rectTransform.anchoredPosition = Vector2.zero;
            _premiumRing.rectTransform.sizeDelta = new Vector2(150f, 70f);
            _premiumRing.sprite = CombatFx.Glow(); _premiumRing.raycastTarget = false;
            _premiumRing.color = new Color(1f, 0.70f, 0.18f, PremiumPresenceConfig.Current.ringAlpha);
            _premiumRing.gameObject.SetActive(true);
            _premiumIntro = 0f;
            _premiumAuraElapsed = 0f;
        }

        private void UpdatePremiumPresence(float dt, float death01)
        {
            if (_premiumRing == null) return;
            bool reduce = MotionPolicy.ReduceMotion;
            if (!reduce) _premiumIntro = Mathf.Min(PremiumPresenceConfig.Current.introSeconds, _premiumIntro + dt);
            float intro = reduce ? 1f : Mathf.Lerp(0.9f, 1f, Mathf.Clamp01(_premiumIntro / Mathf.Max(0.01f, PremiumPresenceConfig.Current.introSeconds)));
            if (!reduce) _premiumAuraElapsed = Mathf.Min(0.6f, _premiumAuraElapsed + dt);
            if (!reduce) _premiumAuraElapsed = Mathf.Min(0.6f, _premiumAuraElapsed + dt);
            float pulse = reduce ? 1f : (0.85f + 0.15f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * Mathf.PI * 2f / Mathf.Max(0.1f, PremiumPresenceConfig.Current.pulseSeconds) + Phase))) * (1f + 0.25f * (1f - Mathf.Clamp01(_premiumAuraElapsed / 0.6f)));
            transform.localScale = _premiumBaseScale * intro;
            Color c = _premiumRing.color; c.a = PremiumPresenceConfig.Current.ringAlpha * pulse * (1f - death01); _premiumRing.color = c;
        }

        private void ReleasePremiumPresence()
        {
            if (_premiumRing == null) return;
            _premiumRing.gameObject.SetActive(false); _premiumRing.transform.SetParent(null, false);
            if (PremiumRingPool.Count < 18) PremiumRingPool.Push(_premiumRing); else Destroy(_premiumRing.gameObject);
            _premiumRing = null;
        }

        private static int NonHumanoidKind(string id)
        {
            string key = (id ?? string.Empty).ToLowerInvariant();
            if (key.Contains("giant_worm") || key.Contains("fire_worm")) return 1;
            if (key.Contains("mountain_harpy")) return 2;
            if (key.Contains("iron_dragon")) return 3;
            if (key.Contains("snake_archer")) return 2;
            return 0;
        }

        /// <summary>AN-88 silhouettes keep the shared ring cap but retain sensible species proportions: the bunny is deliberately not enlarged to the humanoid target, while forest and fox remain width-capped by the ring.</summary>
        private static float FigureHeightFactor(string id)
        {
            string key = (id ?? string.Empty).ToLowerInvariant();
            float configured = FigureFacing.SizeFactor(key);
            if (!Mathf.Approximately(configured, 1f)) return configured;
            if (key == "giant_worms" || key == "fire_worm" || key == "sea_serpent") return 0.78f;
            if (key == "mountain_harpy" || key == "snake_archer") return 0.88f;
            if (key == "bunny") return 0.62f;
            if (key == "forest") return 1.05f;
            if (key == "fox") return 0.86f;
            if (key == "titan_axe" || key == "titan_chief") return 1.08f;
            if (key == "werewolf") return 0.92f;
            return 1f;
        }

        private static float HeightOf(GameObject g)
        {
            var rs = g.GetComponentsInChildren<Renderer>(true); if (rs.Length == 0) return 1f;
            Bounds b = rs[0].bounds; for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds); return b.size.y;
        }

        private static float WidthOf(GameObject g)
        {
            var rs = g.GetComponentsInChildren<Renderer>(true); if (rs.Length == 0) return 1f;
            Bounds b = rs[0].bounds; for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds); return Mathf.Max(b.size.x, b.size.z);
        }

        private static void SetLayerDeep(GameObject g, int layer) { foreach (Transform t in g.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer; }
    }
    internal static class GangFightConfig
    {
        [System.Serializable] private sealed class Data { public bool enabled = true; }
        private static bool? _enabled;
        public static bool Enabled
        {
            get
            {
                if (_enabled.HasValue) return _enabled.Value;
                TextAsset asset = Resources.Load<TextAsset>("Config/gang_fight_config");
                Data data = asset == null ? null : JsonUtility.FromJson<Data>(asset.text);
                _enabled = data == null || data.enabled;
                return _enabled.Value;
            }
        }
    }

    internal static class GangFightClipProfiles
    {
        [System.Serializable] private sealed class Profile { public string id, runOut, meleeA, meleeB, hitReact, rangedCast, die, runBack, victory; }
        [System.Serializable] private sealed class File { public Profile[] entries; }
        private static Dictionary<string, Profile> _profiles;
        private static void Ensure()
        {
            if (_profiles != null) return;
            _profiles = new Dictionary<string, Profile>(StringComparer.OrdinalIgnoreCase);
            TextAsset asset = Resources.Load<TextAsset>("Config/ring_fight_profiles");
            File file = asset == null ? null : JsonUtility.FromJson<File>(asset.text);
            if (file == null || file.entries == null) return;
            foreach (Profile profile in file.entries) if (profile != null && !string.IsNullOrEmpty(profile.id)) _profiles[profile.id] = profile;
        }
        public static string ClipFor(string id, string slot)
        {
            Ensure();
            if (string.IsNullOrEmpty(id) || !_profiles.TryGetValue(id, out Profile profile) || profile == null) return null;
            if (slot == "runOut") return profile.runOut;
            if (slot == "meleeA") return profile.meleeA;
            if (slot == "meleeB") return profile.meleeB;
            if (slot == "hitReact") return profile.hitReact;
            if (slot == "rangedCast") return profile.rangedCast;
            if (slot == "die") return profile.die;
            if (slot == "runBack") return profile.runBack;
            if (slot == "victory") return profile.victory;
            return null;
        }
    }
}
