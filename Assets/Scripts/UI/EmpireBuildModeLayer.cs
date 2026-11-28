using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>CR-101: the grid lines of the build mode (one quad per line, scene space). Only enabled while the build mode is on.</summary>
    public sealed class EmpireGridGraphic : MaskableGraphic
    {
        private EmpireGrid _grid;
        public void Set(EmpireGrid g) { _grid = g; raycastTarget = false; SetVerticesDirty(); }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (_grid == null) return;
            float w = LivingPaths.SceneW, h = LivingPaths.SceneH;
            Color c = new Color(1f, 1f, 1f, 0.12f);      // CR-353: 12 percent, build mode only
            for (int x = 0; x <= _grid.Cols; x++) Line(vh, new Vector2(_grid.Origin.x + x * _grid.CellSize, _grid.Origin.y), new Vector2(_grid.Origin.x + x * _grid.CellSize, _grid.Origin.y + _grid.Rows * _grid.CellHeight), c, w, h);
            for (int y = 0; y <= _grid.Rows; y++) Line(vh, new Vector2(_grid.Origin.x, _grid.Origin.y + y * _grid.CellHeight), new Vector2(_grid.Origin.x + _grid.Cols * _grid.CellSize, _grid.Origin.y + y * _grid.CellHeight), c, w, h);
        }

        private static void Line(VertexHelper vh, Vector2 a, Vector2 b, Color c, float w, float h)
        {
            Vector2 p0 = new Vector2(a.x - w * 0.5f, h * 0.5f - a.y), p1 = new Vector2(b.x - w * 0.5f, h * 0.5f - b.y);
            Vector2 d = (p1 - p0).normalized, n = new Vector2(-d.y, d.x) * 1f;
            int i = vh.currentVertCount;
            vh.AddVert(p0 - n, c, Vector4.zero); vh.AddVert(p0 + n, c, Vector4.zero); vh.AddVert(p1 + n, c, Vector4.zero); vh.AddVert(p1 - n, c, Vector4.zero);
            vh.AddTriangle(i, i + 1, i + 2); vh.AddTriangle(i, i + 2, i + 3);
        }
    }

    /// <summary>
    /// CR-101: the drawn half of the build mode: the grid, the fixed-building footprints, the ghost (green valid / red invalid tint, a gentle pulse unless Reduced Motion) with a faint marker where a Moving
    /// building stood, and the reason text. All state lives in <see cref="EmpireBuildMode"/>; this only copies it onto Images.
    /// </summary>
    public sealed class EmpireBuildModeLayer
    {
        private readonly EmpireBuildMode _mode;
        private readonly RectTransform _root;
        private readonly Image _ghost, _origin;
        private readonly GameObject _grid;
        private readonly Image[] _fixedMarks;
        public Text Reason;                                                                 // set by the view (HUD text under the buttons)

        private static Vector2 ToLocal(Vector2 p) => new Vector2(p.x - LivingPaths.SceneW * 0.5f, LivingPaths.SceneH * 0.5f - p.y);

        public EmpireBuildModeLayer(RectTransform root, EmpireBuildMode mode)
        {
            _root = root; _mode = mode;
            var gridGo = new GameObject("Grid", typeof(RectTransform), typeof(CanvasRenderer), typeof(EmpireGridGraphic));     // CR-130: a custom Graphic does not pull in its CanvasRenderer by itself (Image does)
            gridGo.transform.SetParent(root, false);
            var gr = (RectTransform)gridGo.transform; gr.anchorMin = gr.anchorMax = gr.pivot = new Vector2(0.5f, 0.5f); gr.sizeDelta = new Vector2(LivingPaths.SceneW, LivingPaths.SceneH);
            gridGo.GetComponent<EmpireGridGraphic>().Set(mode.Grid);
            _grid = gridGo;
            _fixedMarks = new Image[EmpireGrid.FixedKinds.Length];
            for (int i = 0; i < _fixedMarks.Length; i++) _fixedMarks[i] = NewRect("Fixed_" + EmpireGrid.FixedKinds[i], new Color(0.3f, 0.5f, 0.95f, 0.22f));
            _origin = NewRect("MoveOrigin", new Color(1f, 1f, 1f, 0.16f));
            _ghost = NewRect("Ghost", new Color(0.3f, 0.85f, 0.4f, 0.45f));
            SetVisible(false);
        }

        private Image NewRect(string name, Color c)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(_root, false);
            var r = (RectTransform)go.transform; r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
            Image im = go.GetComponent<Image>(); im.color = c; im.raycastTarget = false; return im;
        }

        private void Place(Image im, Rect scene) { var r = im.rectTransform; r.sizeDelta = scene.size; r.anchoredPosition = ToLocal(scene.center); }

        public void SetVisible(bool on) { _grid.SetActive(on); if (!on) { _ghost.enabled = false; _origin.enabled = false; foreach (Image m in _fixedMarks) m.enabled = false; } }

        /// <summary>Copies the mode onto the Images. <paramref name="fixedAnchor"/> gives the current anchor of a fixed building (false = unknown).</summary>
        public void Tick(bool reduceMotion, float time, System.Func<string, (bool ok, Vector2Int anchor)> fixedAnchor)
        {
            SetVisible(_mode.Enabled);
            if (!_mode.Enabled) return;
            for (int i = 0; i < _fixedMarks.Length; i++)
            {
                var fa = fixedAnchor(EmpireGrid.FixedKinds[i]);
                _fixedMarks[i].enabled = fa.ok;
                if (fa.ok) Place(_fixedMarks[i], _mode.Grid.ScenePx(_mode.Grid.Footprint(EmpireGrid.FixedKinds[i], fa.anchor)));
            }
            bool active = _mode.State != BuildModeState.Idle;
            _ghost.enabled = active; _origin.enabled = active && _mode.State == BuildModeState.Moving;
            if (!active) { if (Reason != null) Reason.text = string.Empty; return; }
            Place(_ghost, _mode.Grid.ScenePx(_mode.Grid.Footprint(_mode.Kind, _mode.Ghost)));
            if (_origin.enabled) Place(_origin, _mode.Grid.ScenePx(_mode.Grid.Footprint(_mode.Kind, _mode.OriginAnchor)));
            PlacementCheck check = _mode.GhostCheck;
            bool ok = check == PlacementCheck.Ok;
            float pulse = reduceMotion ? 0f : 0.08f * Mathf.Sin(time * 5f);               // Reduced Motion: a steady tint
            _ghost.color = ok ? new Color(0.3f, 0.85f, 0.4f, 0.45f + pulse) : new Color(0.9f, 0.25f, 0.25f, 0.5f + pulse);
            if (Reason != null) Reason.text = ok ? string.Empty : ReasonText(check);
        }

        public static string ReasonText(PlacementCheck c)
        {
            switch (c)
            {
                case PlacementCheck.OutOfGrid: return "Outside the city grid";
                case PlacementCheck.NotBuildable: return "Not buildable land";
                case PlacementCheck.Overlap: return "Another building is there";
                case PlacementCheck.OnFixed: return "The Castle and Gate cannot be built over";
                case PlacementCheck.FixedBuilding: return "This building is fixed";
                default: return string.Empty;
            }
        }
    }
}
