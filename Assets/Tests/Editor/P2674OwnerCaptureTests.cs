using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    public sealed class P2674OwnerCaptureTests
    {
        [Test]
        public void P2674_Cards_Sacrifice_And_Deck_Captures()
        {
            var capture = new MockProofCapture();
            capture.SetUp();
            try
            {
                capture.Owner_Cards(1257, 707);
                capture.Owner_Cards(1920, 1080);
                capture.Owner_CardsSacrifice(1257, 707);
                capture.Owner_CardsSacrifice(1920, 1080);
                capture.Owner_Deck(1257, 707);
                capture.Owner_Deck(1920, 1080);
                capture.Owner_Formation(1257, 707);
                capture.Owner_Formation(1920, 1080);
            }
            finally
            {
                capture.TearDown();
            }
        }
    }
}
