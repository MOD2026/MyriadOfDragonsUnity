using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using UnityEngine;
using MyriadOfDragons.Metagame;

namespace MyriadOfDragons.Diagnostics
{
    /// <summary>FR-413: release-safe breadcrumb and main-thread freeze detector. It is enabled only by ReleaseFlags.HangWatchdogEnabled.</summary>
    public static class RuntimeBreadcrumb
    {
        private static readonly object Gate = new object();
        private static readonly Queue<string> Recent = new Queue<string>();
        private static readonly Queue<string> RecentLogs = new Queue<string>();
        private static readonly HashSet<string> Screens = new HashSet<string>();
        private static volatile string _breadcrumb = "boot";
        public static string Breadcrumb => _breadcrumb;
        public static void Mark(string name)
        {
            if (string.IsNullOrEmpty(name)) return;
            if (string.Equals(_breadcrumb, name, StringComparison.Ordinal)) return;
            _breadcrumb = name;
            lock (Gate)
            {
                Recent.Enqueue(name);
                Screens.Add(name);
                while (Recent.Count > 50) Recent.Dequeue();
            }
        }
        public static void Log(string line)
        {
            if (string.IsNullOrEmpty(line)) return;
            lock (Gate)
            {
                RecentLogs.Enqueue(line);
                while (RecentLogs.Count > 50) RecentLogs.Dequeue();
            }
        }
        public static string DumpText()
        {
            lock (Gate)
            {
                return "breadcrumb=" + _breadcrumb + Environment.NewLine
                    + "loadedScreens=" + string.Join(",", new List<string>(Screens).ToArray()) + Environment.NewLine
                    + "breadcrumbs=" + Environment.NewLine + string.Join(Environment.NewLine, Recent.ToArray()) + Environment.NewLine
                    + "logs=" + Environment.NewLine + string.Join(Environment.NewLine, RecentLogs.ToArray());
            }
        }
    }

    internal sealed class MainThreadHangWatchdog : MonoBehaviour
    {
        private static MainThreadHangWatchdog _instance;
        private static Thread _thread;
        private static volatile int _frame;
        private static volatile float _frameTime;
        private static volatile bool _stopped;
        private static string _hangPath;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Boot()
        {
            if (!ReleaseFlags.HangWatchdogEnabled || _instance != null) return;
            GameObject go = new GameObject("MainThreadHangWatchdog");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<MainThreadHangWatchdog>();
        }

        private void Awake()
        {
            _hangPath = Path.Combine(Application.persistentDataPath, "Player-hang-");
            _frame = Time.frameCount; _frameTime = Time.realtimeSinceStartup; _stopped = false;
            Application.logMessageReceivedThreaded += CaptureLog;
            _thread = new Thread(Watch) { IsBackground = true, Name = "MainThreadHangWatchdog" };
            _thread.Start();
        }

        private void Update()
        {
            _frame = Time.frameCount;
            _frameTime = Time.realtimeSinceStartup;
        }

        private static void CaptureLog(string condition, string stackTrace, LogType type)
        {
            RuntimeBreadcrumb.Log(type + ": " + condition);
            if (type == LogType.Exception || type == LogType.Error) RuntimeBreadcrumb.Mark("log:" + condition);
        }

        private void Watch()
        {
            int previous = _frame; float unchangedSince = _frameTime;
            bool reported = false; float lastReport = -100f; bool wroteFile = false;
            while (!_stopped)
            {
                Thread.Sleep(500);
                int current = _frame; float now = _frameTime;
                if (current != previous) { if (reported) Debug.Log("[HANG] recovered after " + (now - unchangedSince).ToString("0.0") + "s"); reported = false; wroteFile = false; unchangedSince = now; previous = current; continue; }
                float stalled = now - unchangedSince;
                if (stalled < 4f) continue;
                if (!reported || now - lastReport >= 5f)
                {
                    reported = true; lastReport = now;
                    Debug.Log("[HANG] main thread frozen frame=" + current + " lastBreadcrumb=" + RuntimeBreadcrumb.Breadcrumb + " stalledFor=" + stalled.ToString("0.0") + "s");
                }
                if (!wroteFile && stalled >= 20f)
                {
                    wroteFile = true;
                    try { File.WriteAllText(_hangPath + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".txt", RuntimeBreadcrumb.DumpText()); }
                    catch (Exception e) { Debug.Log("[HANG] dump failed: " + e.Message); }
                }
            }
        }

        private void OnDestroy()
        {
            _stopped = true;
            Application.logMessageReceivedThreaded -= CaptureLog;
        }
    }
}
