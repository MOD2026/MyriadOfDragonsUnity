using UnityEngine;

namespace MyriadOfDragons.Metagame
{
    /// <summary>MS-57: the single switch for retention telemetry. DEMO builds and the editor default ON; a REAL (non-DEMO) player build defaults OFF and turns on only if
    /// Resources/Config/release_flags.json contains {"telemetry":true}. When off, RetentionTelemetryOutbox and the Cloud Code gateway do nothing (no queue, no file, no network,
    /// no UnityServices init). Unity Analytics and Purchasing are also disabled in ProjectSettings/UnityConnectSettings.asset and no script calls their initialisation.</summary>
    public static class TelemetrySwitch
    {
        public const string ConfigResource = "Config/release_flags";

        [System.Serializable]
        private sealed class Flags { public bool telemetry; }

        private static bool? _override;
        private static bool? _cached;

        public static bool Enabled
        {
            get
            {
                if (_override.HasValue) return _override.Value;
                if (_cached.HasValue) return _cached.Value;
#if MOD_DEMO_DATA || UNITY_EDITOR
                _cached = true;
#else
                TextAsset asset = Resources.Load<TextAsset>(ConfigResource);
                Flags f = asset == null ? null : JsonUtility.FromJson<Flags>(asset.text);
                _cached = f != null && f.telemetry;
#endif
                return _cached.Value && ConsentAllows();      // COMPLIANCE: a real build also needs the player's analytics consent (nothing before consent in opt-in regions)
            }
        }

        private static bool ConsentAllows()
        {
#if MOD_DEMO_DATA || UNITY_EDITOR
            return true;
#else
            return MyriadOfDragons.Account.ConsentGate.AnalyticsAllowedNow;
#endif
        }

#if !(MOD_DEMO_DATA || UNITY_EDITOR)
        /// <summary>MS-57 addendum: runs before any scene and before any other service in a REAL player build. Forces the legacy Unity Analytics module off
        /// (UnityEngine.Analytics.Analytics, com.unity.modules.unityanalytics) so nothing is collected or sent regardless of the package.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void DisableAnalyticsInRealBuild()
        {
            if (Enabled) return;
            try
            {
                UnityEngine.Analytics.Analytics.enabled = false;
                UnityEngine.Analytics.Analytics.initializeOnStartup = false;
                UnityEngine.Analytics.Analytics.deviceStatsEnabled = false;
                UnityEngine.Analytics.Analytics.limitUserTracking = true;
            }
            catch (System.Exception) { /* analytics being unavailable is the goal; never block startup */ }
        }
#endif

        /// <summary>Tests only: force the switch (null restores the default).</summary>
        public static void SetOverrideForTests(bool? value) { _override = value; _cached = null; }
    }
}
