using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>Unattended consecutive-frame capture for reviewing battle motion.</summary>
    internal sealed class ModFilmstripRunner : MonoBehaviour
    {
        private string _outputDirectory;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoStart()
        {
            string[] args = Environment.GetCommandLineArgs();
            bool requested = false; string output = null;
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "-mod-filmstrip") { requested = true; if (i + 1 < args.Length && !args[i + 1].StartsWith("-", StringComparison.Ordinal)) output = args[++i]; }
                if (args[i] == "-mod-filmstrip-out" && i + 1 < args.Length) output = args[i + 1];
            }
            if (!requested) return;
            GameObject go = new GameObject("ModFilmstripRunner");
            DontDestroyOnLoad(go);
            ModFilmstripRunner runner = go.AddComponent<ModFilmstripRunner>();
            runner._outputDirectory = string.IsNullOrEmpty(output)
                ? Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? string.Empty, "filmstrip")
                : output;
        }

        private IEnumerator Start()
        {
            Directory.CreateDirectory(_outputDirectory);
            float deadline = Time.realtimeSinceStartup + 45f;
            GameBootstrap bootstrap = null;
            while (Time.realtimeSinceStartup < deadline)
            {
                bootstrap = GameBootstrap.Instance;
                if (bootstrap != null && bootstrap.IsBattleOnScreen && bootstrap.BattleInputReadyForTests()) break;
                yield return null;
            }
            if (bootstrap == null || !bootstrap.IsBattleOnScreen)
            {
                Debug.LogWarning("[FILMSTRIP] ignored: battle did not start");
                yield break;
            }
            int frames = 0;
            float end = Time.realtimeSinceStartup + 8f;
            while (Time.realtimeSinceStartup < end)
            {
                string path = Path.Combine(_outputDirectory, "frame_" + frames.ToString("D04") + ".png");
                ScreenCapture.CaptureScreenshot(path);
                frames++;
                yield return new WaitForSecondsRealtime(0.1f);
            }
            Debug.Log("[FILMSTRIP] frames=" + frames + " dir=" + _outputDirectory);
            Application.Quit();
        }
    }
}
