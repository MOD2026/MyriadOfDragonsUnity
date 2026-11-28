using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    public sealed class QuestChainPanelTests
    {
        [Test]
        public void GettingStrongerRowsStayInsidePanel()
        {
            Assert.That(MyriadOfDragons.UI.QuestChainPanel.RowsDoNotOverlap(760f, 48f, 3), Is.True);
        }
    }
}
