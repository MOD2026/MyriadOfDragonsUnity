using MyriadOfDragons.UI;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>MT-62: the line-window maths behind WindowedTextScroll. Compile-checked only; NOT RUN.</summary>
    public class TextWindowTests
    {
        private static readonly int[] Starts = { 0, 10, 25, 40 };

        [Test]
        public void TheRange_IsTheVisibleLines()
        {
            TextWindow.Range(Starts, 55, 1, 2, out int start, out int length);
            Assert.AreEqual(10, start);
            Assert.AreEqual(30, length, "lines 1 and 2: characters 10 to 40");
        }

        [Test]
        public void TheLastWindow_EndsAtTheEndOfTheText()
        {
            TextWindow.Range(Starts, 55, 2, 2, out int start, out int length);
            Assert.AreEqual(25, start);
            Assert.AreEqual(30, length);
        }

        [Test]
        public void TheFirstLine_IsClampedSoTheWindowStaysFull()
        {
            Assert.AreEqual(0, TextWindow.ClampFirst(-3, 4, 2));
            Assert.AreEqual(2, TextWindow.ClampFirst(9, 4, 2));
            Assert.AreEqual(0, TextWindow.MaxFirst(2, 5), "everything fits");
            TextWindow.Range(Starts, 55, 99, 2, out int start, out _);
            Assert.AreEqual(25, start);
        }

        [Test]
        public void AShortText_ShowsWhole_AndEmptyInputIsSafe()
        {
            TextWindow.Range(new[] { 0, 12 }, 20, 0, 5, out int start, out int length);
            Assert.AreEqual(0, start);
            Assert.AreEqual(20, length);
            TextWindow.Range(null, 0, 0, 3, out start, out length);
            Assert.AreEqual(0, start);
            Assert.AreEqual(0, length);
        }
    }
}
