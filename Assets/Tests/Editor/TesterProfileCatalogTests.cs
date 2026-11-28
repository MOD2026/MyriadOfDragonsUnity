using System.Linq;
using MyriadOfDragons.Save;
using MyriadOfDragons.Metagame;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    public sealed class TesterProfileCatalogTests
    {
        [SetUp] public void SetUp() { ReleaseFlags.SetSnapshotForTests(new ReleaseFlags.Snapshot { closed_test_sandbox = true, beta_xp_multiplier = 1 }); }
        [TearDown] public void TearDown() { ReleaseFlags.SetSnapshotForTests(null); }

        [Test] public void FourProfilesApplyExpectedLevels() { TesterProfileDefinition[] profiles = TesterProfileCatalog.Profiles(); Assert.AreEqual(4, profiles.Length); foreach (TesterProfileDefinition profile in profiles) { PlayerProfile p = new PlayerProfile(); Assert.IsTrue(TesterProfileCatalog.Apply(p, profile.id)); Assert.AreEqual(profile.cards.Length, p.cardProgression.Count); foreach (TesterProfileCard expected in profile.cards) { CardProgressionRecord actual = p.cardProgression.First(r => r.cardId == expected.id); Assert.AreEqual(expected.level, actual.cardLevel, profile.id + ": " + expected.id); Assert.AreEqual(profile.skillLevel, actual.skillLevel, profile.id + " skill: " + expected.id); } } }
        [Test] public void ApplyingTwiceIsIdempotent() { PlayerProfile p = new PlayerProfile(); Assert.IsTrue(TesterProfileCatalog.Apply(p, "skill_3")); string first = UnityEngine.JsonUtility.ToJson(p.cardProgression); Assert.IsTrue(TesterProfileCatalog.Apply(p, "skill_3")); Assert.AreEqual(first, UnityEngine.JsonUtility.ToJson(p.cardProgression)); }
        [Test] public void PickerDataIsDisabledOutsideClosedSandbox() { ReleaseFlags.SetSnapshotForTests(new ReleaseFlags.Snapshot { closed_test_sandbox = false }); Assert.IsFalse(TesterProfileCatalog.IsVisible); Assert.IsFalse(TesterProfileCatalog.Apply(new PlayerProfile(), "tutorial")); }
    }
}
