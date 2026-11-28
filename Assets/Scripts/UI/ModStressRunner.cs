using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.Rendering;

namespace MyriadOfDragons.UI
{
    /// <summary>Review-build stress probe for real battle figures. It is opt-in and never runs in a normal launch.</summary>
    internal sealed class ModStressRunner : MonoBehaviour
    {
        private static readonly int[] Counts = { 18, 36, 72, 144 };
        private static readonly Vector2Int[] Resolutions = { new Vector2Int(1920, 1080), new Vector2Int(1280, 720) };
        private static readonly string[] FigureIds = { "warrior", "cleric", "novice_knight", "archer_elf", "minotaur", "dragonqueen", "giant_worms", "mountain_harpy" };
        private readonly List<GameObject> _figures = new List<GameObject>();
        private readonly List<Animator> _animators = new List<Animator>();
        private string _output;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoStart()
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] != "-mod-stress") continue;
                GameObject go = new GameObject("ModStressRunner");
                DontDestroyOnLoad(go);
                ModStressRunner runner = go.AddComponent<ModStressRunner>();
                runner._output = i + 1 < args.Length ? args[i + 1] : Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? string.Empty, "stress");
                return;
            }
        }

        private IEnumerator Start()
        {
            if (BattleFigureStage.Instance == null || BattleFigureStage.Instance.Cam == null)
                BattleFigureStage.Ensure(null);
            if (BattleFigureStage.Instance == null || BattleFigureStage.Instance.Cam == null) { Debug.LogWarning("[STRESS] ignored: battle figure stage unavailable"); yield break; }
            Directory.CreateDirectory(_output);
            Debug.Log("[STRESS] billboardCap=4");
            foreach (Vector2Int resolution in Resolutions)
                foreach (int count in Counts)
                    yield return RunCase(count, resolution, false);
            yield return RunCase(72, new Vector2Int(1920, 1080), true);
            Debug.Log("[STRESS] note=decimatedMesh=not_available; MSAA case uses the original meshes");
            Application.Quit();
        }

        private IEnumerator RunCase(int count, Vector2Int resolution, bool msaaOff)
        {
            Screen.SetResolution(resolution.x, resolution.y, false);
            Camera camera = BattleFigureStage.Instance.Cam;
            bool oldMsaa = camera.allowMSAA;
            camera.allowMSAA = !msaaOff;
            ClearFigures();
            _animators.Clear();
            int ready = 0;
            for (int i = 0; i < count; i++)
            {
                GameObject prefab = Resources.Load<GameObject>("Baked3D/Figures/" + FigureIds[i % FigureIds.Length])
                    ?? Resources.Load<GameObject>("BattleFigures/" + FigureIds[i % FigureIds.Length]);
                if (prefab == null) continue;
                GameObject figure = Instantiate(prefab, BattleFigureStage.Origin + GridPosition(i, count), Quaternion.identity, BattleFigureStage.Instance.transform);
                figure.layer = BattleFigureStage.FigureLayer;
                foreach (Transform child in figure.GetComponentsInChildren<Transform>(true)) child.gameObject.layer = BattleFigureStage.FigureLayer;
                Animator animator = figure.GetComponentInChildren<Animator>(true);
                if (animator != null)
                {
                    if (animator.runtimeAnimatorController == null) animator.runtimeAnimatorController = Resources.Load<RuntimeAnimatorController>(BattleFigureAnim.ControllerResource);
                    animator.applyRootMotion = false;
                    animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    animator.CrossFadeInFixedTime(BattleFigureAnim.StateIdle, 0.12f, 0, (i % 11) / 11f);
                    _animators.Add(animator);
                }
                _figures.Add(figure);
                ready++;
            }
            Debug.Log("[STRESS] warm count=" + ready + " res=" + resolution.x + "x" + resolution.y);
            yield return null;
            float start = Time.realtimeSinceStartup;
            float sum = 0f, worst = 0f;
            int samples = 0;
            while (Time.realtimeSinceStartup - start < 10f)
            {
                float frame = Time.unscaledDeltaTime * 1000f;
                sum += frame; worst = Mathf.Max(worst, frame); samples++;
                for (int i = 0; i < _animators.Count; i++)
                    if (_animators[i] != null && Mathf.FloorToInt((Time.unscaledTime + i * 0.13f) % 2.4f) == 1)
                        _animators[i].CrossFadeInFixedTime(BattleFigureAnim.StateAttack, 0.1f, 0);
                yield return null;
            }
            FrameTimingManager.CaptureFrameTimings();
            FrameTiming[] timings = new FrameTiming[1];
            uint timingCount = FrameTimingManager.GetLatestTimings(1, timings);
            float gpu = timingCount > 0 ? (float)timings[0].gpuFrameTime : -1f;
            float cpu = timingCount > 0 ? (float)timings[0].cpuFrameTime : -1f;
            long memory = Profiler.GetTotalAllocatedMemoryLong();
            int triangles = 0;
            foreach (GameObject figure in _figures) triangles += TriangleCount(figure);
            float average = samples == 0 ? 0f : sum / samples;
            string label = string.Format(CultureInfo.InvariantCulture, "[STRESS] n={0} res={1}x{2} avgMs={3:0.00} p1Ms={4:0.00} tris={5} gpuMs={6:0.00} cpuMs={7:0.00} memoryMB={8:0.00} msaa={9}", count, resolution.x, resolution.y, average, worst, triangles, gpu, cpu, memory / (1024f * 1024f), msaaOff ? "off" : "on");
            Debug.Log(label);
            File.AppendAllText(Path.Combine(_output, "stress.log"), label + Environment.NewLine);
            camera.allowMSAA = oldMsaa;
            ClearFigures();
        }

        private static Vector3 GridPosition(int index, int count)
        {
            int columns = Mathf.Clamp(Mathf.CeilToInt(Mathf.Sqrt(count)), 6, 24);
            int row = index / columns, column = index % columns;
            return new Vector3((column - columns * 0.5f) * 2.2f, (row - Mathf.Ceil(count / (float)columns) * 0.5f) * 2.2f, 0f);
        }

        private static int TriangleCount(GameObject root)
        {
            int count = 0;
            foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>(true)) if (filter.sharedMesh != null) count += (int)(filter.sharedMesh.GetIndexCount(0) / 3);
            foreach (SkinnedMeshRenderer renderer in root.GetComponentsInChildren<SkinnedMeshRenderer>(true)) if (renderer.sharedMesh != null) count += (int)(renderer.sharedMesh.GetIndexCount(0) / 3);
            return count;
        }

        private void ClearFigures()
        {
            foreach (GameObject figure in _figures) if (figure != null) Destroy(figure);
            _figures.Clear();
        }
    }
}
