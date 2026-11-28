using NUnit.Framework;
using MyriadOfDragons.Story;

public sealed class StoryRewriteContractTests
{
    private static readonly string[] Stages = { "1-1", "1-2", "1-3", "1-6", "1-9", "1-12", "2-4", "2-7", "2-21", "3-1", "3-30" };

    [Test]
    public void RewrittenLinesStayShortAndKeepSequenceShape()
    {
        foreach (string stage in Stages)
        {
            StorySequence pre = StoryDatabase.GetSequence(stage + "_pre");
            StorySequence post = StoryDatabase.GetSequence(stage + "_post");
            Assert.That(pre, Is.Not.Null, stage + " pre exists");
            Assert.That(post, Is.Not.Null, stage + " post exists");
            AssertLineLengths(pre);
            AssertLineLengths(post);
        }
    }

    private static void AssertLineLengths(StorySequence sequence)
    {
        foreach (DialogueLine line in sequence.lines)
            Assert.That(line.text.Length, Is.LessThanOrEqualTo(110), sequence.sequenceId + " line is too long");
    }
}
