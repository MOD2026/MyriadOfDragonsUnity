namespace MyriadOfDragons.Metagame.DemoData
{
    /// <summary>The six seeded guilds a player without a guild can join in the closed-test sandbox. Plain deterministic data: a name, a member count (of 50),
    /// a leader and an index into the GuildCrests3DV1 set. Joining one only records the choice in the local sandbox state; nothing is sent anywhere.</summary>
    public static class DemoGuildDirectory
    {
        public const int Count = 6;
        public const int MaxMembers = 50;

        private static readonly string[] Names = { "Ember Vanguard", "Silent Oath", "Iron Covenant", "Ashen Lantern", "Storm Wardens", "Crown Sentinels" };
        private static readonly int[] Members = { 28, 17, 41, 9, 33, 22 };
        private static readonly int[] Crests = { 5, 3, 1, 2, 0, 4 };
        private static readonly string[] Leaders = { "Kaelith", "Vaela", "Torvan", "Isolde", "Maro", "Gwyn" };

        public static string Name(int index) => Names[Wrap(index)];
        public static int MemberCount(int index) => Members[Wrap(index)];
        public static int Crest(int index) => Crests[Wrap(index)];
        public static string Leader(int index) => Leaders[Wrap(index)];

        private static int Wrap(int i) => ((i % Count) + Count) % Count;
    }
}
