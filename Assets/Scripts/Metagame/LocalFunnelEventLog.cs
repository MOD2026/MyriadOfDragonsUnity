using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace MyriadOfDragons.Metagame
{
    /// <summary>Closed-test-only funnel storage. This is separate from gameplay save data and never contains an id.</summary>
    public sealed class LocalFunnelEventLog
    {
        public const int MaxEvents = 200;
        public const int AggregateDays = 14;

        [Serializable] private sealed class EventRecord
        {
            public string name;
            public string choice;
            public long utcMs;
            public int dayOffset;
            public int firstClashSeconds = -1;
        }

        [Serializable] private sealed class DayRecord
        {
            public string utcDay;
            public int opens;
            public int battlesStarted;
            public int battlesFinished;
            public List<string> tutorialSteps = new List<string>();
            public string tutorialCompletionStatus;
            public string tutorialLastStep;
            public int firstClashSeconds = -1;
        }

        [Serializable] private sealed class Data
        {
            public long firstSeenUtcMs;
            public string tutorialCompletionStatus;
            public string tutorialLastStep;
            public bool tutorialStarted;
            public bool tutorialSkipRequested;
            public List<EventRecord> events = new List<EventRecord>();
            public List<DayRecord> days = new List<DayRecord>();
        }

        public sealed class InstallRecordForCohort
        {
            public string tutorialCompletionStatus;
        }

        public static string CohortOf(InstallRecordForCohort installRecord)
        {
            if (installRecord == null || string.IsNullOrEmpty(installRecord.tutorialCompletionStatus)) return "unknown";
            return installRecord.tutorialCompletionStatus;
        }

        private readonly string _path;
        private Data _data;
        private DateTime _sessionOpenedUtc;
        private int _lastSessionLengthSeconds = -1;

        public LocalFunnelEventLog(string path = null)
        {
            _path = path ?? Path.Combine(Application.persistentDataPath, "local_funnel_events.json");
            _data = Load();
        }

        public int EventCountForTests => _data.events.Count;
        public int DayCountForTests => _data.days.Count;

        private Data Load()
        {
            try
            {
                if (File.Exists(_path))
                {
                    Data loaded = JsonUtility.FromJson<Data>(File.ReadAllText(_path));
                    if (loaded != null)
                    {
                        if (loaded.events == null) loaded.events = new List<EventRecord>();
                        if (loaded.days == null) loaded.days = new List<DayRecord>();
                        return loaded;
                    }
                }
            }
            catch (Exception) { }
            return new Data();
        }

        private void SaveAtomic()
        {
            try
            {
                string directory = Path.GetDirectoryName(_path);
                if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory)) Directory.CreateDirectory(directory);
                string temporary = _path + ".tmp";
                File.WriteAllText(temporary, JsonUtility.ToJson(_data));
                if (File.Exists(_path)) File.Replace(temporary, _path, null);
                else File.Move(temporary, _path);
            }
            catch (Exception) { }
        }

        private DayRecord Day(DateTime utc)
        {
            string key = utc.ToUniversalTime().ToString("yyyy-MM-dd");
            for (int i = 0; i < _data.days.Count; i++) if (_data.days[i].utcDay == key) return _data.days[i];
            DayRecord created = new DayRecord { utcDay = key };
            _data.days.Add(created);
            while (_data.days.Count > AggregateDays) _data.days.RemoveAt(0);
            return created;
        }

        public void Record(string name, string choice, DateTime utc)
        {
            if (string.IsNullOrEmpty(name)) return;
            utc = utc.ToUniversalTime();
            if (_data.firstSeenUtcMs <= 0) _data.firstSeenUtcMs = new DateTimeOffset(utc).ToUnixTimeMilliseconds();
            if (name == FunnelSteps.AppOpen) _sessionOpenedUtc = utc;
            if (name == FunnelSteps.SessionEnd && _sessionOpenedUtc != default(DateTime))
                _lastSessionLengthSeconds = Math.Max(0, (int)(utc - _sessionOpenedUtc).TotalSeconds);
            DayRecord day = Day(utc);
            if (name == FunnelSteps.AppOpen) day.opens++;
            if (name == FunnelSteps.BattleStart) day.battlesStarted++;
            if (name == FunnelSteps.MatchResult || name == FunnelSteps.FirstBattleEnd) day.battlesFinished++;
            if (name == FunnelSteps.TutorialStep && !string.IsNullOrEmpty(choice) && !day.tutorialSteps.Contains(choice)) day.tutorialSteps.Add(choice);
            if (name == FunnelSteps.TutorialStepReached || name == FunnelSteps.TutorialStep)
            {
                _data.tutorialStarted = true;
                if (!string.IsNullOrEmpty(choice)) { _data.tutorialLastStep = choice; day.tutorialLastStep = choice; }
            }
            if (name == FunnelSteps.TutorialSkipRequested) { _data.tutorialStarted = true; _data.tutorialSkipRequested = true; }
            if (name == FunnelSteps.TutorialSkipped) SetTutorialStatus(day, "skipped");
            if (name == FunnelSteps.TutorialCompleted) SetTutorialStatus(day, "completed");
            if (name == FunnelSteps.SessionEnd && _data.tutorialStarted && string.IsNullOrEmpty(_data.tutorialCompletionStatus) && !_data.tutorialSkipRequested)
                SetTutorialStatus(day, "abandoned");
            if (name == FunnelSteps.FirstClashResolved && _sessionOpenedUtc != default(DateTime) && day.firstClashSeconds < 0)
                day.firstClashSeconds = Math.Max(0, (int)(utc - _sessionOpenedUtc).TotalSeconds);
            _data.events.Add(new EventRecord { name = name, choice = choice, utcMs = new DateTimeOffset(utc).ToUnixTimeMilliseconds(), firstClashSeconds = day.firstClashSeconds });
            while (_data.events.Count > MaxEvents) _data.events.RemoveAt(0);
            SaveAtomic();
        }

        public string Summary()
        {
            StringBuilder text = new StringBuilder();
            text.AppendLine("Local funnel summary (closed test)");
            text.AppendLine("First seen UTC day: " + (_data.firstSeenUtcMs > 0 ? DateTimeOffset.FromUnixTimeMilliseconds(_data.firstSeenUtcMs).UtcDateTime.ToString("yyyy-MM-dd") : "unknown"));
            text.AppendLine("Days retained: " + _data.days.Count + "/" + AggregateDays);
            text.AppendLine("Last session length seconds: " + _lastSessionLengthSeconds);
            string tutorialStatus = string.IsNullOrEmpty(_data.tutorialCompletionStatus) ? "unknown" : _data.tutorialCompletionStatus;
            text.AppendLine("Tutorial: " + tutorialStatus + ", last step " + (string.IsNullOrEmpty(_data.tutorialLastStep) ? "unknown" : _data.tutorialLastStep) + ", first-clash seconds " + FirstClashSeconds());
            for (int i = 0; i < _data.days.Count; i++)
            {
                DayRecord d = _data.days[i];
                text.AppendLine(d.utcDay + " opens=" + d.opens + " battles=" + d.battlesStarted + "/" + d.battlesFinished + " tutorial=" + (string.IsNullOrEmpty(d.tutorialCompletionStatus) ? "unknown" : d.tutorialCompletionStatus) + " last_step=" + (string.IsNullOrEmpty(d.tutorialLastStep) ? "unknown" : d.tutorialLastStep) + " steps=" + string.Join(",", d.tutorialSteps.ToArray()) + " first_clash_s=" + d.firstClashSeconds);
            }
            text.AppendLine("Last 20 events:");
            int start = Math.Max(0, _data.events.Count - 20);
            for (int i = start; i < _data.events.Count; i++)
            {
                EventRecord e = _data.events[i];
                text.AppendLine(e.name + (string.IsNullOrEmpty(e.choice) ? string.Empty : " choice=" + e.choice) + " @" + DateTimeOffset.FromUnixTimeMilliseconds(e.utcMs).UtcDateTime.ToString("O"));
            }
            return text.ToString().TrimEnd();
        }

        private void SetTutorialStatus(DayRecord day, string status)
        {
            if (status == "completed" || string.IsNullOrEmpty(_data.tutorialCompletionStatus)) _data.tutorialCompletionStatus = status;
            day.tutorialCompletionStatus = _data.tutorialCompletionStatus;
        }

        private int FirstClashSeconds()
        {
            for (int i = 0; i < _data.days.Count; i++) if (_data.days[i].firstClashSeconds >= 0) return _data.days[i].firstClashSeconds;
            return -1;
        }
    }

    internal sealed class LocalFunnelLifecycle : MonoBehaviour
    {
        private static LocalFunnelLifecycle _instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (_instance != null) return;
            GameObject root = new GameObject("LocalFunnelLifecycle");
            UnityEngine.Object.DontDestroyOnLoad(root);
            _instance = root.AddComponent<LocalFunnelLifecycle>();
        }

        private void OnApplicationPause(bool paused) { if (paused) FunnelTelemetryServices.RecordSessionEnd(); }
        private void OnApplicationQuit() { FunnelTelemetryServices.RecordSessionEnd(); }
    }
}
