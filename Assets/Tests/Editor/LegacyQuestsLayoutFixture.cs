using MyriadOfDragons.UI;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>MT-69: Daily Login and Quests is a popup now (<see cref="DailyLoginQuestsPresenter.PopupLayout"/>). The many tests written against the earlier full-page layout keep that layout; the popup has its own tests, which switch the popup on for themselves.</summary>
    [SetUpFixture]
    public class LegacyQuestsLayoutFixture
    {
        [OneTimeSetUp] public void UseTheFullPageLayout() { DailyLoginQuestsPresenter.PopupLayout = false; }
        [OneTimeTearDown] public void Restore() { DailyLoginQuestsPresenter.PopupLayout = true; }
    }
}
