using System.Text;

namespace MyriadOfDragons.Metagame.DemoData
{
    /// <summary>In-memory demo summary for the Guild Hall entry screen, which has no gateway of its own. Placeholder names and small
    /// numbers only; nothing is persisted, sent, or credited. Implements <see cref="IDemoDataSource"/> so the screen shows the tag.</summary>
    public sealed class DemoGuildHallSummary : IDemoDataSource
    {
        public const string GuildName = "Knights of Avalor";
        public const string CrestName = "Avalor Crest";
        public const int MemberCount = 6;
        public const int Power = 120;
        public const string OfficeHolder = "Thorne";
        public static readonly string[] Members =
        {
            "Thorne", "Aldric", "Brienne", "Dara", "Edmund", "Gwyn",
        };

        /// <summary>Header values for the Guild Landing (placeholders, small).</summary>
        public const int ContributionAvailable = 30;
        public const int ContributionLifetime = 120;
        public const float DevelopmentFill = 0.4f;
        public const string OfficeLine = "Guild Master: Thorne";

        /// <summary>MOS v1.2 11.4 donation values (PROVISIONAL tuning targets; the demo build shows them as labelled demo data).</summary>
        public const int DonationChargesMax = 12;
        public const int DonationChargesNow = 9;
        public const int DonationGoldCost = 50;
        public const int DonationContributionGain = 10;
        public const int DonationSecondsPerCharge = 2 * 60 * 60;
        public const int DonationSecondsToNextCharge = 1 * 3600 + 12 * 60 + 34;
        public const string DonationTarget = "Banner Lore";

        /// <summary>Rows for the tiles that have no real destination yet (Donations, Guild Store, Embassy Help) in the demo build.</summary>
        public static string[] TileRows(string tile)
        {
            switch (tile)
            {
                case "Donations": return new[] { "Aldric - Spell Book x1", "Dara - Mana Potion x2", "Edmund - Spell Book x1" };
                case "Info": return new[] { "Guild: " + GuildName, "Leader: " + OfficeHolder, "Members: " + MemberCount, "Power: " + Power };
                // Embassy Help: MEMBERS of the player's own guild asking for timer help (MOS v1.2 11.5), not other guilds
                case "EmbassyHelp": return new[] { "Aldric - Help available", "Dara - Already helped", "Edmund - Help available" };
                default: return new string[0];
            }
        }

        /// <summary>The short text for the portrait well.</summary>
        public static string Headline() => GuildName + "\n" + CrestName;

        /// <summary>The body text for the content well.</summary>
        public static string Body()
        {
            var sb = new StringBuilder();
            sb.Append("Members: ").Append(MemberCount).Append("    Power: ").Append(Power).Append('\n');
            sb.Append("Guild Master: ").Append(OfficeHolder).Append('\n');
            for (int i = 0; i < Members.Length; i++)
            {
                if (i > 0) sb.Append(i % 3 == 0 ? '\n' : ',').Append(' ');
                sb.Append(Members[i]);
            }
            return sb.ToString();
        }
    }
}
