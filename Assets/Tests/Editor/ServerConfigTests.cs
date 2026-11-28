using MyriadOfDragons.Metagame;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>MT-55 step 2: server_config.json is the one place for endpoints and environment ids, placeholders only, and it fails closed. Compile-checked only; NOT RUN.</summary>
    public class ServerConfigTests
    {
        [TearDown] public void TearDown() { ServerConfig.SetForTests(null); }

        [Test]
        public void TheShippedFile_IsPlaceholdersOnly()
        {
            var asset = Resources.Load<TextAsset>(ServerConfig.ConfigResource);
            Assert.IsNotNull(asset);
            ServerConfig.Values v = ServerConfig.Parse(asset.text);
            Assert.AreEqual(string.Empty, v.unityProjectId);
            Assert.AreEqual(string.Empty, v.unityEnvironmentId);
            Assert.AreEqual(string.Empty, v.cloudRunBaseUrl);
            StringAssert.DoesNotContain("secret", asset.text.ToLowerInvariant().Replace("never put a secret here", string.Empty));
            StringAssert.DoesNotContain("key", asset.text.ToLowerInvariant());
        }

        [Test]
        public void MissingOrBrokenInput_FailsClosed()
        {
            foreach (string bad in new[] { null, string.Empty, "  ", "not json", "[1,2]" })
            {
                ServerConfig.Values v = ServerConfig.Parse(bad);
                Assert.AreEqual("none", v.environment);
                Assert.AreEqual(string.Empty, v.cloudRunBaseUrl);
            }
        }

        [Test]
        public void OnlyAnHttpsAddress_IsEverUsed()
        {
            Assert.AreEqual(string.Empty, ServerConfig.Parse("{\"cloudRunBaseUrl\":\"http://example.invalid\"}").cloudRunBaseUrl);
            Assert.AreEqual("https://example.invalid", ServerConfig.Parse("{\"cloudRunBaseUrl\":\"https://example.invalid/\"}").cloudRunBaseUrl);
            ServerConfig.SetForTests(ServerConfig.Parse("{\"cloudRunBaseUrl\":\"https://example.invalid\",\"unityProjectId\":\"p\",\"unityEnvironmentId\":\"e\"}"));
            Assert.IsTrue(ServerConfig.CloudRunConfigured);
            Assert.IsTrue(ServerConfig.UnityEnvironmentConfigured);
            ServerConfig.SetForTests(ServerConfig.Closed());
            Assert.IsFalse(ServerConfig.CloudRunConfigured);
        }
    }
}
