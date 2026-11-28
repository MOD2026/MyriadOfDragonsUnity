using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>WH-52: the Spell Library text and controls each own a clear rect. Pure geometry from the layout constants (status, counter, confirm, action plates, pills, row, arrows,
    /// dots) plus the LayoutAudit rules run over the built scene: no overlapping texts, no text outside its plate, no button label outside its button, no legacy layer drawn.</summary>
    public class SpellLibraryTextLayoutTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _scratchSaveDir;

        [SetUp]
        public void SetUp()
        {
            _scratchSaveDir = Path.Combine(Path.GetTempPath(), "MoDSpellLibraryText_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_scratchSaveDir);
            SaveSystem.OverrideRootDirectoryForTests(_scratchSaveDir);
            SaveSystem.ResetCurrentProfileForTests();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
        }

        [TearDown]
        public void TearDown()
        {
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            foreach (GameObject go in _spawned) if (go != null) Object.DestroyImmediate(go);
            _spawned.Clear();
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (_scratchSaveDir != null && Directory.Exists(_scratchSaveDir)) Directory.Delete(_scratchSaveDir, true);
        }

        private static Rect R(Vector4 v) => new Rect(v.x, v.y, v.z, v.w);

        [Test]
        public void StatusCounterConfirm_AndEveryControl_OwnAClearRect()
        {
            const float plinthW = 295f * SpellLoadoutPickerPresenter.L3PlinthScale;
            var named = new List<KeyValuePair<string, Rect>>
            {
                new KeyValuePair<string, Rect>("counter", R(SpellLoadoutPickerPresenter.L3CounterBox)),
                new KeyValuePair<string, Rect>("status", R(SpellLoadoutPickerPresenter.L3StatusBox)),
                new KeyValuePair<string, Rect>("confirm", R(SpellLoadoutPickerPresenter.L3ConfirmBox)),
                new KeyValuePair<string, Rect>("equip", R(SpellLoadoutPickerPresenter.L3ButtonBox1)),
                new KeyValuePair<string, Rect>("replace", R(SpellLoadoutPickerPresenter.L3ButtonBox2)),
                new KeyValuePair<string, Rect>("remove", R(SpellLoadoutPickerPresenter.L3ButtonBox3)),
                new KeyValuePair<string, Rect>("search", R(SpellLoadoutPickerPresenter.L3SearchBox)),
                new KeyValuePair<string, Rect>("sort", R(SpellLoadoutPickerPresenter.L3SortBox)),
                new KeyValuePair<string, Rect>("back", new Rect(48f, 32f, 160f, 96f)),
                new KeyValuePair<string, Rect>("arrowL", new Rect(96f, 862f, 54f, 92f)),
                new KeyValuePair<string, Rect>("arrowR", new Rect(1761f, 862f, 55f, 92f)),
            };
            foreach (float x in SpellLoadoutPickerPresenter.L3PlinthCenterX)
            {
                named.Add(new KeyValuePair<string, Rect>("object@" + x, new Rect(x - SpellLoadoutPickerPresenter.L3ObjectMaxW * 0.5f, SpellLoadoutPickerPresenter.L3ObjectTop, SpellLoadoutPickerPresenter.L3ObjectMaxW, SpellLoadoutPickerPresenter.L3ObjectH)));
                named.Add(new KeyValuePair<string, Rect>("plinth@" + x, new Rect(x - plinthW * 0.5f, SpellLoadoutPickerPresenter.L3PlinthTop, plinthW, 131f * SpellLoadoutPickerPresenter.L3PlinthScale)));
            }
            for (int d = 0; d < 7; d++) named.Add(new KeyValuePair<string, Rect>("dot" + d, new Rect(832f + d * 38f, 1010f, 27f, 27f)));
            foreach (Vector2 c in SpellLoadoutPickerPresenter.L3SocketRingCenters)
                named.Add(new KeyValuePair<string, Rect>("ring", new Rect(c.x - 71.5f, c.y - 71.5f, 143f, 143f)));

            for (int i = 0; i < named.Count; i++)
            {
                Rect r = named[i].Value;
                Assert.GreaterOrEqual(r.xMin, SpellLoadoutPickerPresenter.L3SafeArea.xMin, named[i].Key); Assert.GreaterOrEqual(r.yMin, SpellLoadoutPickerPresenter.L3SafeArea.yMin, named[i].Key);
                Assert.LessOrEqual(r.xMax, SpellLoadoutPickerPresenter.L3SafeArea.xMax, named[i].Key); Assert.LessOrEqual(r.yMax, SpellLoadoutPickerPresenter.L3SafeArea.yMax, named[i].Key);
                for (int j = i + 1; j < named.Count; j++)
                    if (named[i].Key == "plinth@" + SpellLoadoutPickerPresenter.L3PlinthCenterX[0] || true)
                    {
                        bool plinthWithOwnObject = named[i].Key.StartsWith("object@") && named[j].Key.StartsWith("plinth@") || named[i].Key.StartsWith("plinth@") && named[j].Key.StartsWith("object@");
                        if (plinthWithOwnObject) continue; // an object stands on its own plinth by design
                        Assert.IsFalse(named[i].Value.Overlaps(named[j].Value), named[i].Key + " overlaps " + named[j].Key);
                    }
            }
        }

        [Test]
        public void DescriptionRect_EndsAboveTheEquipPlate()
        {
            Assert.Less(SpellLoadoutPickerPresenter.L3DescriptionBottom, SpellLoadoutPickerPresenter.L3ButtonBox1.y);
        }

        [Test]
        public void LayoutAudit_OfTheBuiltScene_FindsNoTextOverlapNoTextOutsideItsPlateNoButtonLabelOutside()
        {
            var go = new GameObject("SpellLibraryTextHost");
            _spawned.Add(go);
            var presenter = go.AddComponent<SpellLoadoutPickerPresenter>();
            presenter.Initialize(onBack: null);
            Transform canvas = presenter.CanvasObjectForTests.transform;
            foreach (RectTransform rt in canvas.GetComponentsInChildren<RectTransform>(true).OrderByDescending(r => r.GetComponentsInParent<Transform>(true).Length))
                LayoutRebuilder.ForceRebuildLayoutImmediate(rt);

            foreach (string subtree in new[] { "SpellLibrary3D", "InfoLine", "ConfirmBar" })
            {
                Transform t = canvas.Find(subtree);
                Assert.IsNotNull(t, subtree);
                LayoutAudit.Report report = LayoutAudit.Scan(t);
                Assert.AreEqual(0, report.TextOverlaps, subtree + ": overlapping texts");
                Assert.AreEqual(0, report.TextOutsidePlate, subtree + ": text outside its plate");
                Assert.AreEqual(0, report.ButtonLabelsOutside, subtree + ": button label outside its button");
                Assert.AreEqual(0, report.ActiveOldLayers, subtree + ": an old / legacy layer is drawn");
            }
        }
    }
}
