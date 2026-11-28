using System.Collections.Generic;
using UnityEngine;

namespace MyriadOfDragons.Story
{
    /// <summary>MS-49: a two-choice prompt that follows a stage's pre-dialogue. Prompt and both options are the authored "Interaction prompt" of
    /// docs/CAMPAIGN_NARRATIVE_CH1_3_2026-08-23.md (the option labels are its two halves, verbatim). <see cref="sourcedIndex"/> is the option whose result the narrative
    /// doc actually authors (0 = A, 1 = B; ST-16 / D81); -1 = none. Only that option shows a result line; both options continue to the same next beat. Nothing is invented.</summary>
    public sealed class StoryChoice
    {
        public string prompt;
        public string optionA;
        public string optionB;
        public int sourcedIndex = -1;

        public string OptionText(int index) => index == 0 ? optionA : optionB;
    }

    /// <summary>MS-49: the Chapter 1 choices, stages 1-4 to 1-12 only (1-1 to 1-3 have none, D81). The result line of the sourced option is the first line of the
    /// stage's existing post-dialogue (it is the line that answers the choice: "You chose the ruins...", "You challenged it...", ...), so no text is duplicated here.</summary>
    public static class StoryChoiceTable
    {
        private static readonly Dictionary<string, StoryChoice> ByStage = new Dictionary<string, StoryChoice>
        {
            // MS-67 (docs/STORY_CH1_STAGES_1_3_CHOICES_2026-10-13.md incl. "CC12 review corrections"): stages 1-1 to 1-3 get FLAVOUR choices: a stance label, no prompt line,
            // no result after the pick (sourcedIndex -1) and no consequence wording. Both options lead to the same beat.
            { "1-1",  new StoryChoice { prompt = null, optionA = "Advance toward the patrol.", optionB = "Hold while the patrol bars passage.", sourcedIndex = -1 } },
            { "1-2",  new StoryChoice { prompt = null, optionA = "Face Kaelen's wyverns.", optionB = "Press toward the defended ridge.", sourcedIndex = -1 } },
            { "1-3",  new StoryChoice { prompt = null, optionA = "Approach Gorn at the citadel gates.", optionB = "Stand ready for Gorn's confrontation.", sourcedIndex = -1 } },
            { "1-4",  new StoryChoice { prompt = "Search the ruins or pursue fleeing soldiers?", optionA = "Search the ruins", optionB = "Pursue fleeing soldiers", sourcedIndex = 0 } },
            { "1-5",  new StoryChoice { prompt = "Hear her warning or challenge her authority?", optionA = "Hear her warning", optionB = "Challenge her authority", sourcedIndex = 1 } },
            { "1-6",  new StoryChoice { prompt = "Follow the raiders or protect the villages?", optionA = "Follow the raiders", optionB = "Protect the villages", sourcedIndex = 1 } },
            { "1-7",  new StoryChoice { prompt = "Trust Ione's vision or trust your scouts?", optionA = "Trust Ione's vision", optionB = "Trust your scouts", sourcedIndex = 1 } },
            { "1-8",  new StoryChoice { prompt = "Ask what she fears or demand her surrender?", optionA = "Ask what she fears", optionB = "Demand her surrender", sourcedIndex = 1 } },
            { "1-9",  new StoryChoice { prompt = "Evacuate the villages or strike the beacon immediately?", optionA = "Evacuate the villages", optionB = "Strike the beacon immediately", sourcedIndex = 1 } },
            { "1-10", new StoryChoice { prompt = "Bury the evidence or descend into the mountain?", optionA = "Bury the evidence", optionB = "Descend into the mountain", sourcedIndex = 1 } },
            { "1-11", new StoryChoice { prompt = "Fight beside Thaleia or keep Olympus out of the valley?", optionA = "Fight beside Thaleia", optionB = "Keep Olympus out of the valley", sourcedIndex = 1 } },
            { "1-12", new StoryChoice { prompt = "Break the banner or confront the voice beneath it?", optionA = "Break the banner", optionB = "Confront the voice beneath it", sourcedIndex = 0 } },
        };

        public const string PreSuffix = "_pre";
        public const string PostSuffix = "_post";

        // MS-67: ONE post-battle result line per stage, shown after a verified win (the post-dialogue is only played after one). 1-1 has none: its beat is already carried by
        // the existing pre-dialogue and the post-dialogue line "Fall back! The border is lost!".
        private static readonly Dictionary<string, string> PostResultByStage = new Dictionary<string, string>
        {
            { "1-2", "The ridge defence is broken; the advance continues." },
            { "1-3", "Gorn confronts the Sovereign, then falls." },
        };

        /// <summary>The post-battle result line for a post-dialogue sequence id ("1-2_post"), else null.</summary>
        public static string PostResultFor(string sequenceId)
        {
            if (string.IsNullOrEmpty(sequenceId) || !sequenceId.EndsWith(PostSuffix, System.StringComparison.Ordinal)) return null;
            string stage = sequenceId.Substring(0, sequenceId.Length - PostSuffix.Length);
            return PostResultByStage.TryGetValue(stage, out string line) ? line : null;
        }

        /// <summary>The stage id of a pre-dialogue sequence id ("1-4_pre" gives "1-4"), else null.</summary>
        public static string StageIdOfPre(string sequenceId) =>
            !string.IsNullOrEmpty(sequenceId) && sequenceId.EndsWith(PreSuffix, System.StringComparison.Ordinal)
                ? sequenceId.Substring(0, sequenceId.Length - PreSuffix.Length) : null;

        public static StoryChoice ForSequence(string sequenceId)
        {
            string stage = StageIdOfPre(sequenceId);
            return stage != null && ByStage.TryGetValue(stage, out StoryChoice c) ? c : null;
        }

        /// <summary>Attaches the stage's choice to its pre-dialogue sequence (idempotent).</summary>
        public static void EnsureAttached(StorySequence sequence)
        {
            if (sequence == null || sequence.choice != null) return;
            sequence.choice = ForSequence(sequence.sequenceId);
        }

        /// <summary>The line that answers the sourced option: the first line of the stage's post-dialogue, or null.</summary>
        public static DialogueLine SourcedResultFor(string preSequenceId)
        {
            string stage = StageIdOfPre(preSequenceId);
            StorySequence post = stage != null ? StoryDatabase.GetSequence(stage + "_post") : null;
            return post != null && post.lines != null && post.lines.Count > 0 ? post.lines[0] : null;
        }
    }

    /// <summary>MS-49: the choice flow as plain logic (no uGUI, no timing). One answer only; the sourced option yields its result line, the other yields none.</summary>
    public sealed class StoryChoiceState
    {
        public readonly StoryChoice Choice;
        private readonly DialogueLine _sourcedResult;

        public bool Answered { get; private set; }
        public int Selected { get; private set; } = -1;

        public StoryChoiceState(StoryChoice choice, DialogueLine sourcedResult)
        {
            Choice = choice;
            _sourcedResult = sourcedResult;
        }

        /// <summary>Records the answer (0 = A, 1 = B). Returns the result line to show, or null when there is none (the option has no authored result, or it was already answered).</summary>
        public DialogueLine Select(int index)
        {
            if (Answered || Choice == null || index < 0 || index > 1) return null;
            Answered = true;
            Selected = index;
            return index == Choice.sourcedIndex ? _sourcedResult : null;
        }
    }

    /// <summary>MS-49: the AUTO reading-time rule: a fixed pause plus a little per character, capped. Values are named and overridable.</summary>
    public static class StoryAutoPlay
    {
        public static float BaseSeconds = 1.5f;
        public static float PerCharSeconds = 0.035f;
        public static float MaxSeconds = 7f;

        public static float PauseSeconds(int charCount) =>
            Mathf.Min(MaxSeconds, BaseSeconds + Mathf.Max(0, charCount) * PerCharSeconds);
    }

    /// <summary>MS-49: the slow backdrop zoom. 1.0 at the start, growing linearly to <see cref="MaxScale"/> over <see cref="DriftSeconds"/>, then holding.</summary>
    public static class StoryMotion
    {
        public static float DriftSeconds = 24f;
        public static float MaxScale = 1.06f;

        public static float BackdropScale(float elapsedSeconds) =>
            1f + (MaxScale - 1f) * Mathf.Clamp01(DriftSeconds > 0f ? elapsedSeconds / DriftSeconds : 1f);
    }

    /// <summary>MS-49: hook points for short SFX stings. A clip at Resources/Audio/StoryStings/&lt;key&gt; plays if it exists; otherwise nothing happens (silent).
    /// <see cref="Requested"/> lets any audio system listen instead. Keys: story_line, story_choice, story_result.</summary>
    public static class StorySfx
    {
        public const string ResourceRoot = "Audio/StoryStings/";
        public static event System.Action<string> Requested;

        public static void Play(string key)
        {
            if (string.IsNullOrEmpty(key)) return;
            Requested?.Invoke(key);
            if (!Application.isPlaying) return;
            AudioClip clip = Resources.Load<AudioClip>(ResourceRoot + key);
            if (clip != null) AudioSource.PlayClipAtPoint(clip, Vector3.zero);
        }
    }
}
