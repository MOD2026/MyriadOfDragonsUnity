using System.Collections.Generic;

namespace MyriadOfDragons.UI
{
    /// <summary>CR-376: the last composed chat lines per channel tab, kept by the client from the fetches it already makes (the Home chat bar). The World Map chat feed reads from here and never calls the server itself.</summary>
    public static class ChatLineCache
    {
        private static readonly Dictionary<string, string[]> ByTab = new Dictionary<string, string[]>();

        public static void Put(string tab, string[] lines)
        {
            if (string.IsNullOrEmpty(tab) || lines == null) return;
            ByTab[tab] = (string[])lines.Clone();
        }

        /// <summary>Up to <paramref name="max"/> of the newest non-empty lines, Guild first then Global (each tab's own order is oldest first).</summary>
        public static string[] Latest(int max)
        {
            var all = new List<string>();
            foreach (string tab in new[] { "Guild", "Global" })
                if (ByTab.TryGetValue(tab, out string[] lines))
                    foreach (string l in lines) if (!string.IsNullOrEmpty(l)) all.Add(l);
            if (all.Count > max) all.RemoveRange(0, all.Count - max);
            return all.ToArray();
        }

        public static void ClearForTests() { ByTab.Clear(); }
    }
}
