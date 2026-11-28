using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>MT-74: an information dialog never sits over the screen below. Compile-checked only; NOT RUN (no-test-runs order).</summary>
    public class ModalDismissTests
    {
        private sealed class InfoModal : LoginModalBase
        {
            protected override bool DismissOnDim => true;
            public bool Dismissed;
            protected override void OnDismissed() { Dismissed = true; }
            public void Open() { BuildShell("TestInfoCanvas"); }
        }

        private sealed class GateModal : LoginModalBase
        {
            public void Open() { BuildShell("TestGateCanvas"); }
        }

        private GameObject _host;
        private GameObject _below;

        [TearDown]
        public void TearDown()
        {
            if (_host != null) Object.DestroyImmediate(_host);
            if (_below != null) Object.DestroyImmediate(_below);
            foreach (string n in new[] { "TestInfoCanvas", "TestGateCanvas" }) { GameObject g = GameObject.Find(n); if (g != null) Object.DestroyImmediate(g); }
        }

        [Test]
        public void TappingTheDim_DismissesAnInformationDialog_AndTheScreenBelowGetsItsBackAgain()
        {
            _below = new GameObject("ScreenBelow", typeof(RectTransform), typeof(Canvas));
            var backGo = new GameObject("Btn_Back", typeof(RectTransform), typeof(Image), typeof(Button));
            backGo.transform.SetParent(_below.transform, false);
            int backs = 0;
            backGo.GetComponent<Button>().onClick.AddListener(() => backs++);

            _host = new GameObject("Host");
            var modal = _host.AddComponent<InfoModal>();
            modal.Open();
            GameObject canvas = GameObject.Find("TestInfoCanvas");
            Assert.IsNotNull(canvas);
            Button dim = canvas.transform.Find("Dim").GetComponent<Button>();
            Assert.IsNotNull(dim, "the Dim handles a click, so it is never a dead cover");
            Assert.IsTrue(modal.CanBeDismissed);

            dim.onClick.Invoke();

            Assert.IsTrue(modal.Dismissed);
            Assert.IsNull(GameObject.Find("TestInfoCanvas"), "the dialog's canvas is gone");
            backGo.GetComponent<Button>().onClick.Invoke();
            Assert.AreEqual(1, backs, "Back of the screen below works");
        }

        [Test]
        public void AConsentStyleGate_IsNotDismissedByItsDim()
        {
            _host = new GameObject("Host");
            var gate = _host.AddComponent<GateModal>();
            gate.Open();
            GameObject canvas = GameObject.Find("TestGateCanvas");
            Assert.IsNull(canvas.transform.Find("Dim").GetComponent<Button>());
            Assert.IsFalse(gate.CanBeDismissed);
        }
    }
}
