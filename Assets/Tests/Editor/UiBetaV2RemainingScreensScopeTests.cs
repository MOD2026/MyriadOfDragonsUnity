using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// UI_BETA_V2_Remaining_Screens_Approved_Handoff_2026-09-23: Daily Login and Pack Open are the
    /// only two surfaces this package promotes to runtime binding ("RUNTIME_BOUND_ART" /
    /// "RUNTIME_BOUND; FALLBACK_ONLY_NO_ART"). Bazaar, Battle Pass and Collection stay
    /// CONDITIONAL_REFERENCE_ONLY (no owner/path/geometry promoted in the canonical register) and
    /// Loading Sigil stays APPROVED_ART_SOURCE / HOST_BINDING_BLOCKED (no host presenter assigned).
    /// This locks that both already-approved surfaces remain correctly bound and that the three
    /// conditional surfaces plus Loading Sigil are never silently promoted by a later change.
    /// </summary>
    public class UiBetaV2RemainingScreensScopeTests
    {
        [Test]
        public void DailyLogin_RegisteredBackdropAndAtmosphere_AreBound()
        {
            Assert.IsTrue(DailyLoginQuestsPresenter.RegisteredBackdropBound,
                "The approved Daily Login backdrop (UI/DailyLoginQuests/Runtime) must remain bound.");
            Sprite atmosphere = Resources.Load<Sprite>(
                "UI/" + DailyLoginQuestsPresenter.BackdropFolder + "/Runtime/" + DailyLoginQuestsPresenter.AtmosphereName);
            Assert.IsNotNull(atmosphere, "The approved Daily Login atmosphere overlay must remain bound.");
        }

        [TestCase(PackOpenOverlayPresenter.ChestClosedPath)]
        [TestCase(PackOpenOverlayPresenter.ChestOpeningPath)]
        [TestCase(PackOpenOverlayPresenter.ChestBurstPath)]
        [TestCase(PackOpenOverlayPresenter.ChestStaticPath)]
        [TestCase(PackOpenOverlayPresenter.ChestFallbackPath)]
        public void PackOpen_RegisteredStateSprite_IsBound(string path)
        {
            Assert.IsNotNull(Resources.Load<Sprite>(path), "Missing registered Pack Open sprite " + path);
        }

        /// <summary>The package's own 4096x1024 "optional atlas" is explicitly not a binding
        /// instruction beyond the existing per-state spec, and nothing in this project slices it -
        /// it must not be imported as a stray, unused duplicate of art already bound individually.</summary>
        [Test]
        public void PackOpen_OptionalAtlas_IsNotImported()
        {
            Assert.IsNull(Resources.Load<Sprite>("UI/PackOpen/PackOpen_States"),
                "The optional Pack Open atlas is reference material only; nothing in this project slices it.");
        }

        [TestCase("UI/BazaarV1/Runtime")]
        [TestCase("UI/BattlePass/States")]
        [TestCase("UI/Collection/States")]
        public void ConditionalReferenceOnlySurfaces_HaveNoBoundRuntimePath(string conditionalPath)
        {
            Assert.IsNull(Resources.Load<Sprite>(conditionalPath + "/Reference"),
                conditionalPath + " is CONDITIONAL_REFERENCE_ONLY: no owner/path/geometry is promoted in the canonical " +
                "register, so this package's reference art must not be bound as a runtime layer.");
        }

        [Test]
        public void LoadingSigil_HasNoAssignedHostOrResourcesPath()
        {
            // HOST_BINDING_BLOCKED: no shared loading presenter/root/Resources path is approved.
            // Nothing in Assets/Scripts may load a "UI/LoadingSigil/..." path until a host is assigned.
            for (int i = 1; i <= 8; i++)
            {
                string frame = $"UI/LoadingSigil/LoadingSigil_V3_Frame_{i:D2}";
                Assert.IsNull(Resources.Load<Sprite>(frame), frame + " must not be bound: Loading Sigil has no approved host.");
            }
        }
    }
}
