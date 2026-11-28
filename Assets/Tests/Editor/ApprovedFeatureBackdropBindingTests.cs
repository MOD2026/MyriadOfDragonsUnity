using System.Linq;
using MyriadOfDragons.Frontier;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>Runtime bindings of the owner-approved GUILD/GuildMembersOffices and FEATURES/FeatureCircuit backdrops
    /// (APPROVED_ART, 2026-10-04) to their one existing presenter each. FeatureExpedition is deliberately NOT bound: its
    /// handoff maps it to Empire Expedition, Memory Expedition and Cargo, so no single presenter is unambiguous.</summary>
    public class ApprovedFeatureBackdropBindingTests
    {
        private const string GuildName = GuildHallManagementPresenter.BackdropSpriteName;      // the 4D scene plate (UI/Guild4DV1/backdrops), bound directly by the presenter
        private const string CircuitName = "FeatureCircuit_Backdrop_Normal_1920x1080";

        private GameObject _host;

        [TearDown]
        public void TearDown()
        {
            MotionPolicy.ReduceMotion = false;
            if (_host != null) Object.DestroyImmediate(_host);
        }

        [Test]
        public void ApprovedPaths_NormalUsesOnlyTheNormalMaster()
        {
            CollectionAssert.AreEqual(new[] { "UI/FeatureCircuit/Runtime/FeatureCircuit_Backdrop_Normal_1920x1080" },
                RuntimeBackdropLibrary.ResolveApprovedBackdropPaths("FeatureCircuit", "FeatureCircuit", false));
        }

        [Test]
        public void ApprovedPaths_ReducedMotionTriesItsOwnRasterThenTheNormalMaster()
        {
            CollectionAssert.AreEqual(new[]
            {
                "UI/FeatureCircuit/Runtime/FeatureCircuit_Backdrop_ReducedMotion_1920x1080",
                "UI/FeatureCircuit/Runtime/FeatureCircuit_Backdrop_Normal_1920x1080",
            }, RuntimeBackdropLibrary.ResolveApprovedBackdropPaths("FeatureCircuit", "FeatureCircuit", true));
        }

        [Test]
        public void ApprovedBackdrops_AreImported_WithTheApprovedAspect()
        {
            Sprite guild = Resources.Load<Sprite>(GuildHallManagementPresenter.KitFolder + GuildHallManagementPresenter.BackdropSpriteName);
            Sprite circuit = RuntimeBackdropLibrary.LoadApprovedBackdrop("FeatureCircuit", "FeatureCircuit");
            Assert.IsNotNull(guild);
            Assert.IsNotNull(circuit);
            Assert.AreEqual(GuildName, guild.name);
            Assert.AreEqual(CircuitName, circuit.name);
            Assert.Greater(guild.rect.width, 0f);
            Assert.Greater(circuit.rect.width, 0f);
            Assert.AreEqual(16f / 9f, guild.rect.width / guild.rect.height, 0.01f);
            Assert.AreEqual(16f / 9f, circuit.rect.width / circuit.rect.height, 0.01f);
        }

        [Test]
        public void ReducedMotion_FallsBackToTheByteIdenticalNormalMaster_NeverToNothing()
        {
            MotionPolicy.ReduceMotion = true;
            Assert.AreEqual(CircuitName, RuntimeBackdropLibrary.LoadApprovedBackdrop("FeatureCircuit", "FeatureCircuit").name);
        }

        [Test]
        public void MissingApprovedBackdrop_BindsNothing_AndLeavesTheExistingArtUntouched()
        {
            var go = new GameObject("BG", typeof(RectTransform), typeof(Image));
            _host = go;
            Image img = go.GetComponent<Image>();
            img.color = new Color(0.1f, 0.2f, 0.3f, 1f);
            Assert.IsFalse(RuntimeBackdropLibrary.TryBindApprovedBackdrop(img, "NoSuchFolder", "NoSuchSurface"));
            Assert.IsNull(img.sprite);
            Assert.AreEqual(new Color(0.1f, 0.2f, 0.3f, 1f), img.color, "The existing fallback colour is untouched.");
        }

        [Test]
        public void FeatureExpedition_IsNotBound_NoAmbiguousPresenterMapping()
        {
            Assert.IsNull(Resources.Load<Sprite>("UI/FeatureExpedition/Runtime/FeatureExpedition_Backdrop_Normal_1920x1080"),
                "FeatureExpedition maps to several presenters (Empire/Memory Expedition, Cargo): not imported until one is chosen.");
        }

        [Test]
        public void SoloCircuit_UsesTheApprovedFeatureCircuitBackdrop()
        {
            _host = new GameObject("SoloCircuitHost");
            var p = _host.AddComponent<SoloCircuitPresenter>();
            p.Initialize(new PlayerProfile(), System.DateTime.UtcNow, () => { });
            Image[] images = p.CanvasObjectForTests.GetComponentsInChildren<Image>(true);
            Image bound = images.FirstOrDefault(i => i.sprite != null && i.sprite.name == CircuitName);
            Assert.IsNotNull(bound, "The approved FeatureCircuit backdrop is on the Solo Circuit background.");
            Assert.IsFalse(bound.raycastTarget, "A backdrop never takes input.");
            Assert.IsNotNull(p.CanvasObjectForTests.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b.name == "Btn_Back"),
                "The presenter's own Back control is still built above the backdrop.");
        }

        [Test]
        public void GuildManagement_UsesTheApprovedGuildMembersOfficesBackdrop()
        {
            _host = new GameObject("GuildMgmtHost");
            var p = _host.AddComponent<GuildHallManagementPresenter>();
            p.Initialize(() => { }, new Cc10FrontierClient(new OfflineGateway()));
            Image backdrop = p.RootForTests.Find("Backdrop").GetComponent<Image>();
            Assert.AreEqual(GuildHallManagementPresenter.BackdropSpriteName, backdrop.sprite.name, "the approved clean offices hall (kit KIT_GUILD_OFFICES_V1)");
            Assert.IsFalse(backdrop.raycastTarget);
            Assert.IsNotNull(p.RootForTests.Find("Btn_Back"), "The presenter's own Back control is still there above the backdrop.");
        }

        private sealed class OfflineGateway : ICc10FrontierGateway
        {
            public System.Threading.Tasks.Task<T> CallAsync<T>(string endpoint, System.Collections.Generic.Dictionary<string, object> request,
                System.Threading.CancellationToken ct) where T : Cc10ResultBase =>
                System.Threading.Tasks.Task.FromException<T>(new System.InvalidOperationException("offline"));
        }
    }
}
