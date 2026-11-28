using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// CR-1988 (P2305): the tutorial / formation caption against the phone control strip. (1) The pure part takes the caption rect from the constant the builder places it with (BattleHudPlacing.PhoneCaptionRect, the rect GameBootstrap gives the caption host on the phone path) and the strip rects from
    /// BattleTouchLayout.Compute at floors 126, 144 and 160 for every mode Compute produces, and prints every overlapping pair with its overlap in px. It also prints the same table for the caption rect AD quoted (916, 812, 548 x 64), which survives only in two GameBootstrap comments and is
    /// not what the builder uses. (2) The built part checks the real caption objects: the host rect equals the constant, and no Graphic on the caption host, text or plate is a raycast target.
    /// </summary>
    public sealed class BattleCaptionVsStripTests
    {
        /// <summary>The quoted rect [916,1464) x [812,876): a comment in GameBootstrap (BuildTutorialGuidanceCaption), not geometry the builder sets any more.</summary>
        private static readonly Rect QuotedCaption = new Rect(916f, 812f, 548f, 64f);
        private static readonly float[] Floors = { 126f, 144f, 160f };

        private static string NameOf(BattleTouchLayout.Layout layout, int cellIndex)
        {
            Rect[] cells = layout.ActiveRects();
            Rect cell = cells[cellIndex];
            if (!layout.Combat) return cellIndex == 0 ? "Leave" : cellIndex == 1 ? "Energy" : cellIndex == 2 ? "HandViewport" : cellIndex == 3 ? "Auto" : cellIndex == 4 ? "Confirm" : "Undo";
            if (cell == layout.Leave) return "Leave";
            if (cell == layout.Energy) return "Energy";
            if (cell == layout.SpeedPause) return "SpeedPause";
            if (cell == layout.Skip) return "Skip";
            if (cell == layout.ContinueCell) return "Continue";
            if (cell == layout.DoneCell) return "Done";
            if (cell == layout.Reinforce1) return "Reinforce1";
            if (cell == layout.Reinforce2) return "Reinforce2";
            if (cell == layout.Reinforce3) return "Reinforce3";
            for (int spellIndex = 0; spellIndex < layout.SpellCount; spellIndex++) if (cell == layout.Spells[spellIndex]) return "Spell" + (spellIndex + 1);
            return "Cell" + cellIndex;
        }

        private static Rect Intersection(Rect first, Rect second)
        {
            float left = Mathf.Max(first.xMin, second.xMin), right = Mathf.Min(first.xMax, second.xMax), top = Mathf.Max(first.yMin, second.yMin), bottom = Mathf.Min(first.yMax, second.yMax);
            return right > left && bottom > top ? Rect.MinMaxRect(left, top, right, bottom) : default;
        }

        private static List<KeyValuePair<string, BattleTouchLayout.Layout>> AllLayouts()
        {
            var collected = new List<KeyValuePair<string, BattleTouchLayout.Layout>>();
            foreach (float floor in Floors)
            {
                float floorDpi = floor * 160f / 48f;
                for (int spells = 4; spells <= 6; spells++)
                {
                    string tag = "floor" + floor + "/spells" + spells + " ";
                    collected.Add(new KeyValuePair<string, BattleTouchLayout.Layout>(tag + "formation", BattleTouchLayout.Compute(true, 1080f, floorDpi, false, spells)));
                    collected.Add(new KeyValuePair<string, BattleTouchLayout.Layout>(tag + "closed", BattleTouchLayout.Compute(true, 1080f, floorDpi, true, spells)));
                    collected.Add(new KeyValuePair<string, BattleTouchLayout.Layout>(tag + "open", BattleTouchLayout.Compute(true, 1080f, floorDpi, true, spells, true)));
                    collected.Add(new KeyValuePair<string, BattleTouchLayout.Layout>(tag + "tutorialClosed", BattleTouchLayout.Compute(true, 1080f, floorDpi, true, spells, false, true)));
                    collected.Add(new KeyValuePair<string, BattleTouchLayout.Layout>(tag + "tutorialOpen", BattleTouchLayout.Compute(true, 1080f, floorDpi, true, spells, true, true)));
                    collected.Add(new KeyValuePair<string, BattleTouchLayout.Layout>(tag + "formationTutorial", BattleTouchLayout.Compute(true, 1080f, floorDpi, false, spells, false, true)));
                }
            }
            return collected;
        }

        /// <summary>Every overlapping (caption, cell) pair as a printable line, for one caption rect. raycast is the caption raycastTarget flag (false: the caption never intercepts input).</summary>
        private static List<string> OverlapTable(Rect caption, bool raycast, out int pairCount, out HashSet<BattleTouchLayout.Mode> modesSeen, out int nullLayouts)
        {
            var lines = new List<string>(); pairCount = 0; nullLayouts = 0; modesSeen = new HashSet<BattleTouchLayout.Mode>();
            foreach (KeyValuePair<string, BattleTouchLayout.Layout> entry in AllLayouts())
            {
                if (entry.Value == null) { nullLayouts++; continue; }
                modesSeen.Add(entry.Value.Mode);
                Rect[] cells = entry.Value.ActiveRects();
                for (int cellIndex = 0; cellIndex < cells.Length; cellIndex++)
                {
                    Rect overlap = Intersection(caption, cells[cellIndex]);
                    if (overlap.width <= 0f) continue;
                    pairCount++;
                    lines.Add(entry.Key + " mode=" + entry.Value.Mode + " " + NameOf(entry.Value, cellIndex) + " cell=" + cells[cellIndex] + " overlap=" + overlap.width.ToString("0.#") + "x" + overlap.height.ToString("0.#") + " px raycastTarget=" + raycast);
                }
            }
            return lines;
        }

        [Test]
        public void TheBuilderCaptionRect_IsInsideTheSafeWidth_AndOverlapsNoCellOfAnyPhoneMode()
        {
            Rect builderCaption = BattleHudPlacing.PhoneCaptionRect;
            Assert.GreaterOrEqual(builderCaption.xMin, 48f, "safe area left"); Assert.LessOrEqual(builderCaption.xMax, 1872f, "safe area right");
            List<string> builderLines = OverlapTable(builderCaption, false, out int builderPairs, out HashSet<BattleTouchLayout.Mode> builderModes, out int builderNulls);
            var builderReport = new StringBuilder("[CAPTION-VS-STRIP] builder rect " + builderCaption + " strip y 851..977 modes produced: " + string.Join(",", builderModes.Select(mode => mode.ToString()).OrderBy(modeName => modeName)) + " layouts null (do not fit): " + builderNulls + "\n");
            foreach (string builderLine in builderLines) builderReport.AppendLine(builderLine);
            builderReport.AppendLine("builder pairs: " + builderPairs);
            TestContext.Out.WriteLine(builderReport.ToString());
            Assert.AreEqual(0, builderPairs, "the caption the builder places never overlaps a strip cell");
            Assert.Less(builderCaption.yMax, 851f, "the caption ends above the strip top");
            Assert.GreaterOrEqual(builderModes.Count, 4, "setup: the sweep reached several modes");
        }

        [Test]
        public void TheQuotedCaptionRect_IsReportedAgainstEveryStripCell_WithTheOverlapInPixels()
        {
            List<string> quotedLines = OverlapTable(QuotedCaption, false, out int quotedPairs, out HashSet<BattleTouchLayout.Mode> quotedModes, out int quotedNulls);
            var quotedReport = new StringBuilder("[CAPTION-VS-STRIP] quoted rect " + QuotedCaption + " (x 916..1464, y 812..876) modes: " + string.Join(",", quotedModes.Select(mode => mode.ToString()).OrderBy(modeName => modeName)) + " null layouts: " + quotedNulls + "\n");
            foreach (string quotedLine in quotedLines) quotedReport.AppendLine(quotedLine);
            quotedReport.AppendLine("quoted-rect pairs: " + quotedPairs);
            TestContext.Out.WriteLine(quotedReport.ToString());
            Assert.Greater(quotedPairs, 0, "the quoted rect does meet the strip: its y range 851..876 is inside the cells 851..977");
            foreach (KeyValuePair<string, BattleTouchLayout.Layout> entry in AllLayouts())
            {
                if (entry.Value == null) continue;
                foreach (Rect cell in entry.Value.ActiveRects())
                {
                    Rect overlap = Intersection(QuotedCaption, cell);
                    if (overlap.width > 0f) Assert.AreEqual(876f - 851f, overlap.height, 0.01f, entry.Key + ": the vertical overlap is the 25 px between the strip top and the quoted rect bottom");
                }
            }
        }

        // ---- the built caption: the real objects never intercept input ----

        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _scratch;

        [SetUp]
        public void SetUp()
        {
            GameBootstrap.ForcePhoneLayoutForTests = false; BattleArenaV3Layout.SetPhone(null);
            _scratch = Path.Combine(Path.GetTempPath(), "MyriadCaptionStrip_" + System.Guid.NewGuid().ToString("N")); Directory.CreateDirectory(_scratch);
            SaveSystem.OverrideRootDirectoryForTests(_scratch); SaveSystem.ResetCurrentProfileForTests();
        }

        [TearDown]
        public void TearDown()
        {
            GameBootstrap.ForcePhoneLayoutForTests = false; BattleArenaV3Layout.SetPhone(null);
            foreach (GameObject spawnedObject in _spawned) if (spawnedObject != null) Object.DestroyImmediate(spawnedObject);
            _spawned.Clear(); SaveSystem.ClearRootDirectoryOverride(); SaveSystem.ResetCurrentProfileForTests();
            if (_scratch != null && Directory.Exists(_scratch)) Directory.Delete(_scratch, true);
        }

        private static Rect CanvasPx(RectTransform target)
        {
            var canvasRect = (RectTransform)GameObject.Find("Canvas").transform;
            var corners = new Vector3[4]; target.GetWorldCorners(corners);
            Vector2[] points = corners.Select(corner => (Vector2)canvasRect.InverseTransformPoint(corner)).ToArray();
            Rect bounds = canvasRect.rect;
            return Rect.MinMaxRect(points.Min(point => point.x) - bounds.xMin, bounds.yMax - points.Max(point => point.y), points.Max(point => point.x) - bounds.xMin, bounds.yMax - points.Min(point => point.y));
        }

        [Test]
        public void TheBuiltCaption_OnThePhone_StandsAtTheBuilderRect_AndNoGraphicOfItIsARaycastTarget()
        {
            GameBootstrap.ForcePhoneLayoutForTests = true;
            var bootObject = new GameObject("CaptionStripBoot"); _spawned.Add(bootObject);
            GameBootstrap boot = bootObject.AddComponent<GameBootstrap>(); boot.Initialize();
            foreach (string rootName in new[] { "Canvas", "EventSystem", "CardDatabase", "BattleController" })
                foreach (GameObject sceneRoot in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects()) if (sceneRoot.name == rootName && !_spawned.Contains(sceneRoot)) _spawned.Add(sceneRoot);
            GameObject.Find("Canvas").GetComponent<RectTransform>().sizeDelta = new Vector2(1920f, 1080f);
            boot.StartApprovedTutorialBattle(); boot.SkipAllCinematicsForTests();
            foreach (RectTransform rebuildTarget in GameObject.Find("Canvas").GetComponentsInChildren<RectTransform>(true).OrderByDescending(rt => rt.GetComponentsInParent<Transform>(true).Length)) LayoutRebuilder.ForceRebuildLayoutImmediate(rebuildTarget);

            RectTransform captionHost = boot.GuidanceCaptionHostForTests; Text captionText = boot.GuidanceCaptionTextForTests;
            Assert.IsNotNull(captionHost); Assert.IsNotNull(captionText);
            Rect hostPx = CanvasPx(captionHost);
            Assert.AreEqual(BattleHudPlacing.PhoneCaptionRect.xMin, hostPx.xMin, 1.5f, "host x is the builder constant"); Assert.AreEqual(BattleHudPlacing.PhoneCaptionRect.yMin, hostPx.yMin, 1.5f, "host y");
            Assert.AreEqual(BattleHudPlacing.PhoneCaptionRect.width, hostPx.width, 1.5f, "host width"); Assert.AreEqual(BattleHudPlacing.PhoneCaptionRect.height, hostPx.height, 1.5f, "host height");
            Assert.IsFalse(captionText.raycastTarget, "the caption text is not a raycast target");
            foreach (Graphic captionGraphic in captionHost.GetComponentsInChildren<Graphic>(true)) Assert.IsFalse(captionGraphic.raycastTarget, "caption graphic " + captionGraphic.name + " is not a raycast target");
            Assert.AreEqual(0, captionHost.GetComponents<Graphic>().Length, "the host itself draws nothing");
            Assert.IsNull(captionHost.GetComponentInChildren<Selectable>(true), "nothing under the caption is selectable");
        }
    }
}
