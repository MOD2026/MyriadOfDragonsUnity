using NUnit.Framework;
using UnityEngine;
using MyriadOfDragons.UI;

namespace MyriadOfDragons.Tests
{
    public sealed class Wh283FirstTenMinutesLayoutTests
    {
        [Test]
        public void Settings_FirstRowsClearFrame_AndRowsDoNotOverlap()
        {
            Assert.Greater(SettingsPresenter.FirstContentRowTopForTests,
                SettingsPresenter.FrameInnerTopForTests + 24f);
            Assert.IsTrue(SettingsPresenter.RowsDoNotOverlapForTests(
                SettingsPresenter.FirstContentRowTopForTests,
                SettingsPresenter.ContentRowHeightForTests,
                SettingsPresenter.FirstContentRowTopForTests + SettingsPresenter.ContentRowPitchForTests,
                SettingsPresenter.ContentRowHeightForTests));
        }

        [Test]
        public void BattlePass_LabelsStayInsideTheirPlates()
        {
            Rect plate = new Rect(0f, 0f, 340f, 126f);
            Rect label = new Rect(12f, 12f, 316f, 102f);
            Assert.IsTrue(BattlePassPresenter.LabelRectInsidePlateForTests(label, plate, 12f));
        }
    }
}
