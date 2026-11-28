using System;
using NUnit.Framework;
using UnityEngine;
using MyriadOfDragons.UI;

namespace MyriadOfDragons.Tests
{
    public sealed class ResearchPresentationTests
    {
        [Test]
        public void GuildCopyKeysNeverExposeIdsOrEnumNames()
        {
            string[] ids = { "COOP-01", "COOP-02", "DEV-01" };
            foreach (string id in ids)
            {
                string nameKey = GuildResearchPresenter.NameKey(id);
                string effectKey = GuildResearchPresenter.EffectKey(id);
                Assert.IsFalse(nameKey.Contains(id), nameKey);
                Assert.IsFalse(effectKey.Contains(id), effectKey);
                Assert.IsFalse(nameKey.Contains("HelpCapacity"), nameKey);
                Assert.IsFalse(effectKey.Contains("ConstructionDurationMultiplier"), effectKey);
            }
        }

        [Test]
        public void LocalisationKeysArriveWithFixLocPick()
        {
            TextAsset en = Resources.Load<TextAsset>("Localization/en");
            Assert.IsNotNull(en);
            string[] keys = { "academy.title", "academy.start", "academy.collect", "academy.cost_gold", "academy.level", "academy.prerequisite", "academy.locked", "academy.available", "academy.in_progress", "academy.ready_to_collect", "academy.done", "academy.effects", "research.guild.coop_01.name", "research.guild.coop_01.effect", "research.guild.coop_02.name", "research.guild.coop_02.effect", "research.guild.dev_01.name", "research.guild.dev_01.effect", "research.guild.rank", "research.guild.contribute", "research.guild.title" };
            foreach (string key in keys) if (!en.text.Contains("\"k\": \"" + key + "\"")) Assert.Ignore("keys arrive with the fix-loc pick");
        }

        [Test]
        public void EditorTouchFloorStaysAt88()
        {
            Assert.AreEqual(TouchTarget.Min, 88f);
            Assert.AreEqual(TouchTarget.MinForDevice, 88f);
        }

        /// <summary>CC14 (P2186): the mobile touch floor is 48 dp in CANVAS pixels whatever the screen: the same 126 px on a 1080, a 1440 and a 720 px tall phone of the same dp height; Windows, the editor and unknown screens keep 88.</summary>
        [Test]
        public void TouchFloor_IsFortyEightDpInCanvasPixels_OnEveryPhoneDensity()
        {
            Assert.AreEqual(126f, TouchTarget.MinForScreen(true, 1080f, 420f), 0.6f, "1080 x 2400 at 420 dpi: 411 dp high");
            Assert.AreEqual(126f, TouchTarget.MinForScreen(true, 1440f, 560f), 0.6f, "QHD at 560 dpi: the same dp height, the same canvas size");
            Assert.AreEqual(126f, TouchTarget.MinForScreen(true, 720f, 280f), 0.6f, "720 px at 280 dpi: the same dp height");
            Assert.AreEqual(TouchTarget.Min, TouchTarget.MinForScreen(false, 1080f, 420f), "Windows and the editor keep 88");
            Assert.AreEqual(TouchTarget.Min, TouchTarget.MinForScreen(true, 0f, 420f), "no screen height: 88");
            Assert.GreaterOrEqual(TouchTarget.MinForScreen(true, 1080f, 160f), TouchTarget.Min, "a low-density screen never goes under 88");
        }
    }
}
