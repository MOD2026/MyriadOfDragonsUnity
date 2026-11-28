using System;
using System.Collections.Generic;
using UnityEngine;

namespace MyriadOfDragons.Metagame
{
    /// <summary>The nine funnel steps (docs/TELEMETRY_FUNNEL.md, register 630f351f). Each is fired at most once per session.</summary>
    public static class FunnelSteps
    {
        public const string SessionStart = "session_start", HomeOpen = "home_open", CampaignOpen = "campaign_open", FormationOpen = "formation_open", FormationConfirm = "formation_confirm",
            BattleStart = "battle_start", FirstClashResolved = "first_clash_resolved", MatchResult = "match_result", NextStageOrHome = "next_stage_or_home";

        public static readonly string[] All = { SessionStart, HomeOpen, CampaignOpen, FormationOpen, FormationConfirm, BattleStart, FirstClashResolved, MatchResult, NextStageOrHome };

        // MT-37: the first-session, Shop and wallet steps, on the same funnel_step event and the same rules (consent first, once per session).
        public const string AppOpen = "app_open", TutorialStep = "tutorial_step", FirstBattleStart = "first_battle_start", FirstBattleEnd = "first_battle_end", FirstPackOpen = "first_pack_open",
            FirstBuildingUpgrade = "first_building_upgrade", D1Return = "d1_return", SessionEnd = "session_end", ShopOpen = "shop_open", IapStart = "iap_start", IapSuccess = "iap_success", IapFail = "iap_fail", GemSpend = "gem_spend";

        public const string TutorialSkipRequested = "tutorial_skip_requested", TutorialSkipped = "tutorial_skipped", TutorialStepReached = "tutorial_step_reached", TutorialCompleted = "tutorial_completed", TutorialAbandoned = "tutorial_abandoned";

        public static readonly string[] Mt37 = { AppOpen, TutorialStep, TutorialSkipRequested, TutorialSkipped, TutorialStepReached, TutorialCompleted, TutorialAbandoned, FirstBattleStart, FirstBattleEnd, FirstPackOpen, FirstBuildingUpgrade, D1Return, SessionEnd, ShopOpen, IapStart, IapSuccess, IapFail, GemSpend };

        /// <summary>Steps that carry a second field (<c>choice</c>) and are counted once per distinct choice in a session: tutorial_step (which tutorial step), gem_spend (what the Gems bought, a fixed reason word) and iap_fail (the outcome name). next_stage_or_home carries which button.</summary>
        public static bool CarriesChoice(string step) => step == NextStageOrHome || step == TutorialStep || step == TutorialStepReached || step == GemSpend || step == IapFail;

        public static bool Known(string step) => System.Array.IndexOf(All, step) >= 0 || System.Array.IndexOf(Mt37, step) >= 0;

        /// <summary>The second field of next_stage_or_home: what the player tapped on the result screen.</summary>
        public const string ChoiceNext = "next", ChoiceRetry = "retry", ChoiceMap = "map", ChoiceHome = "home";
    }

    /// <summary>The per-install memory of the "first" events and the first-seen day (for d1_return). A small device-level file, never part of the save profile.</summary>
    public interface IFunnelFlags
    {
        bool Has(string step);
        void Add(string step);
        long FirstSeenUtcMs { get; set; }
    }

    public sealed class MemoryFunnelFlags : IFunnelFlags
    {
        private readonly HashSet<string> _set = new HashSet<string>();
        public bool Has(string step) => _set.Contains(step);
        public void Add(string step) { _set.Add(step); }
        public long FirstSeenUtcMs { get; set; }
    }

    public sealed class FileFunnelFlags : IFunnelFlags
    {
        [Serializable] private sealed class Data { public List<string> fired = new List<string>(); public long firstSeenUtcMs; }
        private readonly string _path;
        private Data _d;
        public FileFunnelFlags(string path = null) { _path = path ?? System.IO.Path.Combine(Application.persistentDataPath, "funnel_flags.json"); }
        private Data Load()
        {
            if (_d != null) return _d;
            try { if (System.IO.File.Exists(_path)) _d = JsonUtility.FromJson<Data>(System.IO.File.ReadAllText(_path)); } catch (Exception) { }
            return _d ?? (_d = new Data());
        }
        private void Save() { try { System.IO.File.WriteAllText(_path, JsonUtility.ToJson(_d)); } catch (Exception) { } }
        public bool Has(string step) => Load().fired.Contains(step);
        public void Add(string step) { Data d = Load(); if (!d.fired.Contains(step)) { d.fired.Add(step); Save(); } }
        public long FirstSeenUtcMs { get => Load().firstSeenUtcMs; set { Load().firstSeenUtcMs = value; Save(); } }
    }

    /// <summary>Funnel telemetry: one <c>funnel_step</c> event per step per session, through the same consent-gated outbox as every other retention event. Nothing is sent before the player has consented to analytics, nothing when they declined, and the event carries
    /// no account data and no device id: only the step, a time, a random per-session id and (for the last step) the choice. A step blocked by the consent gate is NOT marked as fired, so it can still fire once consent exists in the same session.</summary>
    public sealed class FunnelTelemetry
    {
        private readonly Func<RetentionTelemetryOutbox> _outbox;
        private readonly Func<bool> _allowed;
        private readonly Func<DateTime> _now;
        private readonly HashSet<string> _fired = new HashSet<string>();

        /// <summary>A random id for this session only. It is not derived from the account, the device or anything stored.</summary>
        public string SessionId { get; }

        private readonly IFunnelFlags _flags;
        private readonly LocalFunnelEventLog _localLog;

        public FunnelTelemetry(Func<RetentionTelemetryOutbox> outbox, Func<bool> allowed, Func<DateTime> now = null, IFunnelFlags flags = null, LocalFunnelEventLog localLog = null)
        {
            _outbox = outbox; _allowed = allowed; _now = now ?? (() => DateTime.UtcNow); _flags = flags; _localLog = localLog;
            SessionId = Guid.NewGuid().ToString("N");
        }

        public bool HasFired(string step) => _fired.Contains(step);

        /// <summary>A "first_*" step: once per install, not per session. Remembered only when the event was really queued (consent given), so it can still fire later.</summary>
        public bool FireOnce(string step)
        {
            if (_flags == null || _flags.Has(step)) return false;
            if (!Fire(step)) return false;
            _flags.Add(step);
            return true;
        }

        private bool Allowed() { try { return _allowed != null && _allowed(); } catch (Exception) { return false; } }

        /// <summary>The session just started: app_open, and d1_return when this is the day after the first session (once per install). The first-seen day is stored only once analytics is allowed.</summary>
        public void OnSessionStart()
        {
            Fire(FunnelSteps.AppOpen);
            if (_flags == null || !Allowed()) return;
            DateTime now = _now();
            if (_flags.FirstSeenUtcMs <= 0) { _flags.FirstSeenUtcMs = new DateTimeOffset(now).ToUnixTimeMilliseconds(); return; }
            DateTime first = DateTimeOffset.FromUnixTimeMilliseconds(_flags.FirstSeenUtcMs).UtcDateTime;
            if ((now.Date - first.Date).Days == 1) FireOnce(FunnelSteps.D1Return);
        }

        /// <summary>Queues the step. False (nothing queued) for an unknown step, a step already fired this session, a missing consent or a declined analytics choice, or when the outbox is off.</summary>
        public bool Fire(string step, string choice = null)
        {
            if (!FunnelSteps.Known(step)) return false;
            string key = step == FunnelSteps.TutorialStep || step == FunnelSteps.GemSpend || step == FunnelSteps.IapFail || step == FunnelSteps.TutorialStepReached ? step + "|" + choice : step;      // CR-1988 (P2287): once per choice (the step name)
            if (_fired.Contains(key)) return false;
            try
            {
                if (_allowed == null || !_allowed()) return false;
                if (_localLog != null)
                {
                    _localLog.Record(step, FunnelSteps.CarriesChoice(step) ? choice : null, _now());
                    _fired.Add(key);
                    return true;
                }
                RetentionTelemetryOutbox outbox = _outbox();
                if (outbox == null) return false;
                outbox.Enqueue(RetentionTelemetryEvents.FunnelStep(step, SessionId, new DateTimeOffset(_now()).ToUnixTimeMilliseconds(), FunnelSteps.CarriesChoice(step) ? choice : null));
                _fired.Add(key);
                _ = outbox.FlushAsync(System.Threading.CancellationToken.None);
                return true;
            }
            catch (Exception) { return false; }      // analytics never blocks gameplay
        }
    }

    /// <summary>The live funnel for this session and the one-line entry point the game calls. In EditMode (no Play session) nothing is recorded unless a test injects a funnel.</summary>
    public static class FunnelTelemetryServices
    {
        private static FunnelTelemetry _current;
        private static RetentionTelemetryOutbox _outbox;
        private static bool _injected;

        public static FunnelTelemetry Current
        {
            get
            {
                if (_current != null) return _current;
                if (!Application.isPlaying) return null;
                bool sandbox = ReleaseFlags.ClosedTestSandboxEnabled;
                _localLogForSummary = sandbox ? new LocalFunnelEventLog() : null;
                _current = new FunnelTelemetry(() => _outbox ?? (_outbox = new RetentionTelemetryOutbox(RetentionTelemetryGatewayFactory.Create())),
                    () => sandbox
                        ? LocalGateFor(MyriadOfDragons.Account.ConsentRegions.DeviceRegion(), MyriadOfDragons.Account.ConsentStore.Load())
                        : GateFor(MyriadOfDragons.Account.ConsentRegions.DeviceRegion(), MyriadOfDragons.Account.ConsentStore.Load()),
                    null, new FileFunnelFlags(), _localLogForSummary);
                return _current;
            }
        }

        public static void SetForTests(FunnelTelemetry f) { _current = f; _injected = f != null; }
        public static bool InjectedForTests => _injected;

        /// <summary>Records a step. Never throws, never blocks. Session start also records app_open and d1_return; the first battle start and first result also record first_battle_start / first_battle_end (once per install).</summary>
        public static void Record(string step, string choice = null)
        {
            try
            {
                FunnelTelemetry f = Current;
                if (f == null) return;
                f.Fire(step, choice);
                if (step == FunnelSteps.SessionStart) f.OnSessionStart();
                else if (step == FunnelSteps.BattleStart) f.FireOnce(FunnelSteps.FirstBattleStart);
                else if (step == FunnelSteps.MatchResult) f.FireOnce(FunnelSteps.FirstBattleEnd);
            }
            catch (Exception) { }
        }

        /// <summary>A step that is recorded once per install (first_pack_open, first_building_upgrade).</summary>
        public static void RecordFirst(string step)
        {
            try { Current?.FireOnce(step); } catch (Exception) { }
        }

        public static void RecordSessionEnd() { Record("session_end"); }

        public static string LocalSummaryForDiagnostics()
        {
            try { return Current == null ? string.Empty : (CurrentLocalLog == null ? string.Empty : CurrentLocalLog.Summary()); }
            catch (Exception) { return string.Empty; }
        }

        private static LocalFunnelEventLog CurrentLocalLog
        {
            get
            {
                // The local sink is intentionally exposed only through this summary seam.
                return _localLogForSummary;
            }
        }

        private static LocalFunnelEventLog _localLogForSummary;

        /// <summary>The consent gate the live funnel uses, as a plain function of the region and the saved choice (so a test can prove nothing goes before consent): analytics allowed for the region and the saved answer, the telemetry switch on and the Telemetry module gate on.</summary>
        public static bool GateFor(string region, MyriadOfDragons.Account.ConsentChoices saved) =>
            MyriadOfDragons.Account.ConsentGate.AnalyticsAllowed(region, saved) && TelemetrySwitch.Enabled && ReleaseFlags.ModuleEnabled(ReleaseFlags.Module.Telemetry);

        private static bool LocalGateFor(string region, MyriadOfDragons.Account.ConsentChoices saved) =>
            MyriadOfDragons.Account.ConsentGate.AnalyticsAllowed(region, saved);
    }
}
