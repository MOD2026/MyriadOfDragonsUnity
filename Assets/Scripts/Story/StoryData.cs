using System;
using System.Collections.Generic;

namespace MyriadOfDragons.Story
{
    public enum SpeakerPosition
    {
        Left,
        Right
    }

    [Serializable]
    public class StorySpeaker
    {
        public string speakerId;
        public string displayName;
        public string localizationKey;
        public string portraitPath;
        public SpeakerPosition position;

        public StorySpeaker(string id, string name, string portrait, SpeakerPosition pos = SpeakerPosition.Left)
        {
            this.speakerId = id;
            this.displayName = name;
            this.portraitPath = portrait;
            this.position = pos;
        }
    }

    [Serializable]
    public class DialogueLine
    {
        public StorySpeaker speaker;
        public string text;
        public string localizationKey;
        public string speakerLocalizationKey;
        /// <summary>MS-67: a narration line (the post-battle result line of stages 1-2 and 1-3): no speaker is named for it.</summary>
        public bool narration;

        public DialogueLine(StorySpeaker speaker, string text)
        {
            this.speaker = speaker;
            this.text = text;
        }
    }

    [Serializable]
    public class StorySequence
    {
        public string sequenceId;
        public string title;
        public string localizationKey;
        public List<DialogueLine> lines = new List<DialogueLine>();
        /// <summary>MS-49: the two-choice prompt that follows a stage's pre-dialogue (stages 1-4 to 1-12 only); null elsewhere.</summary>
        public StoryChoice choice;

        public StorySequence(string id, string title)
        {
            this.sequenceId = id;
            this.title = title;
        }
    }
}
