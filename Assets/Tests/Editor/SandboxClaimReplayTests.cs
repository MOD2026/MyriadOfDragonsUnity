using NUnit.Framework;
using MyriadOfDragons.Metagame;

public sealed class SandboxClaimReplayTests
{
    [Test]
    public void PersistentSandboxLedgerRejectsDailyLoginAndMailReplayAfterStateReset()
    {
        LocalSandboxState state = new LocalSandboxState();
        state.RecordDailyLoginClaim("2026-11-18");
        state.RecordMailAttachmentClaim("demo-att-1");
        LocalSandboxState reloaded = LocalSandboxState.Load();
        Assert.IsTrue(reloaded.HasDailyLoginClaim("2026-11-18"), "A reloaded sandbox state retains the login ledger.");
        Assert.IsTrue(reloaded.HasMailAttachmentClaim("demo-att-1"), "A reloaded sandbox state retains the mail ledger.");
    }
}
