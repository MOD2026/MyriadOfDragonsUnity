using System.IO;
using MyriadOfDragons.Save;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-284 (compile-only): receipts survive a restart, stay per slot, and a corrupt file is ignored.</summary>
    public class PackReceiptStoreTests
    {
        private string _dir;
        [SetUp] public void SetUp() { _dir = Path.Combine(Path.GetTempPath(), "MyriadOfDragonsReceipts_" + System.Guid.NewGuid().ToString("N")); Directory.CreateDirectory(_dir); SaveSystem.OverrideRootDirectoryForTests(_dir); SaveSystem.ResetCurrentProfileForTests(); PackReceiptStore.ResetMemory(); }
        [TearDown] public void TearDown() { SaveSystem.ClearRootDirectoryOverride(); SaveSystem.ResetCurrentProfileForTests(); PackReceiptStore.ResetMemory(); try { Directory.Delete(_dir, true); } catch (IOException) { } }

        private static PackReceiptResult Sample(string id) { var r = new PackReceiptResult { Success = true, ReceiptId = id, SkuId = "pack_single_sigil", GemsSpent = 150 }; r.Draws.Add(new ResolvedPackDraw { CardId = "warrior", Rarity = 3 }); return r; }

        [Test]
        public void SecondProcessStart_ReplaysTheCachedReceipt()
        {
            PackReceiptStore.Commit(Sample("r1"));
            PackReceiptStore.ResetMemory();      // a new process: nothing in memory, the file is read
            Assert.IsTrue(PackReceiptStore.TryGet("r1", out PackReceiptResult back));
            Assert.AreEqual("warrior", back.Draws[0].CardId); Assert.AreEqual(150, back.GemsSpent);
        }

        [Test]
        public void AnotherAccountSlot_DoesNotSeeTheReceipt()
        {
            AccountSaveSlots.ActivateForAccount("account-a", "test");
            PackReceiptStore.Commit(Sample("r2"));
            AccountSaveSlots.ActivateForAccount("account-b", "test");
            Assert.IsFalse(PackReceiptStore.TryGet("r2", out _));
        }

        [Test]
        public void CorruptFile_IsIgnored()
        {
            File.WriteAllText(ActiveSlotPaths.FileIn(PackReceiptStore.FileName), "{not json");
            PackReceiptStore.ResetMemory();
            Assert.DoesNotThrow(() => PackReceiptStore.TryGet("x", out _));
            Assert.IsFalse(PackReceiptStore.TryGet("x", out _));
        }
    }
}
