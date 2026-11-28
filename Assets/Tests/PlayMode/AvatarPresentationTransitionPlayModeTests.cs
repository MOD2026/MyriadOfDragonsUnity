using System;
using System.Collections;
using System.IO;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests.PlayMode
{
    public sealed class AvatarPresentationTransitionPlayModeTests
    {
        private string _scratchSaveDir;
        private GameObject _host;

        [SetUp]
        public void SetUp()
        {
            _scratchSaveDir = Path.Combine(Path.GetTempPath(), "MoDAvatarTransitionPlay_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_scratchSaveDir);
            SaveSystem.OverrideRootDirectoryForTests(_scratchSaveDir);
            SaveSystem.ResetCurrentProfileForTests();
            _host = new GameObject("AvatarTransitionPlayHost");
        }

        [TearDown]
        public void TearDown()
        {
            if (_host != null) UnityEngine.Object.Destroy(_host);
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_scratchSaveDir)) Directory.Delete(_scratchSaveDir, true);
        }

        [UnityTest]
        public IEnumerator Back_FadesOutBeforeCallback_AndRetiresTheCanvasExactlyOnce()
        {
            int backCount = 0;
            AvatarPresenter presenter = _host.AddComponent<AvatarPresenter>();
            presenter.Initialize(() => backCount++, () => { }, () => { });
            GameObject canvas = presenter.CanvasObjectForTests;
            Button back = canvas.transform.Find("AvatarHeader/Btn_Back").GetComponent<Button>();

            back.onClick.Invoke();
            back.onClick.Invoke();

            Assert.IsTrue(canvas.activeSelf, "the outgoing Avatar canvas remains present during its bounded fade");
            Assert.IsTrue(canvas.GetComponent<CanvasGroup>().blocksRaycasts,
                "the outgoing Avatar surface remains modal until its callback");
            while (presenter.CanvasObjectForTests != null)
                yield return null;

            Assert.AreEqual(1, backCount);
            Assert.IsNull(presenter.CanvasObjectForTests);
            Assert.IsFalse(canvas != null && canvas.activeInHierarchy);
        }
    }
}
