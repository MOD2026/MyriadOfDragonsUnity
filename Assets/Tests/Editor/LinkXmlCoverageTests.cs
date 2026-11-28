using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Xml.Linq;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>MT-123: every [Serializable] data type the game owns (the JsonUtility save, cloud, receipt, consent, telemetry and server-response models) is covered by Assets/link.xml, so a stripped release player
    /// cannot lose a field or a whole type. A new model in an already-kept namespace is covered automatically; a new model in a presenter namespace must be added to link.xml (or this test lists it).</summary>
    public class LinkXmlCoverageTests
    {
        private static XElement RuntimeAssembly()
        {
            string path = Path.Combine(Path.GetDirectoryName(Application.dataPath), "Assets", "link.xml");
            Assert.IsTrue(File.Exists(path), "Assets/link.xml exists");
            XElement asm = XDocument.Load(path).Root.Elements("assembly").FirstOrDefault(a => (string)a.Attribute("fullname") == "MyriadOfDragons.Runtime");
            Assert.IsNotNull(asm, "link.xml keeps the MyriadOfDragons.Runtime assembly entries");
            return asm;
        }

        [Test]
        public void EverySerializableGameType_IsCoveredByLinkXml()
        {
            XElement asm = RuntimeAssembly();
            var entries = asm.Elements("type").Select(t => (string)t.Attribute("fullname")).ToList();
            Assembly runtime = typeof(MyriadOfDragons.Save.PlayerProfile).Assembly;
            Assert.AreEqual("MyriadOfDragons.Runtime", runtime.GetName().Name);

            var uncovered = runtime.GetTypes()
                .Where(t => t.IsDefined(typeof(SerializableAttribute), false) && !t.IsEnum && !typeof(Delegate).IsAssignableFrom(t) && !t.Name.StartsWith("<"))
                .Where(t => !t.IsDefined(typeof(System.Runtime.CompilerServices.CompilerGeneratedAttribute), false))
                .Select(t => t.FullName.Replace('+', '/'))
                .Where(name => !Covered(name, entries))
                .OrderBy(n => n).ToList();
            Assert.AreEqual(0, uncovered.Count, "[Serializable] types not covered by Assets/link.xml: " + string.Join(", ", uncovered.Take(40)));
        }

        [Test]
        public void ThePackageAssembliesTheGameReachesAtRuntime_AreKeptWhole()
        {
            string path = Path.Combine(Path.GetDirectoryName(Application.dataPath), "Assets", "link.xml");
            var kept = XDocument.Load(path).Root.Elements("assembly").Where(a => (string)a.Attribute("preserve") == "all").Select(a => (string)a.Attribute("fullname")).ToList();
            foreach (string name in new[] { "Unity.Purchasing", "Unity.Services.Authentication", "Unity.Services.CloudSave", "Unity.Services.CloudCode", "Unity.Services.CloudDiagnostics", "Unity.Services.Core", "glTFast", "Ktx", "Unity.Notifications.Android" })
                Assert.Contains(name, kept, name + " is kept whole");
            // every assembly name in link.xml is a real assembly in this project (a misspelt name would silently keep nothing)
            var known = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetName().Name).ToHashSet();
            var unknown = kept.Where(n => !known.Contains(n)).ToList();
            Assert.AreEqual(0, unknown.Count, "link.xml names assemblies that are not loaded in this project: " + string.Join(", ", unknown));
        }

        [Test]
        public void ManagedStripping_IsSetExplicitly_ToMinimal_ByEveryAndroidReleaseBuildMethod()
        {
            // the build script lives in the Editor assembly, which the test assembly cannot reference: read its source
            string src = File.ReadAllText(Path.Combine(Path.GetDirectoryName(Application.dataPath), "Assets", "Editor", "AndroidReleaseBuild.cs"));
            StringAssert.Contains("SetManagedStrippingLevel(UnityEditor.Build.NamedBuildTarget.Android, level)", src);
            StringAssert.Contains(": ManagedStrippingLevel.Minimal;", src, "Minimal is the default level");
            foreach (string method in new[] { "BuildReleaseApk()", "BuildMeasureAab()", "BuildPhoneCheckApk()" })
            {
                int at = src.IndexOf("public static void " + method, StringComparison.Ordinal);
                Assert.Greater(at, 0, method);
                StringAssert.Contains("ApplyManagedStripping();", src.Substring(at, 200), method + " applies the stripping level first");
            }
        }

        private static bool Covered(string fullName, System.Collections.Generic.List<string> entries)
        {
            foreach (string e in entries)
            {
                if (e == fullName) return true;
                if (e.EndsWith(".*") && fullName.StartsWith(e.Substring(0, e.Length - 1), StringComparison.Ordinal)) return true;
            }
            // a nested type is kept by its outer type's entry only when listed explicitly; no implicit cover
            return false;
        }
    }
}
