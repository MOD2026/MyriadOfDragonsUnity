using System;

namespace MyriadOfDragons.UI
{
    /// <summary>DEMO DATA: a fake in-memory Home banner (owner-review builds only, compiled under MOD_DEMO_DATA). The "server" clock is sampled
    /// from the local clock and the event ends two days after the first read; nothing is saved or sent. The name carries the DEMO DATA tag.</summary>
    public sealed class DemoHomeBannerSource : IHomeBannerSource
    {
        private readonly MyriadOfDragons.Frontier.Cc10ServerClock _clock = new MyriadOfDragons.Frontier.Cc10ServerClock();
        private long _endsUtcMs;

        public bool TryGetActive(out string name, out long endsServerUtcMs, out MyriadOfDragons.Frontier.Cc10ServerClock serverClock)
        {
            if (!_clock.HasSample)
            {
                long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                _clock.Sample(now);
                _endsUtcMs = now + (long)TimeSpan.FromDays(2).TotalMilliseconds;
            }
            name = StringTable.T("demohomebannersource.frontier_festival", "Frontier Festival");
            endsServerUtcMs = _endsUtcMs;
            serverClock = _clock;
            return true;
        }
    }
}
