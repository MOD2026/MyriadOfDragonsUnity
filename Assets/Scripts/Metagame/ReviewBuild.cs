namespace MyriadOfDragons.Metagame
{
    /// <summary>CR-173 (BS-63 / D441): the one switch for the REVIEW build trims (single Continue button, no account / age / language controls, no Guild Expedition, no Empire expansion affordance).
    /// ON in a DEMO build (MOD_DEMO_DATA); a store build keeps the real behaviour. Tests and captures can force it.</summary>
    public static class ReviewBuild
    {
        private static bool? _override;

        public static bool IsOn
        {
            get
            {
                if (_override.HasValue) return _override.Value;
#if MOD_DEMO_DATA
                return true;
#else
                return false;
#endif
            }
        }

        public const string Tag = "REVIEW BUILD";
        public static readonly string ContinueLabel = MyriadOfDragons.UI.StringTable.T("reviewbuild.continue_review_build", "Continue (Review Build)");

        /// <summary>Tests and the capture harness only (null restores the default).</summary>
        public static void SetOverrideForTests(bool? value) { _override = value; }
    }
}
