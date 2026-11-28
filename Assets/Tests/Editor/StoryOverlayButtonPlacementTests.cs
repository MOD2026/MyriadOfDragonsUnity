using MyriadOfDragons.Story;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-518 (QA row: story pre-battle dialogue, AUTO and SKIP sitting on the portrait): the AUTO and SKIP chips stand clear of both speaker portraits, of each other, inside the 48 px safe edge, and above the dialogue panel, at 1920x1080. Rects are read as fractions of the story canvas. Written, NOT run.</summary>
    public class StoryOverlayButtonPlacementTests
    {
        private StoryOverlayPresenter _overlay;

        [TearDown]
        public void TearDown()
        {
            if (_overlay != null) Object.DestroyImmediate(_overlay.gameObject);
            StoryOverlayPresenter.ResetTestHooks();
        }

        private static Rect OnReference(Transform canvas, string path)
        {
            var canvasRect = (RectTransform)canvas;
            var rt = (RectTransform)canvas.Find(path);
            var corners = new Vector3[4]; rt.GetWorldCorners(corners);
            Vector3 a = canvas.InverseTransformPoint(corners[0]), b = canvas.InverseTransformPoint(corners[2]);
            float w = Mathf.Max(1f, canvasRect.rect.width), h = Mathf.Max(1f, canvasRect.rect.height);
            float x0 = (a.x - canvasRect.rect.xMin) / w * 1920f, x1 = (b.x - canvasRect.rect.xMin) / w * 1920f;
            float y0 = (canvasRect.rect.yMax - b.y) / h * 1080f, y1 = (canvasRect.rect.yMax - a.y) / h * 1080f;
            return Rect.MinMaxRect(Mathf.Min(x0, x1), Mathf.Min(y0, y1), Mathf.Max(x0, x1), Mathf.Max(y0, y1));
        }

        [Test]
        public void AutoAndSkip_AreClearOfThePortraits_EachOther_AndTheSafeEdge()
        {
            var seq = new StorySequence("placement_test", "Placement");
            var speaker = new StorySpeaker("s1", "Captain Thorne", null);
            seq.lines.Add(new DialogueLine(speaker, "Hold the line."));
            _overlay = StoryOverlayPresenter.CreateForTests(seq, () => { });
            Transform canvas = _overlay.transform.Find("StoryCanvas");
            // CR-520: the chips and portraits are sized in 1920x1080 pixels; an EditMode canvas is as big as the Game view (the portrait read 1680 px wide, 3 x its 560), so the canvas is sized to the reference first, as the layout fixtures do
            ((RectTransform)canvas).sizeDelta = new Vector2(1920f, 1080f);
            UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)canvas);
            Rect skip = OnReference(canvas, "Btn_Skip"), auto = OnReference(canvas, "Btn_Auto");
            foreach (string portrait in new[] { "Portrait_Left", "Portrait_Right" })
            {
                Rect p = OnReference(canvas, portrait);
                Assert.IsFalse(skip.Overlaps(p), "SKIP " + skip + " is off " + portrait + " " + p);
                Assert.IsFalse(auto.Overlaps(p), "AUTO " + auto + " is off " + portrait + " " + p);
            }
            Assert.IsFalse(skip.Overlaps(auto), "AUTO and SKIP do not overlap each other");
            Assert.LessOrEqual(skip.xMax, 1920f - 48f + 0.5f, "SKIP is inside the 48 px safe edge");
            Assert.GreaterOrEqual(auto.xMin, 0f); Assert.GreaterOrEqual(skip.yMin, 0f);
            Assert.IsFalse(skip.Overlaps(OnReference(canvas, "DialoguePanel")), "SKIP is off the dialogue panel");
            Assert.IsFalse(auto.Overlaps(OnReference(canvas, "DialoguePanel")), "AUTO is off the dialogue panel");
        }
    }
}
