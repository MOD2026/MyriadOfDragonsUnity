using System.IO;
using MyriadOfDragons.Showcase;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-489: the autopilot's command line, and that the assembly only exists in development builds. Not compiled or run here.</summary>
    public class AutopilotArgsTests
    {
        private const string Exe = @"C:\cap";

        [Test]
        public void NoFlag_MeansOff()
        {
            Assert.IsFalse(AutopilotArgs.Parse(new[] { "game.exe", "-showcase" }, Exe, p => true).On);
            Assert.IsFalse(AutopilotArgs.Parse(null, Exe, p => true).On);
        }

        [Test]
        public void TheFlagAlone_RunsAutopilotTxtNextToTheExe()
        {
            AutopilotRequest r = AutopilotArgs.Parse(new[] { "game.exe", "-autopilot" }, Exe, p => false);
            Assert.IsTrue(r.On); Assert.AreEqual(Path.Combine(Exe, "autopilot.txt"), r.ScriptFile); Assert.IsNull(r.Route);
            StringAssert.Contains("autopilot.txt", r.Describe());
        }

        [Test]
        public void AFileArgument_IsLookedForNextToTheExeFirst_ThenUsedAsGiven_AndAFollowingFlagIsNotAFile()
        {
            AutopilotRequest a = AutopilotArgs.Parse(new[] { "-autopilot", "probe.txt" }, Exe, p => p == Path.Combine(Exe, "probe.txt"));
            Assert.AreEqual(Path.Combine(Exe, "probe.txt"), a.ScriptFile);
            AutopilotRequest b = AutopilotArgs.Parse(new[] { "-autopilot", "probe.txt" }, Exe, p => false);
            Assert.AreEqual("probe.txt", b.ScriptFile, "not found next to the exe: as given");
            AutopilotRequest c = AutopilotArgs.Parse(new[] { "-autopilot", "-devicetier", "mid" }, Exe, p => false);
            Assert.AreEqual(Path.Combine(Exe, "autopilot.txt"), c.ScriptFile, "-devicetier is a flag, not the script");
            AutopilotRequest d = AutopilotArgs.Parse(new[] { "-AutoPilot", @"D:\x\run.txt" }, Exe, p => false);
            Assert.AreEqual(@"D:\x\run.txt", d.ScriptFile, "case-insensitive flag, an absolute file is kept");
        }

        [Test]
        public void ARouteFlag_RunsThatRouteThenQuits()
        {
            AutopilotRequest r = AutopilotArgs.Parse(new[] { "-autopilot-route", "home_motion" }, Exe, p => false);
            Assert.IsTrue(r.On); Assert.AreEqual("home_motion", r.Route);
            CollectionAssert.AreEqual(new[] { "route home_motion", "quit" }, AutopilotArgs.ScriptFor("home_motion"));
            Assert.AreEqual("route home_motion", r.Describe());
        }

        [Test]
        public void TheShowcaseAssembly_IsDevelopmentBuildsAndTheEditorOnly()
        {
            string path = Path.Combine(Application.dataPath, "Scripts", "Showcase", "MyriadOfDragons.Showcase.asmdef");
            Assert.IsTrue(File.Exists(path), path);
            string text = File.ReadAllText(path);
            StringAssert.Contains("DEVELOPMENT_BUILD", text, "a release player must not carry the autopilot");
            StringAssert.Contains("UNITY_EDITOR", text);
        }
    }
}
