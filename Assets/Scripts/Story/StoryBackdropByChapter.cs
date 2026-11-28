using System.Text.RegularExpressions;
using UnityEngine;

namespace MyriadOfDragons.Story
{
    /// <summary>MS-32 / decision D52: the Story overlay uses a backdrop that matches the chapter (Stage 1-1 is the Orc volcanic mountain path, not the teal throne hall).
    /// Chapter number -> Resources path. Chapter 1 uses a crop of the approved clean Campaign map (its volcanic region) until the UI-free chapter backdrops (UX-30) land:
    /// a file at the path of another chapter below (or a replacement for Chapter 1's) is all that is needed. Anything without an asset, and the prologue, falls back to the
    /// approved tutorial_story_overlay_v2 backdrop.</summary>
    public static class StoryBackdropByChapter
    {
        public const string FallbackPath = "UI/RevampV2Approved/TutorialStoryOverlay/tutorial_story_overlay_v2";

        /// <summary>Chapter number (1-based) to Resources path (no extension). A path whose asset does not exist falls back automatically.</summary>
        public static string PathForChapter(int chapter)
        {
            switch (chapter)
            {
                case 1: return "UI/StoryBackdrops/UX37_CH1_Stage1_OrcVolcanicPath_1920x1080";
                case 2: return "UI/StoryBackdrops/UX37_CH2_AshesOfBoiotia_1920x1080";
                default: return "UI/StoryBackdrops/UX37_CH2_AshesOfBoiotia_1920x1080"; // nearest approved stage plate until chapter-specific art lands
            }
        }

        public static string PathForSequence(string sequenceId)
        {
            if (!string.IsNullOrEmpty(sequenceId) && sequenceId.StartsWith("1-2", System.StringComparison.OrdinalIgnoreCase))
                return "UI/StoryBackdrops/UX37_CH1_Stage2_StrongholdGate_1920x1080";
            int chapter = ChapterOf(sequenceId);
            if (chapter >= 3 && chapter <= 18)      // CR-292: the chapter's three locations by stage group (the same files the Battle screen uses)
            {
                Match sm = Regex.Match(sequenceId, @"^\d+-(\d+)_");
                string loc = sm.Success ? MyriadOfDragons.UI.BattleArenaV3View.LocationArtFor(chapter + "-" + sm.Groups[1].Value) : null;
                if (loc != null) return loc;
            }
            return PathForChapter(chapter);
        }

        /// <summary>The chapter of a stage sequence id ("1-1_pre", "12-7_post"); 0 for anything else (for example "intro_prologue").</summary>
        public static int ChapterOf(string sequenceId)
        {
            if (string.IsNullOrEmpty(sequenceId)) return 0;
            Match m = Regex.Match(sequenceId, @"^(\d+)-\d+_");
            return m.Success && int.TryParse(m.Groups[1].Value, out int c) ? c : 0;
        }

        /// <summary>The backdrop sprite for a sequence and its resource path; falls back to the approved tutorial overlay.</summary>
        public static Sprite Resolve(string sequenceId, out string resourcePath)
        {
            int chapter = ChapterOf(sequenceId);
            if (chapter > 0)
            {
                string path = PathForSequence(sequenceId);
                Sprite sp = Resources.Load<Sprite>(path);
                if (sp != null) { resourcePath = path; return sp; }
            }
            resourcePath = FallbackPath;
            return Resources.Load<Sprite>(FallbackPath);
        }
    }
}
