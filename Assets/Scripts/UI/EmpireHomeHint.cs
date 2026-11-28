using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// P2686: the one-time Home hint that replaces the old avatar guide's "what do I click". It uses the first-battle Arcane guide look
    /// (<see cref="TutorialCalloutView"/>: guide bust, soft speech bubble with a tail, a ring on the target) and points at STORY first, then BUILD.
    /// It is a hint, never a gate: the callout draws nothing that takes a tap, there is no blocker anywhere, and only two small buttons (NEXT / GOT IT and SKIP)
    /// exist. Shown once per install (a PlayerPrefs flag), gone for good after either button.
    /// </summary>
    public sealed class EmpireHomeHint : MonoBehaviour
    {
        public const string PrefKey = "mod.home.first_hint_seen";
        public const string RootName = "HomeHint", NextButtonName = "HomeHintNext", SkipButtonName = "HomeHintSkip";

        /// <summary>A test (or a capture of the first-time view) shows the hint whatever the player's flag says.</summary>
        public static bool ForceUnseenForTests;
        private static bool _dismissedThisSession;

        public static bool Seen => !ForceUnseenForTests && (_dismissedThisSession || PlayerPrefs.GetInt(PrefKey, 0) == 1);
        public static void ResetForTests() { ForceUnseenForTests = false; _dismissedThisSession = false; PlayerPrefs.DeleteKey(PrefKey); }

        private TutorialCalloutView _callout;
        private Button _next;
        private Text _nextLabel;
        private Rect[] _targets;
        private string[] _texts;
        private List<Rect> _keepClear;
        private int _step;
        private Vector2 _laidOutFor;

        public int StepForTests => _step;
        public TutorialCalloutView CalloutForTests => _callout;
        public Button NextButtonForTests => _next;

        /// <summary>Builds the hint under <paramref name="parent"/> (canvas pixels, top-left origin) when the player has not seen it. Returns null when it is not shown.</summary>
        public static EmpireHomeHint Attach(Transform parent, Font font, Rect story, Rect? build, List<Rect> keepClear)
        {
            if (Seen) return null;
            if (MyriadOfDragons.UI.GuidedTutorial.Ftue.InWindow) return null;      // the first-session tutorial already points at STORY
            var go = new GameObject(RootName, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform; rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            var hint = go.AddComponent<EmpireHomeHint>();
            hint._targets = build.HasValue ? new[] { story, build.Value } : new[] { story };
            hint._texts = new[]
            {
                StringTable.T("homehint.story", "Tap STORY to play your next battle."),
                StringTable.T("homehint.build", "Then tap BUILD to place or upgrade your buildings."),
            };
            hint._keepClear = keepClear ?? new List<Rect>();
            hint._callout = TutorialCalloutView.Create(go.transform, font);
            hint.BuildButtons(font);
            hint.ShowStep(0);
            Canvas.willRenderCanvases += hint.RelayoutIfResized;      // the design is 1920x1080; a wider window (20:9) stretches the Home, so the callout is re-placed when the canvas size is known or changes
            return hint;
        }

        private void BuildButtons(Font font)
        {
            _next = MakeButton("HomeHintNext", font, out _nextLabel);
            _next.onClick.AddListener(Advance);
            Text skipLabel;
            Button skip = MakeButton(SkipButtonName, font, out skipLabel);
            skip.gameObject.name = SkipButtonName;
            skipLabel.text = StringTable.T("homehint.skip", "SKIP");
            skip.onClick.AddListener(Dismiss);
        }

        private Button MakeButton(string name, Font font, out Text label)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(transform, false);
            var r = (RectTransform)go.transform; r.anchorMin = r.anchorMax = new Vector2(0f, 1f); r.pivot = new Vector2(0f, 1f); r.sizeDelta = new Vector2(170f, 52f);
            Image img = go.GetComponent<Image>(); img.color = new Color(0.10f, 0.14f, 0.22f, 0.96f); img.raycastTarget = true;
            var outline = go.AddComponent<Outline>(); outline.effectColor = new Color(0.95f, 0.78f, 0.34f, 0.9f); outline.effectDistance = new Vector2(2f, -2f);
            Button b = go.GetComponent<Button>(); b.targetGraphic = img; b.transition = Selectable.Transition.None;
            var lg = new GameObject("Label", typeof(RectTransform), typeof(Text)); lg.transform.SetParent(go.transform, false);
            var lr = (RectTransform)lg.transform; lr.anchorMin = Vector2.zero; lr.anchorMax = Vector2.one; lr.offsetMin = lr.offsetMax = Vector2.zero;
            label = lg.GetComponent<Text>(); label.font = font != null ? font : BodyFont.Regular(); label.fontSize = 24; label.fontStyle = FontStyle.Bold; label.alignment = TextAnchor.MiddleCenter;
            label.color = new Color(1f, 0.93f, 0.7f); label.raycastTarget = false; label.horizontalOverflow = HorizontalWrapMode.Overflow;
            return b;
        }

        private void OnDestroy() { Canvas.willRenderCanvases -= RelayoutIfResized; }

        private void RelayoutIfResized()
        {
            if (this == null || _callout == null) return;
            Vector2 size = ((RectTransform)transform).rect.size;
            if (size.x > 1f && size != _laidOutFor) ShowStep(_step);
        }

        /// <summary>A design-space (1920x1080) rect moved to the real canvas: its centre scales with the canvas, its size does not (a ring stays round).</summary>
        private static Rect ToCanvas(Rect r, Vector2 size) { Vector2 c = new Vector2(r.center.x * size.x / 1920f, r.center.y * size.y / 1080f); return new Rect(c.x - r.width * 0.5f, c.y - r.height * 0.5f, r.width, r.height); }

        private void ShowStep(int step)
        {
            _step = step;
            Vector2 size = ((RectTransform)transform).rect.size; if (size.x <= 1f || size.y <= 1f) size = new Vector2(1920f, 1080f);
            _laidOutFor = ((RectTransform)transform).rect.size;
            Rect target = ToCanvas(_targets[Mathf.Clamp(step, 0, _targets.Length - 1)], size);
            string text = _texts[Mathf.Clamp(step, 0, _texts.Length - 1)];
            Vector2 bubble = _callout.MeasureBubble(text);
            var keep = new List<Rect>(); foreach (Rect k in _keepClear) keep.Add(ToCanvas(k, size));
            CalloutPlacement placement = TutorialCalloutLayout.Place(target, bubble, TutorialCalloutView.AvatarBustSize, keep, new Rect(48f, 32f, size.x - 96f, size.y - 64f));
            _callout.Show(placement, target, text, false);
            bool last = step >= _targets.Length - 1;
            _nextLabel.text = last ? StringTable.T("homehint.got_it", "GOT IT") : StringTable.T("homehint.next", "NEXT");
            // the two buttons sit under the bubble, right aligned, inside the safe area
            Rect b = placement.Bubble;
            float y = Mathf.Min(b.yMax + 8f, size.y - 48f - 52f), xRight = Mathf.Min(b.xMax, size.x - 48f);
            ((RectTransform)_next.transform).anchoredPosition = new Vector2(xRight - 170f, -y);
            Transform skip = transform.Find(SkipButtonName);
            if (skip != null) ((RectTransform)skip).anchoredPosition = new Vector2(xRight - 170f - 12f - 170f, -y);
        }

        public void Advance()
        {
            if (_step >= _targets.Length - 1) { Dismiss(); return; }
            ShowStep(_step + 1);
        }

        /// <summary>Gone for good: the flag is stored (in a running game) and the hint is removed.</summary>
        public void Dismiss()
        {
            _dismissedThisSession = true;
            if (Application.isPlaying) { PlayerPrefs.SetInt(PrefKey, 1); PlayerPrefs.Save(); }
            TransientUiDestroy.Now(gameObject);
        }
    }
}
