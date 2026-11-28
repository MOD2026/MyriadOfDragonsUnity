using NUnit.Framework; using MyriadOfDragons.CloudCode.Mail;
namespace MyriadOfDragons.CloudCode.Mail.Tests;
public sealed class MailOperationsTests { [Test] public async Task DefaultStoreFailsClosed(){var r=await new UnavailableMailAuthorityStore().InboxAsync(null!,null!,new MailRequest{RequestId="r"},1);Assert.That(r.ErrorCode,Is.EqualTo("STORAGE_UNAVAILABLE"));Assert.That(r.Success,Is.False);} }
