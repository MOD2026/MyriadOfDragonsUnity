using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace MyriadOfDragons.Story
{
    public sealed class StoryLocalizationEntry
    {
        public readonly string Key;
        public readonly string English;

        public StoryLocalizationEntry(string key, string english)
        {
            Key = key;
            English = english ?? string.Empty;
        }
    }

    public static class StoryLocalizationExport
    {
        public static string BuildTier1Csv()
        {
            var rows = new StringBuilder("key,english\n");
            foreach (StoryLocalizationEntry entry in StoryDatabase.Tier1LocalizationEntries())
                rows.Append(Csv(entry.Key)).Append(',').Append(Csv(entry.English)).Append('\n');
            return rows.ToString();
        }

        public static void WriteTier1Csv(string path)
        {
            if (string.IsNullOrEmpty(path)) throw new System.ArgumentException("CSV path is required.", nameof(path));
            File.WriteAllText(path, BuildTier1Csv());
        }

        public static void WriteTier1CsvFromCommandLine()
        {
            string[] args = System.Environment.GetCommandLineArgs();
            string path = null;
            for (int i = 0; i + 1 < args.Length; i++)
                if (args[i] == "-story-csv") { path = args[i + 1]; break; }
            if (string.IsNullOrEmpty(path))
                path = Path.Combine(Directory.GetParent(UnityEngine.Application.dataPath).FullName, "docs", "LOC_KEYS_STORY_TIER1_2026-11-22.csv");
            WriteTier1Csv(path);
            int rows = StoryDatabase.Tier1LocalizationEntries().Count();
            UnityEngine.Debug.Log("[STORY-EXPORT] rows=" + rows + " path=" + path);
#if UNITY_EDITOR
            if (UnityEngine.Application.isBatchMode) UnityEditor.EditorApplication.Exit(0);
#endif
        }

        private static string Csv(string value)
        {
            string safe = value ?? string.Empty;
            return "\"" + safe.Replace("\"", "\"\"") + "\"";
        }
    }
}
