namespace MyriadOfDragons.UI
{
    /// <summary>
    /// CR-383 (owner direction): the Empire / Home is no longer built as painted plates and flat pieces stacked over a painted background.
    /// <see cref="LayeredPieces"/> is the ONE switch for every overlay piece added in CR-368 / 370 / 377 (plot-ring markers, ready bubbles and construction timers, the hexagon action menu, the dark plot diamonds, tag plates and state dots, the city mood wash and the props).
    /// It is OFF by default: the code stays, nothing is drawn. The only overlay allowed with it off is plain text or one small icon with a text shadow.
    /// </summary>
    public static class EmpireHomeStyle
    {
        public static bool LayeredPieces = false;

        /// <summary>CR-406: the 3D Home (docs/EMPIRE3D_HOME_DESIGN.md): the Home scene is the real-time 3D world (the pilot scene) instead of the painted sprite scene. OFF by default.</summary>
        public static bool World3D = false;

        /// <summary>The 3D Home is shown only with the flag on and never on a Low tier device (Low keeps today's sprite Home).</summary>
        public static bool World3DActive(DeviceTier tier) => (World3D || PilotModelRuntime.Ready) && tier != DeviceTier.Low && DeviceFloorOk();      // CR-3D-HOME-LIVE: a Windows play build with its Pilot3D folder loaded turns it on by itself
        public static bool World3DActiveNow => World3DActive(DeviceTiers.Current);

        /// <summary>CR-459/FR-451: the 3D Home never runs below the Low-tier RAM boundary. BS-9 supports 4 GB phones, but they stay on the sprite Home; 6144 MB is the first RAM level eligible for 3D. Unknown memory (0 or less) does NOT pass.</summary>
        // CR-1605: the floors come from Config/device_tiers.json: the 3D Home needs the Low-tier RAM boundary and, when graphics memory is reported, at least the graphics floor; an unknown graphics size (0 or less) passes
        public static int Min3DSystemMemoryMb => DeviceTiers.LowMemoryBelowMb;
        public static int Min3DGraphicsMemoryMb => DeviceTiers.LowGraphicsBelowMb;
        public static bool MemoryFloorOk(int systemMemoryMb, int graphicsMemoryMb) => systemMemoryMb >= Min3DSystemMemoryMb && (graphicsMemoryMb <= 0 || graphicsMemoryMb >= Min3DGraphicsMemoryMb);
        private static bool DeviceFloorOk()
        {
#if UNITY_EDITOR
            return true;      // the editor and test runs are not a phone (the same rule as DeviceTiers.Current)
#else
            return MemoryFloorOk(UnityEngine.SystemInfo.systemMemorySize, UnityEngine.SystemInfo.graphicsMemorySize);
#endif
        }
    }
}
