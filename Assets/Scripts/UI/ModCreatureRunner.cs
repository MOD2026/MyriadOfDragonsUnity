using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>Places the non-humanoid review line-up on the real battle figure stage, never on Home.</summary>
    internal sealed class ModCreatureRunner : MonoBehaviour
    {
        private static readonly string[] Ids = { "abyssal_horror", "ancient_dragon", "archer_dragon", "centaur", "dragon", "dragonling", "fire_worm", "giant_worms", "griffin", "iron_dragon", "mountain_harpy", "phoenix", "sea_serpent", "snake_archer" };
        private string _output;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoStart()
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++) if (args[i] == "-mod-creatures")
            {
                GameObject go = new GameObject("ModCreatureRunner");
                DontDestroyOnLoad(go);
                ModCreatureRunner runner = go.AddComponent<ModCreatureRunner>();
                runner._output = i + 1 < args.Length && !args[i + 1].StartsWith("-") ? args[i + 1] : Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? string.Empty, "creatures");
                return;
            }
        }

        private IEnumerator Start()
        {
            if (BattleFigureStage.Instance == null || BattleFigureStage.Instance.Cam == null)
                BattleFigureStage.Ensure(null);
            if (BattleFigureStage.Instance == null || BattleFigureStage.Instance.Cam == null) { Debug.LogWarning("[CREATUREMOTION] showcase ignored: battle stage unavailable"); yield break; }
            Directory.CreateDirectory(_output);
            foreach (string id in Ids) yield return PlayOne(id);
            Debug.Log("[CREATUREMOTION] showcase complete count=" + Ids.Length);
            Application.Quit();
        }

        private IEnumerator PlayOne(string id)
        {
            RectTransform parent = BattleFigureStage.Instance.View != null ? BattleFigureStage.Instance.View.rectTransform.parent as RectTransform : null;
            if (parent == null) yield break;
            GameObject tileObject = new GameObject("CreatureTile_" + id, typeof(RectTransform));
            RectTransform tile = tileObject.GetComponent<RectTransform>();
            tile.SetParent(parent, false); tile.anchorMin = tile.anchorMax = tile.pivot = new Vector2(0.5f, 0.5f); tile.sizeDelta = new Vector2(220f, 220f);
            BattleOvals.Oval ring = BattleOvals.Get(false, 1, 1);
            tile.anchoredPosition = new Vector2(ring.X - 960f, 540f - ring.Y);
            FigurePrefabCache.Request(id);
            BattleFigure3D figure = null;
            float wait = Time.realtimeSinceStartup + 5f;
            while (figure == null && Time.realtimeSinceStartup < wait)
            {
                figure = BattleFigure3D.TryAttach(tile, id, 0, false, null, 0.94f, 1, parent);
                if (figure == null) yield return null;
            }
            if (figure == null) { Debug.LogWarning("[CREATUREMOTION] id=" + id + " phase=missing"); Destroy(tileObject); yield break; }
            yield return new WaitForSecondsRealtime(0.8f);
            BattleFigure3D.OnAttack(tile);
            Capture(id + "_strike");
            yield return new WaitForSecondsRealtime(0.55f);
            BattleFigure3D.OnHit(tile);
            yield return new WaitForSecondsRealtime(0.25f);
            BattleFigure3D.OnDie(tile);
            yield return new WaitForSecondsRealtime(0.75f);
            Destroy(tileObject);
        }

        private void Capture(string name)
        {
            try { Texture2D texture = ScreenCapture.CaptureScreenshotAsTexture(); File.WriteAllBytes(Path.Combine(_output, name + ".png"), texture.EncodeToPNG()); Destroy(texture); }
            catch (Exception e) { Debug.LogWarning("[CREATUREMOTION] screenshot failed id=" + name + " error=" + e.Message); }
        }
    }
}
