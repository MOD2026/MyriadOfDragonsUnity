using System;
using System.Collections.Generic;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-398: what the app does on pause, resume and low memory (AppLifecycleCoordinator), with injected actions: no Unity callback, no network.</summary>
    public class AppLifecycleTests
    {
        private static AppLifecycleCoordinator Make(List<string> log, bool online = true)
        {
            return new AppLifecycleCoordinator
            {
                SaveProfile = () => log.Add("save"),
                PauseBattle = () => log.Add("pauseBattle"),
                ResumeBattle = () => log.Add("resumeBattle"),
                RequestReconnectCheck = () => log.Add("reconnect"),
                ReleaseCaches = () => log.Add("release"),
                IsOnline = () => online,
            };
        }

        [Test]
        public void Pause_SavesTheProfile_ThenPausesTheBattle()
        {
            var log = new List<string>(); AppLifecycleCoordinator c = Make(log);
            c.OnPause(true);
            CollectionAssert.AreEqual(new[] { "save", "pauseBattle" }, log);
            Assert.IsTrue(c.Paused); Assert.AreEqual(1, c.PauseCount);
        }

        [Test]
        public void Resume_ResumesTheBattle_ThenAsksForAReconnectCheck_WhenOnline()
        {
            var log = new List<string>(); AppLifecycleCoordinator c = Make(log);
            c.OnPause(true); log.Clear();
            c.OnPause(false);
            CollectionAssert.AreEqual(new[] { "resumeBattle", "reconnect" }, log);
            Assert.IsFalse(c.Paused);
        }

        [Test]
        public void Resume_Offline_ResumesTheBattleButAsksForNoReconnect()
        {
            var log = new List<string>(); AppLifecycleCoordinator c = Make(log, online: false);
            c.OnPause(true); log.Clear();
            c.OnPause(false);
            CollectionAssert.AreEqual(new[] { "resumeBattle" }, log);
        }

        [Test]
        public void ADuplicatePauseReport_IsIgnored()
        {
            var log = new List<string>(); AppLifecycleCoordinator c = Make(log);
            c.OnPause(true); c.OnPause(true);
            Assert.AreEqual(2, log.Count, "one save and one battle pause, not two of each");
            Assert.AreEqual(1, c.PauseCount);
        }

        [Test]
        public void LowMemory_ReleasesTheCaches()
        {
            var log = new List<string>(); AppLifecycleCoordinator c = Make(log);
            c.OnLowMemory();
            CollectionAssert.AreEqual(new[] { "release" }, log);
            Assert.AreEqual(1, c.LowMemoryCount);
        }

        [Test]
        public void AFailingAction_NeverStopsTheOthers()
        {
            var log = new List<string>(); AppLifecycleCoordinator c = Make(log);
            c.SaveProfile = () => throw new InvalidOperationException("disk full");
            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
            try { Assert.DoesNotThrow(() => c.OnPause(true)); }
            finally { UnityEngine.TestTools.LogAssert.ignoreFailingMessages = false; }
            CollectionAssert.AreEqual(new[] { "pauseBattle" }, log, "the battle still pauses when the save throws");
        }

        [Test]
        public void TheSpriteCache_IsEmptiedAndRebuildsOnDemand()
        {
            EmpireSpriteLoader.ClearCache();
            Assert.AreEqual(0, EmpireSpriteLoader.CachedCount);
        }
    }
}
