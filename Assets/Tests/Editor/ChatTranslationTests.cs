using System.Collections.Generic;
using System.Threading.Tasks;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Realm;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>Order 3: the Chat language setting drives the chat translation request. Compile-checked only; NOT RUN (no-test-runs order).</summary>
    public class ChatTranslationTests
    {
        private sealed class Spy : IChatTranslator
        {
            public string Text, Target;
            public Task<string> TranslateAsync(string text, string targetLanguage) { Text = text; Target = targetLanguage; return Task.FromResult("translated: " + text); }
        }

        [SetUp]
        public void SetUp()
        {
            PlayerPrefs.DeleteKey("mod.chat.language");
            StringTable.Clear();
        }

        [TearDown]
        public void TearDown()
        {
            PlayerPrefs.DeleteKey("mod.chat.language");
            ChatTranslation.SetTranslatorForTests(null);
            RealmCloudCode.TransportForTests = null;
            ReleaseFlags.SetSnapshotForTests(null);
            StringTable.Clear();
        }

        [Test]
        public void WithNoChatLanguage_TheTargetIsTheGameLanguage()
        {
            StringTable.Choose("de");
            Assert.AreEqual(StringTable.Current, ChatTranslation.TargetLanguage());
        }

        [Test]
        public void TheChatLanguage_WinsOverTheGameLanguage()
        {
            StringTable.Choose("de");
            ChatLanguagePref.Code = "ja";
            Assert.AreEqual("ja", ChatTranslation.TargetLanguage());
        }

        [Test]
        public async Task TheRequest_CarriesTheChosenChatLanguage()
        {
            var spy = new Spy();
            ChatTranslation.SetTranslatorForTests(spy);
            ChatLanguagePref.Code = "ko";
            string result = await ChatTranslation.TranslateAsync("hello there");
            Assert.AreEqual("ko", spy.Target);
            Assert.AreEqual("hello there", spy.Text);
            Assert.AreEqual("translated: hello there", result);
        }

        [Test]
        public async Task ChangingTheSetting_ChangesTheNextRequest()
        {
            var spy = new Spy();
            ChatTranslation.SetTranslatorForTests(spy);
            ChatLanguagePref.Code = "ja";
            await ChatTranslation.TranslateAsync("a");
            Assert.AreEqual("ja", spy.Target);
            ChatLanguagePref.Code = "pt-BR";
            await ChatTranslation.TranslateAsync("b");
            Assert.AreEqual("pt-BR", spy.Target);
        }

        [Test]
        public async Task AnEmptyMessage_IsNotSent()
        {
            var spy = new Spy();
            ChatTranslation.SetTranslatorForTests(spy);
            Assert.IsNull(await ChatTranslation.TranslateAsync("  "));
            Assert.IsNull(spy.Target);
        }

        [Test]
        public void TheWireBody_HasTheTextAndTheTarget_AndNoAccountData()
        {
            Dictionary<string, object> body = ChatTranslation.BuildRequest("hi", "es-419");
            CollectionAssert.AreEquivalent(new[] { "text", "targetLanguage" }, body.Keys);
            Assert.AreEqual("es-419", body["targetLanguage"]);
        }

        [Test]
        public async Task TheCloudTranslator_CallsChatTranslate_WithTheTarget_AndReturnsNullWhenItDoesNotAnswer()
        {
            ReleaseFlags.SetSnapshotForTests(ReleaseFlags.Defaults(true));
            string endpoint = null; Dictionary<string, object> sent = null;
            RealmCloudCode.TransportForTests = (e, r) => { endpoint = e; sent = r; return Task.FromResult<object>(null); };
            string result = await new CloudChatTranslator().TranslateAsync("good game", "de");
            Assert.AreEqual("ChatTranslate", endpoint);
            Assert.AreEqual("de", sent["targetLanguage"]);
            Assert.IsNull(result, "no answer, no translation shown");
        }

        [Test]
        public void ChatTranslate_IsGatedByTheChatFlag()
        {
            Assert.AreEqual(ReleaseFlags.Module.Chat, RealmCloudCode.ModuleOf("ChatTranslate"));
        }

        [Test]
        public async Task TheDemoTranslator_ShowsWhichLanguageWasAsked()
        {
            string result = await new DemoChatTranslator().TranslateAsync("hello", "ja");
            StringAssert.Contains("ja", result);
            StringAssert.Contains("hello", result);
        }
    }
}
