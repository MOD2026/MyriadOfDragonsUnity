namespace MyriadOfDragons.Metagame.DemoData
{
    /// <summary>MT-42: the in-world names the review build's fixtures use (players and guilds), so no fixture shows a "Demo ..." name. Plain data, not under MOD_DEMO_DATA, so tests can read it.</summary>
    public static class DemoNames
    {
        private static readonly string[] Riders = { "Thorne", "Aldric", "Brienne", "Dara", "Edmund", "Gwyn", "Cassian", "Elowen", "Fenwick", "Maro", "Vaela", "Kaelith" };
        private static readonly string[] Guilds = { "Knights of Avalor", "Ember Vanguard", "Silent Oath", "Iron Covenant", "Ashen Lantern", "Storm Wardens", "Crown Sentinels", "Hollow Watch" };

        /// <summary>The rider for a 1-based number (the first five are Thorne, Aldric, Brienne, Dara, Edmund); beyond the list the names repeat.</summary>
        public static string Rider(int number) => Riders[(System.Math.Max(1, number) - 1) % Riders.Length];

        /// <summary>The guild for a 1-based rank (the first is Knights of Avalor).</summary>
        public static string Guild(int number) => Guilds[(System.Math.Max(1, number) - 1) % Guilds.Length];
    }
}
