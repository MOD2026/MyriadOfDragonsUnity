using NUnit.Framework;
using MyriadOfDragons.UI;

namespace MyriadOfDragons.Tests
{
    public sealed class AboutCreditsCopyTests
    {
        [Test]
        public void AboutCopyContainsVersionDisclosureNoticesFontsAndSupport()
        {
            string text = AboutCreditsCopy.Build("Myriad of Dragons", "0.1.0", "Unity Engine notices");
            StringAssert.Contains("0.1.0", text);
            StringAssert.Contains("AI tools", text);
            StringAssert.Contains("Unity Engine notices", text);
            StringAssert.Contains("Noto Sans", text);
            StringAssert.Contains("support@thebridged.co", text);
        }
    }
}
