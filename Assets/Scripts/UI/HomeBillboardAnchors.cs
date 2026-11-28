using System;
using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>CR-479b: life anchors of a billboard building (Academy, Storage, Training Grounds, Quarry) as FRACTIONS of its sprite rect: u across (0 left, 1 right), v up (0 bottom, 1 top). Plain data and plain functions, so EditMode can check every anchor lies inside the unit rect.</summary>
    [Serializable] public sealed class FractionPoint { public float u, v; }
    [Serializable] public sealed class FractionBuilding { public string id; public FractionPoint[] banners, torches, smoke, windows; }
    [Serializable] public sealed class FractionFile { public FractionBuilding[] fractions; }

    public static class HomeBillboardAnchors
    {
        public static FractionBuilding[] Parse(string json)
        {
            if (string.IsNullOrEmpty(json)) return null;
            try { FractionFile f = JsonUtility.FromJson<FractionFile>(json); return f != null ? f.fractions : null; } catch (Exception) { return null; }
        }

        public static FractionBuilding[] Load()
        {
            TextAsset ta = Resources.Load<TextAsset>(EmpireWorldPilot.AnchorsResource);
            return ta != null ? Parse(ta.text) : null;
        }

        public static FractionBuilding Find(FractionBuilding[] all, string id)
        {
            if (all != null) foreach (FractionBuilding b in all) if (b != null && b.id == id) return b;
            return null;
        }

        public static bool InUnit(FractionPoint p) => p != null && p.u >= 0f && p.u <= 1f && p.v >= 0f && p.v <= 1f;

        /// <summary>Every point of a building, in the order banners, torches, smoke, windows.</summary>
        public static System.Collections.Generic.IEnumerable<FractionPoint> AllPoints(FractionBuilding b)
        {
            foreach (FractionPoint[] list in new[] { b.banners, b.torches, b.smoke, b.windows })
                if (list != null) foreach (FractionPoint p in list) yield return p;
        }

        /// <summary>The world position of a fraction point on a sprite quad standing at <paramref name="basePos"/> (bottom centre) facing the camera yaw.</summary>
        public static Vector3 WorldOf(Vector3 basePos, float yawDegrees, float width, float height, FractionPoint p)
            => basePos + Quaternion.Euler(0f, yawDegrees, 0f) * new Vector3((p.u - 0.5f) * width, p.v * height, 0f);
    }
}
