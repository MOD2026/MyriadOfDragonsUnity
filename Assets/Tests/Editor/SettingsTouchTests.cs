using NUnit.Framework;
using MyriadOfDragons.UI;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    public sealed class SettingsTouchTests
    {
        [Test]
        public void ToggleSectionPitch_UsesPhoneSpacing_AndPreservesWindowsSpacing()
        {
            Assert.AreEqual(130f, SettingsPresenter.ToggleSectionPitch(true, 1080f, 420f));
            Assert.AreEqual(76f, SettingsPresenter.ToggleSectionPitch(false, 1080f, 96f));
            Assert.LessOrEqual(304f + (4f * 130f) + 64f, 1038.5f, "Audio content must remain inside the Settings panel on phones.");
        }

        [Test]
        public void Toggle_ExpandedHitReachesMobileFloor_WithoutOverlappingRowLabel()
        {
            float min = MyriadOfDragons.UI.TouchTarget.MinForScreen(true, 1080f, 420f);
            float pitch = SettingsPresenter.ToggleSectionPitch(true, 1080f, 420f);
            float cappedHeight = Mathf.Min(min, pitch - 4f);
            Rect toggle = new Rect(1410f, 100f, 117f, 56f);
            Rect label = new Rect(1534f, 100f, 60f, 56f);
            Vector4 padding = MyriadOfDragons.UI.TouchTarget.PaddingFor(toggle.width, toggle.height, min);
            Rect expanded = new Rect(toggle.x + padding.x, toggle.y + padding.y,
                toggle.width - padding.x - padding.z, cappedHeight);

            Assert.GreaterOrEqual(expanded.width, min);
            Assert.AreEqual(cappedHeight, expanded.height);
            Rect nextRow = new Rect(expanded.x, expanded.y + pitch, expanded.width, expanded.height);
            Assert.IsFalse(expanded.Overlaps(label), "The expanded toggle hit area must not cover the ON/OFF label.");
            Assert.IsFalse(expanded.Overlaps(nextRow), "Phone toggle rows must not overlap vertically.");

            float windowsPitch = SettingsPresenter.ToggleSectionPitch(false, 1080f, 96f);
            Assert.AreEqual(76f, windowsPitch);
            Assert.AreEqual(72f, Mathf.Min(MyriadOfDragons.UI.TouchTarget.MinForScreen(false, 1080f, 96f), windowsPitch - 4f));
        }
    }
}
