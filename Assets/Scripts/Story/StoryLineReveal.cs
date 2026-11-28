using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace MyriadOfDragons.Story
{
    /// <summary>MS-42 (D65): progressive reveal of one existing Story line. Plain logic, no MonoBehaviour: the overlay only supplies the clock (Tick).
    /// The reveal counts user-perceived characters (text elements), so a base letter is never shown without its combining marks and a surrogate pair /
    /// emoji is never split; rich-text tags such as &lt;b&gt; are zero-width and never counted.</summary>
    public sealed class StoryLineReveal
    {
        /// <summary>Reveal speed in characters per second (the one timing value MS-42 picks; overridable, e.g. by a test or a later setting).</summary>
        public static float CharsPerSecond = 40f;

        /// <summary>Seconds of the optional portrait entrance (fade and a short slide). Never blocks reading or advancing.</summary>
        public static float PortraitEntranceSeconds = 0.5f;

        private readonly string _text;
        private readonly int[] _ends; // exclusive end index in _text of each revealable character
        private float _shown;

        public StoryLineReveal(string text)
        {
            _text = text ?? string.Empty;
            _ends = Segment(_text);
        }

        public int Count => _ends.Length;
        public int ShownCount => Mathf.Min(_ends.Length, Mathf.Max(0, (int)_shown));
        public bool IsComplete => ShownCount >= _ends.Length;
        public string FullText => _text;

        public string VisibleText
        {
            get
            {
                if (IsComplete) return _text;
                int n = ShownCount;
                return n <= 0 ? string.Empty : _text.Substring(0, _ends[n - 1]);
            }
        }

        public void Tick(float deltaSeconds)
        {
            if (deltaSeconds > 0f) _shown += deltaSeconds * Mathf.Max(0f, CharsPerSecond);
        }

        /// <summary>Shows the whole line at once (the first tap).</summary>
        public void Complete() => _shown = _ends.Length;

        /// <summary>0..1 eased progress of an entrance that has run for <paramref name="elapsed"/> seconds.</summary>
        public static float EntranceProgress(float elapsed, float duration)
        {
            if (duration <= 0f) return 1f;
            float t = Mathf.Clamp01(elapsed / duration);
            return t * t * (3f - 2f * t);
        }

        private static int[] Segment(string text)
        {
            var ends = new List<int>(text.Length);
            int i = 0;
            while (i < text.Length)
            {
                int tag = TagLength(text, i);
                if (tag > 0) { i += tag; continue; }
                int runEnd = i;
                while (runEnd < text.Length && TagLength(text, runEnd) == 0) runEnd++;
                string run = text.Substring(i, runEnd - i);
                TextElementEnumerator e = StringInfo.GetTextElementEnumerator(run);
                while (e.MoveNext()) ends.Add(i + e.ElementIndex + e.GetTextElement().Length);
                i = runEnd;
            }
            return ends.ToArray();
        }

        /// <summary>Length of a rich-text tag starting at <paramref name="start"/> (b, /b, color=#fff in angle brackets), else 0.</summary>
        private static int TagLength(string text, int start)
        {
            if (text[start] != '<' || start + 1 >= text.Length) return 0;
            char next = text[start + 1];
            if (!(char.IsLetter(next) || next == '/')) return 0;
            int close = text.IndexOf('>', start + 1);
            return close < 0 ? 0 : close - start + 1;
        }
    }
}
