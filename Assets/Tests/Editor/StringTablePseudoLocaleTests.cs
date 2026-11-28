using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    public sealed class StringTablePseudoLocaleTests
    {
        [Test]
        public void PseudoText_PreservesPlaceholdersAndRichTextTags()
        {
            string sourceText = "Deal <b>{0}</b> damage";
            string transformedText = MyriadOfDragons.UI.StringTable.PseudoText(sourceText);
            StringAssert.Contains("<b>", transformedText);
            StringAssert.Contains("</b>", transformedText);
            StringAssert.Contains("{0}", transformedText);
            Assert.IsTrue(transformedText.StartsWith("[! ") && transformedText.EndsWith(" !]"));
        }

        [Test]
        public void PseudoText_IsAboutThirtyFivePercentLongerPlusMarkers()
        {
            string sourceText = "RECOMMENDED FORMATION";
            string transformedText = MyriadOfDragons.UI.StringTable.PseudoText(sourceText);
            int expectedExtraCharacters = (int)System.Math.Ceiling(sourceText.Length * 0.35d);
            int markerCharacters = 6;
            Assert.AreEqual(sourceText.Length + expectedExtraCharacters + markerCharacters, transformedText.Length);
        }

        [Test]
        public void PseudoText_EmptyStringStaysEmpty()
        {
            string sourceText = string.Empty;
            string transformedText = MyriadOfDragons.UI.StringTable.PseudoText(sourceText);
            Assert.AreEqual(string.Empty, transformedText);
        }

        [Test]
        public void PseudoText_IsIdempotentWhenCalledTwice()
        {
            string sourceText = "Claim reward";
            string onceText = MyriadOfDragons.UI.StringTable.PseudoText(sourceText);
            string twiceText = MyriadOfDragons.UI.StringTable.PseudoText(onceText);
            Assert.AreEqual(onceText, twiceText, "a marked pseudo-locale string is not expanded again");
        }
    }
}
