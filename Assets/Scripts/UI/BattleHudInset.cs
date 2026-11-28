using System;
using System.Collections.Generic;
using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// CR-923 / CR-930 / CR-935: the Battle HUD bands AND the board (floor, lanes, plinths, unit pieces, hand dock) are moved into the same inset frame as every other screen (<see cref="CanvasFrameInsets"/>: the 1920 x 1080
    /// frame centred on the canvas, the device safe area, 24 px on a landscape phone), so a wide phone no longer stretches the board horizontally (about 1.25 x at 20:9) and the hand dock stays aligned with the lanes. Only the
    /// full-bleed pieces stay as they are: the arena backdrop and shades (by name) and any piece anchored over the whole canvas (the Result overlay, dim washes), except the stage floor and the VFX stage, which belong to the board.
    /// The pieces are direct children of BattlePresentationRoot placed by anchor fractions of the canvas, so nothing is reparented and no offset is edited: each piece keeps its own base anchors (read again whenever a layout pass
    /// re-places it) and the shown anchors are the base mapped into the frame (<see cref="CanvasFrameInsets.MapAnchor"/>). At 1920 x 1080 on a desktop every inset is 0 and the map is the identity.
    /// NO PER-FRAME WORK (CR-935): <see cref="Step"/> runs the pass over the children only when (a) the canvas size or the inset (safe area) changed, (b) <see cref="MarkDirty"/> was called (the layout profile code calls it
    /// after a pass), or (c) the child count changed. Every other frame it compares three numbers and returns.
    /// </summary>
    public sealed class BattleHudInset : MonoBehaviour
    {
        /// <summary>Direct children that stay full-bleed whatever their anchors: the backdrop and the shades (exact names).</summary>
        public static readonly string[] FullBleedNames = { "ArenaBackdrop", "Background", "BoardShade", "StageShade", "Vignette", "Dark" };

        /// <summary>Full-canvas anchored pieces that belong to the board and so DO move into the frame.</summary>
        public static readonly string[] BoardFullNames = { "ArenaStageFloor", "VfxStage" };

        public static bool IsFullBleedName(string name) => Array.IndexOf(FullBleedNames, name) >= 0;

        /// <summary>Plain: anchored over (nearly) the whole canvas.</summary>
        public static bool CoversCanvas(Vector2 anchorMin, Vector2 anchorMax) => anchorMin.x <= 0.01f && anchorMin.y <= 0.01f && anchorMax.x >= 0.99f && anchorMax.y >= 0.99f;

        /// <summary>Plain: whether a direct child moves into the frame (the backdrop and any other full-canvas piece do not; the stage floor and the VFX stage do).</summary>
        public static bool IsInset(string name, Vector2 baseAnchorMin, Vector2 baseAnchorMax)
        {
            if (string.IsNullOrEmpty(name) || IsFullBleedName(name)) return false;
            return !CoversCanvas(baseAnchorMin, baseAnchorMax) || Array.IndexOf(BoardFullNames, name) >= 0;
        }

        /// <summary>Extra pieces the owner of the HUD names by reference (HOME / LEAVE and SPEED buttons), used when they are direct children of the root.</summary>
        public Func<RectTransform[]> Extras;

        private struct Rec { public Vector2 baseMin, baseMax, appliedMin, appliedMax; }
        private readonly Dictionary<RectTransform, Rec> _recs = new Dictionary<RectTransform, Rec>();
        private RectTransform _root;
        private bool _logged, _dirty = true;
        private int _lastChildCount = -1;
        private Vector2 _lastSize = new Vector2(-1f, -1f);
        private Vector4 _lastInset = new Vector4(float.NaN, 0f, 0f, 0f);
        private readonly List<RectTransform> _tracked = new List<RectTransform>();

        /// <summary>CR-963: the canvas size and inset of the last pass (the base of every position that code computes in authored frame px); (0,0) / zero before the first pass.</summary>
        public Vector2 LastSize => _lastSize.x > 0f ? _lastSize : Vector2.zero;
        public Vector4 LastInset => float.IsNaN(_lastInset.x) ? Vector4.zero : _lastInset;

        /// <summary>How many full passes over the children ran (a test reads it: it must not grow while nothing changed).</summary>
        public int Passes { get; private set; }

        /// <summary>A layout pass (or any code that re-placed a piece) calls this: the next <see cref="Step"/> maps the pieces once.</summary>
        public void MarkDirty() { _dirty = true; }

        private void Rescan()
        {
            _tracked.Clear();
            foreach (Transform ct in _root)
            {
                var r = ct as RectTransform; if (r == null) continue;
                if (_recs.ContainsKey(r) || IsInset(r.name, r.anchorMin, r.anchorMax)) _tracked.Add(r);      // a piece already mapped stays tracked (its shown anchors are no longer the full canvas)
            }
            if (Extras != null) { RectTransform[] ex = Extras(); if (ex != null) foreach (RectTransform r in ex) if (r != null && r.parent == _root && !_tracked.Contains(r)) _tracked.Add(r); }
        }

        private void LateUpdate()
        {
            if (_root == null) _root = transform as RectTransform;
            if (_root == null) return;
            Vector2 size = _root.rect.size;
            if (size.x <= 0f || size.y <= 0f) return;
            Step(size, CanvasFrameInsets.For(size.x, size.y, CanvasFit.SafeInsetsNow(), Application.isMobilePlatform));
        }

        /// <summary>One frame: returns true when it ran the pass over the children (and false, doing nothing else, when nothing changed). Public so a test can drive it.</summary>
        public bool Step(Vector2 size, Vector4 inset)
        {
            if (_root == null) _root = transform as RectTransform;
            if (_root == null) return false;
            int childCount = _root.childCount;
            if (!_dirty && childCount == _lastChildCount && size == _lastSize && inset == _lastInset) return false;
            _dirty = false; _lastChildCount = childCount; _lastSize = size; _lastInset = inset;
            Passes++;
            Rescan();
            for (int i = 0; i < _tracked.Count; i++)
            {
                RectTransform b = _tracked[i];
                if (b == null) continue;
                bool known = _recs.TryGetValue(b, out Rec r);
                if (!known || b.anchorMin != r.appliedMin || b.anchorMax != r.appliedMax) { r.baseMin = b.anchorMin; r.baseMax = b.anchorMax; }
                Vector2 mn = CanvasFrameInsets.MapAnchor(r.baseMin, size, inset), mx = CanvasFrameInsets.MapAnchor(r.baseMax, size, inset);
                if (b.anchorMin != mn) b.anchorMin = mn;
                if (b.anchorMax != mx) b.anchorMax = mx;
                r.appliedMin = b.anchorMin; r.appliedMax = b.anchorMax;
                _recs[b] = r;
            }
            if (!_logged)
            {
                _logged = true;
                Debug.Log("[SAFEAREA] canvas=Battle aspect=" + CanvasFrameInsets.AspectLabel(Screen.width, Screen.height) + " insetL=" + Mathf.RoundToInt(inset.x) + " insetR=" + Mathf.RoundToInt(inset.z) + " insetT=" + Mathf.RoundToInt(inset.y) + " insetB=" + Mathf.RoundToInt(inset.w) + " bands=" + _tracked.Count + " scope=hud+board");
            }
            if (_recs.Count > 600) { var dead = new List<RectTransform>(); foreach (RectTransform k in _recs.Keys) if (k == null) dead.Add(k); foreach (RectTransform k in dead) _recs.Remove(k); }
            return true;
        }
    }
}
