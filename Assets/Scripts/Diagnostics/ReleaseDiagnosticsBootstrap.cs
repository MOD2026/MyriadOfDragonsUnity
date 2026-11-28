using UnityEngine;

namespace MyriadOfDragons.Diagnostics
{
    /// <summary>Optional Unity Cloud Diagnostics metadata; disabled unless explicitly defined.</summary>
    internal static class ReleaseDiagnosticsBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Initialize() => Apply();

        /// <summary>COMPLIANCE: crash reporting follows the player's consent (ConsentGate). Runs before any scene (reads consent.json synchronously) and again when the player saves a choice. Without consent the engine's
        /// crash handler stops capturing exceptions and no Cloud Diagnostics metadata is set. Whether NATIVE crash dumps can be stopped at runtime is NOT VERIFIED.</summary>
        internal static void Apply()
        {
            bool allowed = MyriadOfDragons.Account.ConsentGate.CrashReportingAllowedNow;
#if ENABLE_CLOUD_SERVICES_CRASH_REPORTING
            try { UnityEngine.CrashReportHandler.CrashReportHandler.enableCaptureExceptions = allowed; }
            catch (System.Exception) { }
#endif
            if (!allowed) return;
#if ENABLE_UNITY_CLOUD_DIAGNOSTICS
            UnityEngine.CrashReportHandler.CrashReportHandler.SetUserMetadata("product_area", "runtime");
            UnityEngine.CrashReportHandler.CrashReportHandler.SetUserMetadata("build_channel", "release");
#endif
        }
    }
}
