using System;
using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// CR-398: what the app does when the OS pauses, resumes or runs low on memory, as plain testable rules with injected actions.
    /// Pause: save the profile (one bounded local write; the Cloud Save pause sync is CloudSaveRunner's own hook) and pause the battle timers and auto-battle ticking.
    /// Resume: resume the battle, then ask for a reconnect check only when the device reports a network. Low memory: release the caches that can be rebuilt.
    /// No network call is made from here: the reconnect check is a request the cloud runner answers on its own clock.
    /// </summary>
    public sealed class AppLifecycleCoordinator
    {
        public Action SaveProfile, PauseBattle, ResumeBattle, RequestReconnectCheck, ReleaseCaches;
        /// <summary>CR-500: silences every sound while the app is in the background (the driver wires <c>AudioListener.pause</c>); null = nothing to do.</summary>
        public Action<bool> SetAudioPaused;
        /// <summary>What the coordinator last asked the audio to do: true while backgrounded.</summary>
        public bool AudioPaused { get; private set; }
        /// <summary>The decision, plain: audio is paused exactly while the app is paused.</summary>
        public static bool AudioPausedFor(bool appPaused) => appPaused;
        public Func<bool> IsOnline = () => true;
        public int PauseCount { get; private set; }
        public int ResumeCount { get; private set; }
        public int LowMemoryCount { get; private set; }
        public bool Paused { get; private set; }

        /// <summary>The OnApplicationPause callback: true = going to the background.</summary>
        public void OnPause(bool paused, string source = "app")
        {
            if (paused == Paused) return;      // the platform can report the same state twice
            Paused = paused;
            Debug.Log("[LIFECYCLE] event=" + (paused ? "pause" : "resume") + " source=" + source);
            if (paused)
            {
                PauseCount++;
                Safe(SaveProfile);
                Safe(PauseBattle);
                ApplyAudio(true);
            }
            else
            {
                ResumeCount++;
                ApplyAudio(false);
                Safe(ResumeBattle);
                bool online = false;
                try { online = IsOnline == null || IsOnline(); } catch (Exception) { }
                if (online) Safe(RequestReconnectCheck);
            }
        }

        private void ApplyAudio(bool appPaused)
        {
            AudioPaused = AudioPausedFor(appPaused);
            bool v = AudioPaused; Safe(() => SetAudioPaused?.Invoke(v));
        }

        public void OnLowMemory() { LowMemoryCount++; Debug.Log("[LIFECYCLE] event=lowMemory"); Safe(ReleaseCaches); }

        private static void Safe(Action a) { try { a?.Invoke(); } catch (Exception e) { Debug.LogWarning("[Lifecycle] " + e.Message); } }
    }

    /// <summary>Only forwards the Unity callbacks to the coordinator and wires the real actions.</summary>
    public sealed class AppLifecycleDriver : MonoBehaviour
    {
        public static AppLifecycleDriver Instance { get; private set; }
        public readonly AppLifecycleCoordinator Coordinator = new AppLifecycleCoordinator();

        public static void EnsureRunner()
        {
            if (!Application.isPlaying || Instance != null) return;
            var go = new GameObject("AppLifecycleDriver"); DontDestroyOnLoad(go);
            go.AddComponent<AppLifecycleDriver>();
        }

        private void Awake()
        {
            Instance = this;
            Coordinator.SaveProfile = () => MyriadOfDragons.Data.SaveManager.Save();
            Coordinator.PauseBattle = () => { if (GameBootstrap.Instance != null) GameBootstrap.Instance.SetLifecyclePaused(true); };
            Coordinator.ResumeBattle = () => { if (GameBootstrap.Instance != null) GameBootstrap.Instance.SetLifecyclePaused(false); };
            Coordinator.IsOnline = () => Application.internetReachability != NetworkReachability.NotReachable;
            Coordinator.RequestReconnectCheck = () => { if (CloudSaveRunner.Instance != null) CloudSaveRunner.Instance.SyncOnResume(); };
            Coordinator.ReleaseCaches = ReleaseRebuildableCaches;
            Coordinator.SetAudioPaused = paused => AudioListener.pause = paused;      // CR-500
            Application.lowMemory += OnLowMemoryEvent;
        }

        private void OnDestroy() { Application.lowMemory -= OnLowMemoryEvent; if (Instance == this) Instance = null; }
        private void OnApplicationPause(bool paused)
        {
            if (!HomeIsVisible())
            {
                Debug.Log("[LIFECYCLE] event=" + (paused ? "pause" : "resume") + " source=app ignoredBeforeHome");
                return;
            }
            Coordinator.OnPause(paused, "app");
        }

        private void OnApplicationFocus(bool focused)
        {
            Debug.Log("[LIFECYCLE] event=" + (focused ? "resume" : "pause") + " source=focus-ignored");
        }

        private static bool HomeIsVisible()
        {
            GameObject empire = GameObject.Find("EmpireCanvas");
            return empire != null && empire.activeInHierarchy;
        }
        private void OnLowMemoryEvent() { Coordinator.OnLowMemory(); }

        /// <summary>The caches that rebuild on demand: the Empire sprite cache, then every unreferenced asset.</summary>
        public static void ReleaseRebuildableCaches()
        {
            FigurePrefabCache.UnloadAll();
            BattleFigurePool.ClearIdle();
            EmpireSpriteLoader.ClearCache();
            Resources.UnloadUnusedAssets();
        }
    }
}
