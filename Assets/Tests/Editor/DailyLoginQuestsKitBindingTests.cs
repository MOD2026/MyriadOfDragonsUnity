using NUnit.Framework;
using MyriadOfDragons.UI;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    public class DailyLoginQuestsKitBindingTests
    {
        [Test]
        public void DailyQuests_UsesDistinctExistingQuestIcons()
        {
            Assert.IsNotNull(Resources.Load<Sprite>("UI/ActivitiesHub3DV1/pieces/Icon_Swords"));
            Assert.IsNotNull(Resources.Load<Sprite>("UI/CommandCircuit3DV1/pieces/Icon_Sword_Gold"));
            Assert.IsNotNull(Resources.Load<Sprite>("UI/DailyLogin3DV1/pieces/Row_Quest_Blank_Normal"));
            Assert.IsNotNull(Resources.Load<Sprite>(DailyLoginQuestsPresenter.QuestIconResourceForTests(MyriadOfDragons.Season.DailyLoginQuestKind.ClaimLogin)));
            Assert.IsNotNull(Resources.Load<Sprite>(DailyLoginQuestsPresenter.QuestIconResourceForTests(MyriadOfDragons.Season.DailyLoginQuestKind.WinMatches)));
        }

        [Test]
        public void DailyQuests_UsesCleanBackdropInsteadOfLegacyQuestBackdrop()
        {
            Assert.AreEqual("UI/PassKit/DailyLogin_Backdrop_Clean_1920x1080", DailyLoginQuestsPresenter.KitBackdropResource);
            Assert.IsNotNull(Resources.Load<Sprite>(DailyLoginQuestsPresenter.KitBackdropResource));
        }
    }
}
