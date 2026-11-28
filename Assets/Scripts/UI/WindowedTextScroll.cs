using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>MT-62: pure line-window maths for <see cref="WindowedTextScroll"/>.</summary>
    public static class TextWindow
    {
        /// <summary>The first line that can be shown so the window is still full: 0 when everything fits.</summary>
        public static int MaxFirst(int lineCount, int visible) => Mathf.Max(0, lineCount - Mathf.Max(1, visible));

        public static int ClampFirst(int first, int lineCount, int visible) => Mathf.Clamp(first, 0, MaxFirst(lineCount, visible));

        /// <summary>The character range of the lines first .. first + visible - 1, given the start character of every line and the full length.</summary>
        public static void Range(IList<int> lineStarts, int fullLength, int first, int visible, out int start, out int length)
        {
            int count = lineStarts == null ? 0 : lineStarts.Count;
            if (count == 0 || fullLength <= 0) { start = 0; length = Mathf.Max(0, fullLength); return; }
            first = ClampFirst(first, count, visible);
            int lastExclusive = first + Mathf.Max(1, visible);
            start = Mathf.Clamp(lineStarts[first], 0, fullLength);
            int end = lastExclusive >= count ? fullLength : Mathf.Clamp(lineStarts[lastExclusive], start, fullLength);
            length = end - start;
        }
    }

    /// <summary>A text that scrolls inside a fixed window by showing a range of its own lines, so the Text's rect always equals its viewport (it never grows past it). Mouse wheel and drag move it one line at a time.
    /// Put it on the Text; whatever text is set on it becomes the full text and starts at its first line.</summary>
    public sealed class WindowedTextScroll : MonoBehaviour, IScrollHandler, IBeginDragHandler, IDragHandler
    {
        public Text target;
        public float dragPixelsPerLine = 24f;
        private string _full = string.Empty, _shown = null;
        private int _first, _lineCount, _visible = 1;
        private float _drag;

        public int FirstLine => _first;
        public int LineCount => _lineCount;
        public int VisibleLines => _visible;
        public string FullText => _full;
        public bool CanScroll => _lineCount > _visible;

        private void Awake() { if (target == null) target = GetComponent<Text>(); }
        private void OnEnable() { _shown = null; }
        private void LateUpdate() { Refresh(); }

        /// <summary>Takes a changed text as the new full text and draws the window.</summary>
        public void Refresh()
        {
            if (target == null) return;
            if (_shown == null || target.text != _shown) { _full = target.text ?? string.Empty; _first = 0; }
            Render();
        }

        public void ScrollLines(int lines)
        {
            _first = TextWindow.ClampFirst(_first + lines, _lineCount, _visible);
            Render();
        }

        private void Render()
        {
            Rect rect = target.rectTransform.rect;
            if (rect.width <= 1f || rect.height <= 1f || string.IsNullOrEmpty(_full)) { _shown = _full; if (target.text != _shown) target.text = _shown; _lineCount = 0; _visible = 1; return; }
            TextGenerator tg = target.cachedTextGeneratorForLayout;
            TextGenerationSettings settings = target.GetGenerationSettings(new Vector2(rect.width, 10000f));
            tg.Populate(_full, settings);
            IList<UILineInfo> lines = tg.lines;
            _lineCount = lines.Count;
            int lineHeight = _lineCount > 0 && lines[0].height > 0 ? lines[0].height : Mathf.RoundToInt(target.fontSize * 1.2f);
            _visible = Mathf.Max(1, Mathf.FloorToInt(rect.height / Mathf.Max(1, lineHeight)));
            var starts = new List<int>(_lineCount);
            for (int i = 0; i < _lineCount; i++) starts.Add(lines[i].startCharIdx);
            _first = TextWindow.ClampFirst(_first, _lineCount, _visible);
            TextWindow.Range(starts, _full.Length, _first, _visible, out int start, out int length);
            _shown = _full.Substring(start, length).TrimEnd('\n', ' ');
            if (target.text != _shown) target.text = _shown;
        }

        public void OnScroll(PointerEventData e) { ScrollLines(e.scrollDelta.y > 0f ? -1 : 1); }
        public void OnBeginDrag(PointerEventData e) { _drag = 0f; }
        public void OnDrag(PointerEventData e)
        {
            _drag += -e.delta.y;      // dragging up moves the text up: later lines appear
            int lines = (int)(_drag / Mathf.Max(8f, dragPixelsPerLine));
            if (lines != 0) { _drag -= lines * dragPixelsPerLine; ScrollLines(lines); }
        }
    }
}
