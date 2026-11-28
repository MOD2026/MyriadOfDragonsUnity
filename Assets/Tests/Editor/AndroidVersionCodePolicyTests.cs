using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    public sealed class AndroidVersionCodePolicyTests
    {
        [Test]
        public void CounterFileStartsAtPositiveVersionCode()
        {
            string root = Directory.GetParent(Application.dataPath).FullName;
            string path = Path.Combine(root, "ProjectSettings", "AndroidVersionCode.txt");
            Assert.IsTrue(File.Exists(path), "The tracked Android version counter is missing.");
            Assert.That(int.Parse(File.ReadAllText(path).Trim()), Is.GreaterThanOrEqualTo(1));
        }
    }
}
