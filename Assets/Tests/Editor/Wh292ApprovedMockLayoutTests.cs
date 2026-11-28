using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>WH-292: relationships taken from UX55, not copied pixel constants.</summary>
    public class Wh292ApprovedMockLayoutTests
    {
        private static Rect WorldRect(RectTransform rt, RectTransform canvas)
        {
            Vector3[] corners = new Vector3[4];
            rt.GetWorldCorners(corners);
            Vector3 min = canvas.InverseTransformPoint(corners[0]);
            Vector3 max = canvas.InverseTransformPoint(corners[2]);
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        [Test]
        public void FieldOperations_AllManifestTilesBuildInsideCanvasWithoutOverlap()
        {
            var canvasGo = new GameObject("Wh292_FieldOperationsCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            try
            {
                Canvas canvas = canvasGo.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
                var tabs = FieldOperationsHubKit.Tiles
                    .Select(t => (t.Label, (UnityAction)(() => { })))
                    .ToArray();
                FieldOperationsHubKit.Build(canvas.transform, tabs, _ => { }, _ => string.Empty);
                Canvas.ForceUpdateCanvases();

                Transform hub = canvas.transform.Find("FieldOperationsHub");
                Assert.IsNotNull(hub);
                Button[] tiles = hub.GetComponentsInChildren<Button>(false)
                    .Where(b => b.name.StartsWith("Tile_", StringComparison.Ordinal))
                    .ToArray();
                Assert.AreEqual(FieldOperationsHubKit.Tiles.Length, tiles.Length);
                var rects = new List<Rect>();
                foreach (Button tile in tiles)
                {
                    RectTransform rt = (RectTransform)tile.transform;
                    Rect r = WorldRect(rt, (RectTransform)canvas.transform);
                    Assert.Greater(r.width, 0f, tile.name);
                    Assert.Greater(r.height, 0f, tile.name);
                    rects.Add(r);
                }
                for (int i = 0; i < rects.Count; i++)
                    for (int j = i + 1; j < rects.Count; j++)
                        Assert.IsFalse(rects[i].Overlaps(rects[j]), tiles[i].name + " overlaps " + tiles[j].name);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(canvasGo);
            }
        }
    }
}
