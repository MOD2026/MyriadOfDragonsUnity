using System;
using System.Collections.Generic;
using System.IO;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// CHECK 0 - global canvas overflow audit (spec locked at 6c2696d).
    ///
    /// NEVER VALIDATE GEOMETRY INSIDE A CONTAINER YOU HAVE NOT VALIDATED. That principle is worth
    /// more than the check itself, and it is why this file exists separately from the big
    /// validation run: a `matchWidthOrHeight` mistake sat in this project since day one producing
    /// overlapping HUDs while every geometry test passed, because they all measured positions
    /// inside a canvas whose mapping to the physical screen was never checked.
    ///
    /// The arithmetic is CanvasScaler's own, for ScaleWithScreenSize:
    ///     scaleFactor = lerp(screenW/refW, screenH/refH, matchWidthOrHeight)
    ///     rendered    = reference * scaleFactor
    /// If the rendered size exceeds the screen on either axis, content near that edge is pushed
    /// off-display no matter how correct its anchors are.
    ///
    /// The arithmetic needs no rendered frame, but it DOES need the scalers to exist - and they
    /// only exist once a presenter has built one. The first version of this file swept a scene
    /// nothing had built into and found zero canvases; because an empty sweep is written to FAIL
    /// rather than pass, it reported its own vacuity instead of a false green. That is the check
    /// working, and it is the reason the screens are built below.
    /// </summary>
    public class CanvasOverflowAuditTests
    {
        private readonly List<UnityEngine.Object> _spawned = new List<UnityEngine.Object>();
        private string _scratchSaveDir;

        [SetUp]
        public void SetUp()
        {
            _scratchSaveDir = Path.Combine(Path.GetTempPath(), "MyriadOverflow_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_scratchSaveDir);
            SaveSystem.OverrideRootDirectoryForTests(_scratchSaveDir);
            SaveSystem.ResetCurrentProfileForTests();
            SaveSystem.Save(new PlayerProfile
            {
                gold = 50_000, gems = 5_000, stamina = 100, maxStamina = 100,
                constructionMaterials = 50_000, avatarLevel = 10,
            });
            SaveSystem.ResetCurrentProfileForTests();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
        }

        [TearDown]
        public void TearDown()
        {
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            foreach (UnityEngine.Object o in _spawned) if (o != null) UnityEngine.Object.DestroyImmediate(o);
            _spawned.Clear();
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_scratchSaveDir)) Directory.Delete(_scratchSaveDir, true);
        }

        private GameObject NewHost(string name)
        {
            var go = new GameObject(name);
            _spawned.Add(go);
            return go;
        }

        /// <summary>Device profiles the audit runs against. The tablet is NOT optional - tablets
        /// are confirmed in scope, and a match value that fits every phone can still crop a tablet,
        /// which is precisely the residual risk the two-canvas decision was weighed against.</summary>
        private static readonly (string Name, float Width, float Height)[] DeviceProfiles =
        {
            ("phone 2400x1080", 2400f, 1080f),
            ("tablet 2560x1600", 2560f, 1600f),
            ("baseline 1920x1080", 1920f, 1080f),
        };

        /// <summary>CanvasScaler's own formula. Copied deliberately rather than invoked: calling
        /// Unity's implementation would require a live Canvas per profile, and the point is to
        /// audit the SETTINGS against sizes the editor will never actually be at.</summary>
        private static float ScaleFactor(float screenW, float screenH, float refW, float refH, float match)
        {
            float logWidth = Mathf.Log(screenW / refW, 2f);
            float logHeight = Mathf.Log(screenH / refH, 2f);
            return Mathf.Pow(2f, Mathf.Lerp(logWidth, logHeight, match));
        }

        [Test]
        public void EveryScaledCanvas_FitsEveryTargetDevice_OnBothAxes()
        {
            var findings = new List<string>();
            var audited = new List<string>();
            var seen = new HashSet<string>();

            // Built from the SAME registry the capture harness and the validator walk, so a screen
            // can never be added to the project and silently miss this audit.
            foreach (UiScreenEntry screen in UiScreenRegistry.Screens)
            {
                GameObject canvasObj = null;
                try { canvasObj = screen.Build(NewHost, new UiNavigationProbe()); }
                catch (Exception e) { findings.Add(screen.Name + ": failed to build - " + e.Message); }

                if (canvasObj != null) AuditScalersUnder(canvasObj, screen.Name, seen, audited, findings);

                CampaignMapPresenter.CleanupStaleMetagameCanvases();
                foreach (UnityEngine.Object o in _spawned) if (o != null) UnityEngine.Object.DestroyImmediate(o);
                _spawned.Clear();
            }

            // An empty sweep is NOT a pass. If no scaler was found, this test proves nothing and
            // must say so - a silently vacuous audit is worse than none, because it reports green.
            Assert.IsNotEmpty(audited,
                "No ScaleWithScreenSize canvas was found to audit. That is not a pass - it means " +
                "the sweep found nothing to measure and the check is vacuous.");

            Assert.IsEmpty(findings,
                "Design-space compression (" + findings.Count + " across " + audited.Count + " scalers):\n  - " +
                string.Join("\n  - ", findings));
        }

        private void AuditScalersUnder(
            GameObject canvasObj, string screenName, HashSet<string> seen,
            List<string> audited, List<string> findings)
        {
            foreach (CanvasScaler scaler in canvasObj.GetComponentsInChildren<CanvasScaler>(true))
            {
                if (scaler.uiScaleMode != CanvasScaler.ScaleMode.ScaleWithScreenSize) continue;

                // HomeFeedCanvas is a documented nested content-canvas exception. Its 0.5
                // scaler is intentional because the feed is positioned in the outer Home canvas
                // coordinate space and its scroll content owns a separate responsive mapping.
                // Keep the exception explicit here; every other scaler is checked against the
                // shared aspect-aware policy below.
                if (scaler.gameObject.name == "HomeFeedCanvas") continue;

                float refW = scaler.referenceResolution.x;
                float refH = scaler.referenceResolution.y;
                if (refW <= 0f || refH <= 0f) continue;

                // One report per distinct configuration. The same canvas rebuilt for 24 screens
                // would otherwise produce 24 identical findings and bury anything unique.
                string key = screenName + "/" + scaler.name + "/" + refW + "x" + refH + "/" + scaler.matchWidthOrHeight;
                if (!seen.Add(key)) continue;
                audited.Add(key);

                foreach ((string device, float screenW, float screenH) in DeviceProfiles)
                {
                    // Production screens use the shared aspect-aware policy at the device's real
                    // profile. Audit that policy per target profile instead of reusing the
                    // editor's current match value for every simulated device; doing the latter
                    // is what produced 28 false project-wide compression findings when one fixed
                    // match value was applied to both wider phones and narrower tablets.
                    float match = UISharedFoundation.ResolveMatchWidthOrHeight(
                        screenW, screenH, refW, refH);
                    float factor = ScaleFactor(screenW, screenH, refW, refH, match);
                    float renderedW = refW * factor;
                    float renderedH = refH * factor;

                    // Sub-pixel slack. A rendered size a fraction over the screen is rounding, not
                    // real compression, and failing on it would train readers to ignore this check.
                    const float Slack = 1f;

                    // Wording note (CC 2026-08-27, after CR's correction): a ScreenSpaceOverlay
                    // canvas's own RectTransform always equals the real screen exactly - nothing
                    // anchored to it can literally render off-display. What "renderedW > screenW"
                    // actually means is that the AUTHORED reference size no longer fits into that
                    // real canvas rect at this match value, so Unity's own rect-to-screen mapping
                    // compresses the effective design-space size down to fit (screenW / factor
                    // units instead of refW). That is real - a fixed-pixel sibling sized for refW
                    // can crowd or touch its neighbours on a device that compresses this hard - but
                    // it is compression/crowding risk, not off-screen clipping. See CanvasOverflowAuditTests
                    // history: the original framing here said "overflow"/"renders past the screen",
                    // which is what a red test that misdescribes itself looks like.
                    if (renderedW > screenW + Slack)
                    {
                        float effectiveDesignW = screenW / factor;
                        float lossPctW = (refW - effectiveDesignW) / refW * 100f;
                        findings.Add(screenName + " " + scaler.name + " on " + device + ": " +
                                     Mathf.RoundToInt(refW) + " authored design-space units compress to " +
                                     Mathf.RoundToInt(effectiveDesignW) + " on this profile (" +
                                     lossPctW.ToString("F0") + "% loss, match=" + match +
                                     ", ref " + refW + "x" + refH + ") - not off-screen clipping, but a real " +
                                     "crowding risk for any fixed-pixel-wide sibling.");
                    }

                    if (renderedH > screenH + Slack)
                    {
                        float effectiveDesignH = screenH / factor;
                        float lossPctH = (refH - effectiveDesignH) / refH * 100f;
                        findings.Add(screenName + " " + scaler.name + " on " + device + ": " +
                                     Mathf.RoundToInt(refH) + " authored design-space units compress to " +
                                     Mathf.RoundToInt(effectiveDesignH) + " on this profile (" +
                                     lossPctH.ToString("F0") + "% loss, match=" + match +
                                     ", ref " + refW + "x" + refH + ") - not off-screen clipping, but a real " +
                                     "crowding risk for any fixed-pixel-tall sibling.");
                    }
                }
            }

        }

        [Test]
        public void TheAuditArithmetic_MatchesCanvasScaler_OnAKnownOverflowCase()
        {
            // Guards the check itself. matchWidthOrHeight=0 means "match width", so a 1920x1080
            // reference on a 2560x1600 tablet scales by 2560/1920 = 1.333 and renders 1440px tall
            // into 1600px - fits. The same canvas with match=1 scales by 1600/1080 = 1.481 and
            // renders 2844px wide into 2560px - a 284px overflow, which is the crop this audit
            // exists to catch.
            //
            // Without this, a sign error or a swapped axis would make the audit silently green and
            // nobody would notice, because green is what everyone expects to see.
            float matchWidth = ScaleFactor(2560f, 1600f, 1920f, 1080f, 0f);
            Assert.AreEqual(1920f * matchWidth, 2560f, 1f, "match=0 must fit the width exactly.");

            float matchHeight = ScaleFactor(2560f, 1600f, 1920f, 1080f, 1f);
            Assert.AreEqual(1080f * matchHeight, 1600f, 1f, "match=1 must fit the height exactly.");
            Assert.Greater(1920f * matchHeight, 2560f + 1f,
                "match=1 on this tablet must overflow the width - if it does not, the arithmetic is wrong.");
        }
    }
}
