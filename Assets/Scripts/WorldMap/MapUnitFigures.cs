using System;
using System.Collections.Generic;
using UnityEngine;
using MyriadOfDragons.UI;

namespace MyriadOfDragons.WorldMap
{
    /// <summary>
    /// CR-695 (P695) = P680 step 2: the commander's march and up to two other marches show an animated 3D figure (<see cref="FigureBillboard"/>, FR-461) instead of the static token sprite. Plain logic only here: the
    /// config (Resources/Config/map_unit_clips.json: the figure id and the clip names, so the locomotion clips can be swapped in without code), the pure selection of which units get a figure, and the per-unit
    /// slot that owns one billboard. The map view calls <see cref="Tick"/> every frame. No figure is created under Reduced Motion (the sprite token stays, with its MapUnitMotion bob); the API itself caps the live
    /// count at 4 (2 on the Low tier) and returns null when the cap is hit or the prefab is not loaded yet: the slot keeps the sprite and retries.
    /// </summary>
    public static class MapUnitFigureConfig
    {
        public const string Resource = "Config/map_unit_clips";

        [Serializable]
        public sealed class Data
        {
            public string figure = "hooded_rogue";      // the commander's avatar figure id is not exposed to the map: a default from Resources
            public string marchClip = "clip_fighting_idle";      // clip_walk / clip_running when the locomotion clips exist (clips3): change it here
            public int maxFigures = 3;      // the commander's march and up to two others
            public float sizePx = 120f;      // the billboard's side at 1x zoom
            public bool mirrorWhenLeft = true;      // the figure faces right: it is flipped when the march heads left
            public float retrySeconds = 0.25f, giveUpSeconds = 12f;
            public int formationFigures = 5;
            public int lowFormationFigures = 2;
        }

        private static Data _cached;
        private static Data _formationCached;
        public static Data Current
        {
            get
            {
                if (_cached != null) return _cached;
                try { TextAsset a = Resources.Load<TextAsset>(Resource); if (a != null) _cached = Parse(a.text); } catch (Exception) { }
                return _cached ?? (_cached = new Data());
            }
        }

        public static Data Formation
        {
            get
            {
                if (_formationCached != null) return _formationCached;
                try { TextAsset a = Resources.Load<TextAsset>("Config/map_march_formation"); if (a != null) _formationCached = Parse(a.text); } catch (Exception) { }
                return _formationCached ?? (_formationCached = new Data());
            }
        }

        public static Data Parse(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return new Data();
            try { Data d = JsonUtility.FromJson<Data>(json); return d ?? new Data(); } catch (Exception) { return new Data(); }
        }

        public static void ResetForTests() { _cached = null; _formationCached = null; }
    }

    public static class MapUnitFigureRules
    {
        /// <summary>Which units get a figure: only those that are still marching and on screen; the player's own first (the commander's march), then the others in order; at most <paramref name="max"/>. Returns the chosen indexes.</summary>
        public static List<int> Select(IList<bool> mine, IList<bool> marching, IList<bool> onScreen, int max) => Select(mine, marching, onScreen, max, new List<int>());

        /// <summary>The same selection into a list the caller reuses (cleared first): no allocation per frame.</summary>
        public static List<int> Select(IList<bool> mine, IList<bool> marching, IList<bool> onScreen, int max, List<int> chosen)
        {
            chosen.Clear();
            if (mine == null || max <= 0) return chosen;
            for (int pass = 0; pass < 2; pass++)
                for (int i = 0; i < mine.Count && chosen.Count < max; i++)
                {
                    bool eligible = marching[i] && onScreen[i];
                    if (eligible && mine[i] == (pass == 0)) chosen.Add(i);
                }
            return chosen;
        }

        /// <summary>CR-726: the give-up budget only grows by the seconds since the previous non-cap failure (a first failure adds 0).</summary>
        public static float AddFailTime(float spent, float sinceLastFail) => spent + Mathf.Max(0f, sinceLastFail);
        public static bool GaveUp(float spent, float budget) => spent >= budget;

        /// <summary>The animator speed of the march figure from the march speed in plane units a second (about 60 a second is a normal pace); 0.5 to 1.6.</summary>
        public static float AnimSpeed(float planeSpeed) => Mathf.Clamp(planeSpeed / 60f, 0.5f, 1.6f);

        /// <summary>Plain flip rule: +1 as drawn (facing right), -1 when the march heads left and mirroring is on.</summary>
        public static float FlipX(bool headingRight, bool mirrorWhenLeft) => headingRight || !mirrorWhenLeft ? 1f : -1f;
    }

    /// <summary>One unit's billboard slot: tries to create the figure (retrying while the prefab loads), follows the token, and disposes on arrival, when it leaves the viewport, or when the unit goes.</summary>
    public sealed class MapUnitFigureSlot
    {
        private FigureBillboard _bb;
        private float _nextTry, _lastFail = -1f, _failSeconds;
        private bool _gaveUp;
        private string _unitType, _tokenId, _state;
        private float _animOffset;
        public bool Active => _bb != null && _bb.View != null;
        public RectTransform Rect => _bb != null && _bb.View != null ? (RectTransform)_bb.View.transform : null;

        /// <summary>Wanted this frame at <paramref name="screen"/> (the parent's anchored coordinates, y already negated): creates or updates the figure. Returns true while a figure stands in for the sprite.</summary>
        public bool Tick(bool wanted, RectTransform parent, Vector2 anchoredPos, bool headingRight, float zoom, float planeSpeed)
        {
            return Tick(wanted, parent, anchoredPos, headingRight, zoom, planeSpeed, "infantry", string.Empty, "march", false);
        }

        public bool Tick(bool wanted, RectTransform parent, Vector2 anchoredPos, bool headingRight, float zoom, float planeSpeed, string unitType, string tokenId, string state, bool sprinting)
        {
            string previousState = _state;
            _unitType = MapUnitClipConfig.Normalize(unitType);
            _tokenId = tokenId;
            _state = state;
            _animOffset = MapUnitClipConfig.Offset(tokenId);
            MapUnitFigureConfig.Data cfg = MapUnitFigureConfig.Current;
            if (!wanted || MotionPolicy.ReduceMotion) { Release(); return false; }
            if (_bb == null)
            {
                if (_gaveUp) return false;
                float now = Time.unscaledTime;
                if (now < _nextTry) return false;
                _nextTry = now + Mathf.Max(0.05f, cfg.retrySeconds);
                // CR-726 (P726): a full cap (4, or 2 on the Low tier) means WAIT: it does not use up the give-up budget, which only counts the time Create keeps failing for another reason (the prefab not loading)
                if (!FigureBillboard.CanCreate(DeviceTiers.Current, FigureBillboard.LiveCount)) { _lastFail = -1f; return false; }
                string figureId = MapUnitClipConfig.FigureFor(_unitType);
                string clip = MapUnitClipConfig.ClipFor(_unitType, state, tokenId, sprinting);
                if (string.IsNullOrEmpty(figureId)) figureId = cfg.figure;
                if (string.IsNullOrEmpty(clip)) clip = cfg.marchClip;
                _bb = FigureBillboard.Create(parent, figureId, clip, cfg.sizePx, true);
                if (_bb == null)
                {
                    _failSeconds = MapUnitFigureRules.AddFailTime(_failSeconds, _lastFail < 0f ? 0f : now - _lastFail);
                    _lastFail = now;
                    if (MapUnitFigureRules.GaveUp(_failSeconds, cfg.giveUpSeconds)) _gaveUp = true;
                    return false;
                }
                _lastFail = -1f;
                var r0 = (RectTransform)_bb.View.transform; r0.anchorMin = r0.anchorMax = new Vector2(0.5f, 0.5f); r0.pivot = new Vector2(0.5f, 0.167f); r0.SetAsLastSibling();
            }
            RectTransform r = (RectTransform)_bb.View.transform;
            float size = cfg.sizePx * Mathf.Max(0.5f, zoom);
            r.sizeDelta = new Vector2(size, size); r.anchoredPosition = anchoredPos;
            r.localScale = new Vector3(MapUnitFigureRules.FlipX(headingRight, cfg.mirrorWhenLeft), 1f, 1f);
            string nextClip = MapUnitClipConfig.ClipFor(_unitType, state, tokenId, sprinting);
            if (string.IsNullOrEmpty(nextClip)) nextClip = state == "march" ? cfg.marchClip : null;
            if (!string.IsNullOrEmpty(nextClip) && state != previousState)
            {
                _bb.SetClip(nextClip, _animOffset);
                Debug.Log("[MAPANIM] unit=" + _unitType + " state=" + state + " clip=" + nextClip);
            }
            _bb.SetSpeed(MapUnitFigureRules.AnimSpeed(planeSpeed));
            return true;
        }

        public void Release()
        {
            if (_bb != null) { _bb.Dispose(); _bb = null; }
            _gaveUp = false; _failSeconds = 0f; _lastFail = -1f;      // CR-726: a fresh attempt window (and a fresh budget) next time it is wanted
            _state = null;
        }
    }
}
