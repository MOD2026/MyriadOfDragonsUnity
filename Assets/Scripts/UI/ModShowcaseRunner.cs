using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>Closed-test/demo-only unattended showcase launch and capture pass.</summary>
    internal sealed class ModShowcaseRunner : MonoBehaviour
    {
        private static readonly float[] CaptureSeconds = { 3f, 8f, 15f, 20f, 25f, 36f, 40f };
        private string _outputDirectory;
        private string _castSpell;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoStart()
        {
            string[] args = Environment.GetCommandLineArgs();
            bool requested = false;
            string output = null;
            string runnerSpell = null;
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "-mod-showcase") requested = true;
                if (args[i] == "-mod-showcase-out" && i + 1 < args.Length) output = args[i + 1];
                if (args[i] == "-mod-cast" && i + 1 < args.Length) runnerSpell = args[i + 1];
            }
            if (!requested) return;
            GameObject go = new GameObject("ModShowcaseRunner");
            DontDestroyOnLoad(go);
            ModShowcaseRunner runner = go.AddComponent<ModShowcaseRunner>();
            runner._outputDirectory = string.IsNullOrEmpty(output)
                ? Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? string.Empty, "shots")
                : output;
            runner._castSpell = runnerSpell;
        }

        private IEnumerator Start()
        {
            float waitStart = Time.realtimeSinceStartup;
            while (GameBootstrap.Instance == null && Time.realtimeSinceStartup - waitStart < 30f) yield return null;
            GameBootstrap bootstrap = GameBootstrap.Instance;
            if (bootstrap == null) { Debug.LogWarning("[SHOWCASE] ignored: GameBootstrap unavailable"); yield break; }
            StartupSoftLandingPresenter landing = FindAnyObjectByType<StartupSoftLandingPresenter>();
            if (landing != null && StartupSoftLandingPresenter.IsUp)
            {
                landing.PressContinueForTests();
                Debug.Log("[SHOWCASE] consent auto-accepted");
            }
            float homeDeadline = Time.realtimeSinceStartup + 45f;
            while (StartupSoftLandingPresenter.IsUp && Time.realtimeSinceStartup < homeDeadline) yield return null;
            while (!HomeReady() && Time.realtimeSinceStartup < homeDeadline) yield return null;
            if (StartupSoftLandingPresenter.IsUp || !HomeReady())
            {
                Debug.LogWarning("[SHOWCASE] ignored: startup/home did not settle");
                yield break;
            }
            // Start only after the real Home builder has completed; otherwise EmpireHomeBoot can
            // reclaim the screen while the showcase is still arming and abandon the battle.
            yield return null;
            Directory.CreateDirectory(_outputDirectory);
            bootstrap.StartShowcaseBattle();
            Debug.Log("[SHOWCASE] battle-presented=" + bootstrap.IsBattleOnScreen);
            float started = Time.realtimeSinceStartup;
            bool casted = false;
            float castStarted = -1f;
            int castFrame = 0;
            int nextCapture = 0;
            while (true)
            {
                float elapsed = Time.realtimeSinceStartup - started;
                if (!casted && !string.IsNullOrEmpty(_castSpell) && elapsed >= 0.75f)
                {
                    casted = bootstrap.CastSpellForMod(_castSpell);
                    if (casted)
                    {
                        castStarted = Time.realtimeSinceStartup;
                        Debug.Log("[CAST] capture-window-start spell=" + _castSpell);
                    }
                }
                if (casted && castFrame < 3)
                {
                    float castElapsed = Time.realtimeSinceStartup - castStarted;
                    float[] castCaptures = { 0.5f, 1.2f, 2.5f };
                    if (castElapsed >= castCaptures[castFrame])
                    {
                        Capture("cast_" + castCaptures[castFrame].ToString("0.0") + "s");
                        castFrame++;
                    }
                }
                while (nextCapture < CaptureSeconds.Length && elapsed >= CaptureSeconds[nextCapture])
                {
                    Capture("showcase_" + CaptureSeconds[nextCapture].ToString("0") + "s");
                    nextCapture++;
                }
                if (bootstrap.ResultOverlayActiveForTests)
                {
                    Capture("showcase_result");
                    Debug.Log("[SHOWCASE] runner result screenshots=" + (nextCapture + 1));
                    Application.Quit();
                    yield break;
                }
                yield return null;
            }
        }

        private static bool HomeReady()
        {
            foreach (EmpirePresenter presenter in FindObjectsByType<EmpirePresenter>(FindObjectsSortMode.None))
                if (presenter != null && presenter.IsBuilt) return true;
            return false;
        }

        private void Capture(string name)
        {
            try
            {
                Texture2D texture = ScreenCapture.CaptureScreenshotAsTexture();
                string path = Path.Combine(_outputDirectory, name + ".png");
                File.WriteAllBytes(path, texture.EncodeToPNG());
                Destroy(texture);
                Debug.Log("[SHOWCASE] screenshot=" + path);
            }
            catch (Exception e) { Debug.LogWarning("[SHOWCASE] screenshot failed name=" + name + " error=" + e.Message); }
        }
    }
}
