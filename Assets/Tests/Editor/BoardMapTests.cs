using MyriadOfDragons.Battle;
using MyriadOfDragons.UI;
using NUnit.Framework;

public sealed class BoardMapTests
{
    [Test]
    public void LaneAndSlotIdentityIsPreservedWhileColumnMappingChanges()
    {
        Assert.AreEqual(2, BoardMap.ColumnFor(false, Lane.Front));
        Assert.AreEqual(1, BoardMap.ColumnFor(false, Lane.Middle));
        Assert.AreEqual(0, BoardMap.ColumnFor(false, Lane.Back));
        Assert.AreEqual(0, BoardMap.ColumnFor(true, Lane.Front));
        Assert.AreEqual(1, BoardMap.ColumnFor(true, Lane.Middle));
        Assert.AreEqual(2, BoardMap.ColumnFor(true, Lane.Back));
        Assert.AreEqual(2, BoardMap.SourceIndex(false, Lane.Front, 0));
        Assert.AreEqual(8, BoardMap.SourceIndex(false, Lane.Front, 2));
        Assert.AreEqual(0, BoardMap.SourceIndex(true, Lane.Front, 0));
        Assert.AreEqual(8, BoardMap.SourceIndex(true, Lane.Back, 2));
    }
}
