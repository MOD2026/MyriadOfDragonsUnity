using System;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    public class AndroidReleaseSigningTests
    {
        [Test]
        public void MissingUploadVariable_ReturnsClearNonSecretError()
        {
            string[] names = { "MYRIAD_KEYSTORE", "MYRIAD_KEY_ALIAS", "MYRIAD_KEYSTORE_PASS", "MYRIAD_KEY_PASS" };
            string[] old = new string[names.Length];
            try
            {
                for (int i = 0; i < names.Length; i++) { old[i] = Environment.GetEnvironmentVariable(names[i]); Environment.SetEnvironmentVariable(names[i], null); }
                Type type = Type.GetType("MyriadOfDragons.Editor.AndroidReleaseBuild, Assembly-CSharp-Editor");
                Assert.IsNotNull(type, "AndroidReleaseBuild editor type must be available to the test runner.");
                string error = (string)type.GetMethod("GetUploadSigningConfigurationError").Invoke(null, null);
                StringAssert.Contains("MYRIAD_KEYSTORE", error);
                StringAssert.DoesNotContain("pass", error.ToLowerInvariant());
            }
            finally
            {
                for (int i = 0; i < names.Length; i++) Environment.SetEnvironmentVariable(names[i], old[i]);
            }
        }
    }
}
