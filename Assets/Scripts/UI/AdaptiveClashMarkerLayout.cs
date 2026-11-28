namespace MyriadOfDragons.UI
{
    /// <summary>Pure layout contract for the adaptive enemy Avatar's clash row. Indices are zero-based; current is -1 before the first clash.</summary>
    public readonly struct AdaptiveClashMarkerLayout
    {
        public readonly int Count, CurrentIndex, ThreeStarPip, TwoStarPip;
        public AdaptiveClashMarkerLayout(int count, int currentIndex, int threeStarPip, int twoStarPip) { Count = count; CurrentIndex = currentIndex; ThreeStarPip = threeStarPip; TwoStarPip = twoStarPip; }
        public static AdaptiveClashMarkerLayout Build(int targetTicks, int currentClash, int cap = 28)
        {
            int limit = cap < 0 ? 0 : cap;
            int count = Clamp(targetTicks, 0, limit);
            int current = count == 0 || currentClash <= 0 ? -1 : Clamp(currentClash - 1, 0, count - 1);
            int three = count == 0 ? -1 : Clamp(targetTicks, 0, count - 1);
            int two = count == 0 ? -1 : Clamp(targetTicks + 2, 0, count - 1);
            return new AdaptiveClashMarkerLayout(count, current, three, two);
        }
        private static int Clamp(int value, int min, int max) => value < min ? min : value > max ? max : value;
    }
}
