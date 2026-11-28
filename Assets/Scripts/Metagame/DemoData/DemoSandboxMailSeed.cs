using System.Collections.Generic;
using MyriadOfDragons.Frontier;

namespace MyriadOfDragons.Metagame.DemoData
{
    /// <summary>The closed-test inbox: eight deterministic letters (a founder welcome, a thank-you to testers, a reward mail with one claimable gift,
    /// an update notice and four short notes). Plain data on the existing mail model (<see cref="MailDetailDto"/>); the in-memory mail gateway
    /// seeds its inbox from <see cref="Build"/>. The one claimable attachment keeps the id "demo-att-1" that the claim tests already use.
    /// Nothing here is persisted, sent or credited.</summary>
    public static class DemoSandboxMailSeed
    {
        public const string RewardAttachmentId = "demo-att-1";
        public const int Count = 8;

        public static List<MailDetailDto> Build()
        {
            var l = new List<MailDetailDto>();
            Add(l, 1, "System", "A welcome from the founder", "The Founder",
                "Commander,\n\nWelcome to Myriad of Dragons. You are among the very first riders to walk these halls, and every battle you fight, every bug you find and every idea you send helps shape the realm. Take your time, try everything, and tell us what felt good and what did not.\n\nThank you for being here at the start.", false, false);
            Add(l, 2, "System", "Thank you, closed test riders", "The Dragon Hall team",
                "Commander,\n\nThank you for joining the closed test. Your feedback is the most valuable thing you can give us. Use the feedback button in Settings whenever something looks wrong or feels unfair.", false, false);
            Add(l, 3, "System", "Tester reward: a small gift", "The Dragon Hall team",
                "Commander,\n\nAs a thank-you for your first steps, a small gift is attached to this letter. Open it and press CLAIM to take it. It can be claimed once.", false, true);
            Add(l, 4, "System", "Update notice: build 0.1.2", "The Dragon Hall team",
                "Commander,\n\nThis build adds a working Guild flow (create, join and leave), a fuller Bazaar, new chat lines and a richer inbox. Known issue: some screens may take a moment to open on older phones.", true, false);
            Add(l, 5, "Guild", "Guild notice: new officers", "Guild Hall",
                "Commander,\n\nThe guild officers have been updated. Open the Guild Hall and check the Offices tab to see who holds each seat.", true, false);
            Add(l, 6, "Event", "Event reminder: Dragon Festival", "Events Office",
                "Commander,\n\nThe Dragon Festival track is open this week. Finish the daily tasks to fill the track and collect its rewards before the week ends.", true, false);
            Add(l, 7, "System", "A note from Aldric", "Aldric",
                "Commander,\n\nI saw your last match, that clash was well played. Send me a gift when you have a moment, and I will return it tomorrow.", true, false);
            Add(l, 8, "System", "Bazaar tips", "Market Hall",
                "Commander,\n\nCheck a listing twice before you buy. Prices are per item, and a cancelled listing returns the card to its seller.", true, false);
            return l;
        }

        private static long NowMs() => new System.DateTimeOffset(MyriadOfDragons.Season.ServerClock.UtcNow, System.TimeSpan.Zero).ToUnixTimeMilliseconds();

        private static void Add(List<MailDetailDto> list, int n, string kind, string subject, string sender, string body, bool read, bool gift)
        {
            list.Add(new MailDetailDto
            {
                messageId = "demo-mail-" + n,
                kind = kind,
                subject = subject,
                sender = sender,
                body = body,
                createdUtcMs = NowMs() - (long)(n - 1) * 7200000L,      // P2690: relative to today (letter 1 is the newest, two hours older each), not a fixed 2023 / 2026 date
                expiresUtcMs = NowMs() + 30L * 86400000L,
                read = read,
                attachmentId = gift ? RewardAttachmentId : string.Empty,
                attachmentCount = gift ? 1 : 0,
            });
        }
    }
}
