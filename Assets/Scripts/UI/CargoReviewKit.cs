using MyriadOfDragons.Frontier;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>CR-244: the UX205 Cargo Mission screen for the review build, built from ExpeditionScreens3DV1 (Plaque_Title_Cargo, Row_Convoy_Normal / Selected, Panel_Convoy_Detail, Button_Cargo_*), text in the
    /// plates' measured windows. Demo convoys: Alpha accepted, Beta en route, Gamma delivered with 600 Gold + 400 Materials. Rects are 1920x1080 frame px (top-left origin).</summary>
    public static class CargoReviewKit
    {
        private const string K = "ExpeditionScreens3DV1", Fields = "UI/plate_text_fields_expeditionscreens3dv1";
        private static readonly Color Gold = Guild3D.Gold, Ivory = Guild3D.Ivory;
        private static int _selected = 1;
        private static string _note;

        private static readonly System.DateTime DemoEnd = System.DateTime.UtcNow.AddMinutes(47);      // Beta's demo end time: a live countdown from here

        /// <summary>An icon piece fitted (aspect kept) inside a well window given in the parent's px.</summary>
        private static void Icon(Transform parent, string piece, Rect win)
        {
            Image im = Guild3D.Piece(parent, piece, K, piece, win.x, win.y, win.width, win.height);
            im.preserveAspect = true;
        }

        /// <summary>A picture covering a window (aspect kept, centre-cropped, never stretched).</summary>
        private static void Picture(Transform parent, string path, Rect win, bool first = true)
        {
            Sprite sp = Resources.Load<Sprite>(path);
            if (sp == null) return;
            var go = new GameObject("Picture", typeof(RectTransform), typeof(RawImage));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform; rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f); rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(win.x, -win.y); rt.sizeDelta = new Vector2(win.width, win.height);
            RawImage ri = go.GetComponent<RawImage>(); ri.texture = sp.texture; ri.raycastTarget = false;
            float boxA = win.width / win.height, picA = sp.rect.width / sp.rect.height;
            Rect uv = new Rect(sp.rect.x / sp.texture.width, sp.rect.y / sp.texture.height, sp.rect.width / sp.texture.width, sp.rect.height / sp.texture.height);
            if (picA > boxA) { float k = boxA / picA; uv.x += uv.width * (1f - k) * 0.5f; uv.width *= k; }
            else { float k = picA / boxA; uv.y += uv.height * (1f - k) * 0.5f; uv.height *= k; }
            ri.uvRect = uv;
            if (first) go.transform.SetAsFirstSibling();      // under the plate's frame is not possible (the plate is the parent): the picture sits first among the plate's children
        }

        internal static string Countdown()
        {
            System.TimeSpan left = DemoEnd - System.DateTime.UtcNow;
            if (left < System.TimeSpan.Zero) left = System.TimeSpan.Zero;
            return left.TotalHours >= 1d ? (int)left.TotalHours + "h " + left.Minutes.ToString("00") + "m" : left.Minutes + "m " + left.Seconds.ToString("00") + "s";
        }

        public static void Build(Transform parent, System.Action onChanged)
        {
            Transform old = parent.Find("CargoReviewKit"); if (old != null) Object.DestroyImmediate(old.gameObject);
            var go = new GameObject("CargoReviewKit", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f); rt.sizeDelta = new Vector2(1920f, 1080f); rt.anchoredPosition = Vector2.zero;
            Transform r = go.transform;
            go.AddComponent<CargoLiveTimer>().Init(onChanged);
            ExpeditionKit.AddFullScreen(r, ExpeditionKit.CargoBackdrop, ExpeditionKit.CargoShell, 0, false);      // the backdrop only: the baked shell carries its own title bar

            float tw = 700f, th = 700f * 158f / 818f;
            Image title = Guild3D.Piece(r, "Title", K, "Plaque_Title_Cargo", 190f, 150f, tw, th);
            PlateField tf = PlateTextField.Load("Plaque_Title_Cargo", "title_window", Fields);
            Text tt = Guild3D.Label(title.transform, "TitleText", StringTable.T("cargoreviewkit.cargo", "CARGO"), tf.x0 * tw, tf.y0 * th, (tf.x1 - tf.x0) * tw, (tf.y1 - tf.y0) * th, 52, Gold, true);
            tt.resizeTextMinSize = 20;

            CargoRunService svc = CargoRuns.Instance;
            var list = svc.Active;
            if (_selected >= list.Count) _selected = Mathf.Max(0, list.Count - 1);
            string[] name = new string[3], time = new string[3], amount = new string[3], action = new string[3], count = new string[3], route = new string[3], risk = new string[3], rewardIcon = new string[3];
            bool[] active = new bool[3];
            CargoState[] state = new CargoState[3];
            for (int k = 0; k < 3; k++)
            {
                if (k >= list.Count) { name[k] = "-"; time[k] = "-"; amount[k] = "-"; action[k] = "-"; count[k] = "-"; route[k] = "-"; risk[k] = "-"; rewardIcon[k] = "Icon_Reward_Coins"; continue; }
                CargoConvoy cv = list[k]; CargoState st = svc.StateOf(cv); state[k] = st;
                name[k] = cv.name.ToUpperInvariant();
                time[k] = st == CargoState.EnRoute ? CargoRunService.FormatRemaining(svc.RemainingMs(cv)) : st == CargoState.Delivered ? StringTable.T("cargoreviewkit.done", "Done") : CargoRunService.FormatRemaining((long)cv.durationMinutes * 60000L);
                amount[k] = cv.rewardMaterials > 0 ? cv.rewardGold + "/" + cv.rewardMaterials : cv.rewardGold.ToString();
                count[k] = cv.crates.ToString();
                bool known = st != CargoState.Offered;      // SCOUT reveals the route and the risk
                route[k] = known ? cv.route : "???"; risk[k] = known ? CargoRunService.RiskNames[Mathf.Clamp(cv.risk, 0, 2)] : "???";
                rewardIcon[k] = cv.rewardMaterials > 0 || cv.rewardGold >= 300 ? "Icon_Reward_Chest" : "Icon_Reward_Coins";
                action[k] = st == CargoState.Offered ? StringTable.T("cargoreviewkit.scout", "SCOUT") : st == CargoState.Scouted ? StringTable.T("cargoreviewkit.dispatch", "DISPATCH") : st == CargoState.EnRoute ? StringTable.T("cargoreviewkit.en_route", "EN ROUTE") : StringTable.T("cargoreviewkit.claim", "CLAIM");
                active[k] = st != CargoState.EnRoute;
            }
            System.Action<int> act = k =>
            {
                if (k >= list.Count) return;
                CargoConvoy cv = list[k]; CargoState st = svc.StateOf(cv);
                if (st == CargoState.Offered) { svc.Scout(cv.id); _note = StringTable.F("cargoreviewkit.scouted_note", "{0} scouted: {1}, risk {2}.", cv.name, cv.route, CargoRunService.RiskNames[Mathf.Clamp(cv.risk, 0, 2)]); }
                else if (st == CargoState.Scouted) { svc.Dispatch(cv.id); _note = StringTable.F("cargoreviewkit.dispatched_note", "{0} is on the road.", cv.name); }
                else if (st == CargoState.Delivered) { if (svc.Claim(cv.id, CargoRuns.PayToProfile)) _note = StringTable.F("cargoreviewkit.claimed_note", "Claimed {0} Gold{1}.", cv.rewardGold, cv.rewardMaterials > 0 ? " + " + cv.rewardMaterials + " Materials" : string.Empty); }
                else return;
                onChanged?.Invoke();
            };
            for (int i = 0; i < 3; i++)
            {
                if (i >= list.Count) continue;
                int idx = i;
                bool sel = i == _selected;
                float y = 290f + i * 186f, w = 1000f, h = 180f;
                Button row = Guild3D.PieceButton(r, "Row_" + i, K, sel ? "Row_Convoy_Selected" : "Row_Convoy_Normal", 118f, y, w, h, () => { _selected = idx; onChanged?.Invoke(); });
                Rect W(string f) { PlateField p = PlateTextField.Load("Row_Convoy_Normal", f, Fields); return new Rect(p.x0 * w, p.y0 * h, (p.x1 - p.x0) * w, (p.y1 - p.y0) * h); }
                Rect n = W("name_window"); Guild3D.Label(row.transform, "Name", name[i], n.x, n.y, n.width + 120f, n.height, 24, Gold, true, TextAnchor.MiddleLeft);
                for (int s = 1; s <= 3; s++) { Rect e = W("escort_" + s); Guild3D.Label(row.transform, "Escort_" + s, "+", e.x, e.y, e.width, e.height, 22, Ivory, true); }
                Rect pwin = W("picture_window"); Picture(row.transform, i == 0 ? "UI/ExpeditionScreens3DV1/pieces/Picture_Cargo_Crates" : i == 1 ? "UI/ExpeditionScreens3DV1/pieces/Picture_Cargo_Barrels" : "UI/FieldOperations/FO_Tile_Cargo_Picture", pwin);
                Rect cw = W("cargo_window"); Icon(row.transform, "Icon_Cargo_Crate", cw);
                Rect cn = W("count_window"); Text cnt = Guild3D.Label(row.transform, "Count", count[i], cn.x, cn.y, cn.width, cn.height, 18, Ivory, true); cnt.resizeTextForBestFit = true; cnt.resizeTextMinSize = 14;
                Rect rwin = W("reward_window"); Icon(row.transform, rewardIcon[i], rwin);
                Rect t = W("time_window"); Guild3D.Label(row.transform, "Time", time[i], t.x, t.y, t.width + 60f, t.height, 20, Ivory, true, TextAnchor.MiddleLeft);
                Rect a = W("amount_window"); Text at = Guild3D.Label(row.transform, "Amount", amount[i], a.x, a.y, a.width, a.height, 18, Ivory, true); at.resizeTextForBestFit = true; at.resizeTextMinSize = 18; at.resizeTextMaxSize = 20; at.horizontalOverflow = HorizontalWrapMode.Overflow;
                Rect b = W("button_window");
                Image bi = Guild3D.Piece(row.transform, "Btn", K, active[i] ? "Button_Cargo_Blue_Normal" : "Button_Cargo_Grey_Normal", b.x, b.y, b.width, b.height);
                Guild3D.Label(bi.transform, "Text", action[i], 0f, 0f, b.width, b.height, 20, Color.white, true);
                { Button rb = bi.gameObject.AddComponent<Button>(); rb.targetGraphic = bi; rb.transition = Selectable.Transition.None; bi.raycastTarget = true; rb.interactable = active[i]; int ai = i; rb.onClick.AddListener(() => { _selected = ai; act(ai); }); }
            }

            const float DX = 1180f, DY = 200f, DW = 560f, DH = 560f * 917f / 582f;
            Guild3D.Piece(r, "Detail", K, "Panel_Convoy_Detail", DX, DY, DW, DH);
            Rect D(string f) { PlateField p = PlateTextField.Load("Panel_Convoy_Detail", f, Fields); return new Rect(DX + p.x0 * DW, DY + p.y0 * DH, (p.x1 - p.x0) * DW, (p.y1 - p.y0) * DH); }
            Rect ts = D("title_strip"); Guild3D.Label(r, "DetailTitle", name[_selected], ts.x, ts.y, ts.width, ts.height, 24, Gold, true);
            // the picture window stays empty until the UX-229 art lands
            Rect tx = D("text_window"); bool detailKnown = _selected < list.Count && state[_selected] != CargoState.Offered;      // P2681: an unscouted convoy shows no "???" lines: it says how to learn them
            string detailLines = detailKnown ? StringTable.F("cargoreviewkit.route_risk", "Route: {0}\nRisk: {1}", route[_selected], risk[_selected]).Replace("\\n", "\n") : StringTable.T("cargoreviewkit.scout_to_reveal", "Scout this convoy to reveal its route and risk.");
            Text d = Guild3D.Label(r, "DetailText", detailLines, tx.x, tx.y, tx.width, tx.height, 20, Ivory, false, TextAnchor.UpperLeft); d.horizontalOverflow = HorizontalWrapMode.Wrap;
            for (int s = 1; s <= 3; s++) { Rect e = D("escort_" + s); Guild3D.Label(r, "DetailEscort_" + s, "+", e.x, e.y, e.width, e.height, 26, Ivory, true); }
            Picture(r, "UI/ExpeditionScreens3DV1/pieces/Picture_Cargo_Harbour_Wide", D("picture_window"), false);
            Icon(r, "Icon_Cargo_Crate", D("cargo_window"));
            Rect dc = D("count_window"); Text dct = Guild3D.Label(r, "DetailCount", count[_selected], dc.x, dc.y, dc.width, dc.height, 18, Ivory, true); dct.resizeTextForBestFit = true; dct.resizeTextMinSize = 14;
            Icon(r, rewardIcon[_selected], D("reward_window"));
            Rect tm = D("time_window"); Guild3D.Label(r, "DetailTime", time[_selected], tm.x, tm.y, tm.width, tm.height, 22, Ivory, true, TextAnchor.MiddleLeft);
            Rect am = D("amount_window"); Guild3D.Label(r, "DetailAmount", amount[_selected], am.x, am.y, am.width, am.height, 22, Ivory, true, TextAnchor.MiddleRight);
            Rect bt = D("button_window"); bool bigActive = _selected < list.Count && state[_selected] != CargoState.EnRoute;
            Image big = Guild3D.Piece(r, "DetailButton", K, "Button_Cargo_Blue_Wide", bt.x, bt.y, bt.width, bt.height);
            string bigText = _selected >= list.Count ? "-" : state[_selected] == CargoState.Offered ? StringTable.T("cargoreviewkit.scout", "SCOUT") : state[_selected] == CargoState.Scouted ? StringTable.T("cargoreviewkit.assign_and_dispatch", "ASSIGN AND DISPATCH") : state[_selected] == CargoState.EnRoute ? StringTable.T("cargoreviewkit.en_route", "EN ROUTE") : StringTable.T("cargoreviewkit.claim", "CLAIM");
            Guild3D.Label(big.transform, "Text", bigText, 0f, 0f, bt.width, bt.height, 24, Color.white, true);
            { if (!bigActive) big.color = new Color(0.72f, 0.74f, 0.80f, 1f); Button bb = big.gameObject.AddComponent<Button>(); bb.targetGraphic = big; bb.transition = Selectable.Transition.None; big.raycastTarget = true; bb.interactable = bigActive; int sel0 = _selected; bb.onClick.AddListener(() => act(sel0)); }

            // P2600: NEW CARGO RUN under the convoy list, and the active run's progress beside it
            Button newRun = Guild3D.PieceButton(r, "Btn_NewCargoRun", K, "Button_Cargo_Blue_Wide", 118f, 862f, 420f, 84f, () =>
            {
                CargoNewRunResult res = svc.NewRun(out CargoConvoy added);
                if (res == CargoNewRunResult.Added) { _selected = svc.Active.Count - 1; _note = StringTable.F("cargoreviewkit.new_run_added", "{0} is offered. Scout it first.", added.name); }
                else if (res == CargoNewRunResult.AtCap) _note = StringTable.T("cargoreviewkit.new_run_cap", "Three convoys are already active.");
                else _note = StringTable.F("cargoreviewkit.new_run_wait", "Next cargo run in {0}.", CargoRunService.FormatRemaining(svc.NewRunRemainingMs()));
                onChanged?.Invoke();
            });
            Guild3D.Label(newRun.transform, "Text", StringTable.T("cargoreviewkit.new_cargo_run", "NEW CARGO RUN"), 0f, 0f, 420f, 84f, 24, Color.white, true);
            if (!string.IsNullOrEmpty(_note)) Guild3D.Label(r, "NewRunNote", _note, 560f, 960f, 640f, 36f, 20, Ivory, false, TextAnchor.MiddleLeft);
            Image labelPlate = new GameObject("ActiveRunLabelPlate", typeof(RectTransform), typeof(Image)).GetComponent<Image>();      // the approved board (af65422a7): the label stands on a flat dark plate
            labelPlate.transform.SetParent(r, false); Guild3D.PlaceTopLeft(labelPlate.rectTransform, 552f, 862f, 576f, 40f); labelPlate.color = new Color(0.04f, 0.07f, 0.12f, 0.92f); labelPlate.raycastTarget = false;
            CargoConvoy enRoute = null; for (int k = 0; k < list.Count; k++) if (svc.StateOf(list[k]) == CargoState.EnRoute) { enRoute = list[k]; if (k == _selected) break; }
            Guild3D.Label(r, "ActiveRunLabel", enRoute != null ? StringTable.F("cargoreviewkit.active_run", "Active run: {0}", enRoute.name.ToUpperInvariant()) : StringTable.T("cargoreviewkit.no_active_run", "No convoy on the road"), 560f, 866f, 600f, 36f, 20, Gold, true, TextAnchor.MiddleLeft);
            Image barBack = new GameObject("ActiveRunBar", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            barBack.gameObject.SetActive(enRoute != null);      // P2681: no empty dark bar when nothing is on the road
            barBack.transform.SetParent(r, false); Guild3D.PlaceTopLeft(barBack.rectTransform, 560f, 912f, 560f, 18f); barBack.color = new Color(0.04f, 0.07f, 0.12f, 0.95f); barBack.raycastTarget = false;
            float runProgress = enRoute != null ? svc.Progress(enRoute) : 0f;
            Image barFill = new GameObject("Fill", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            barFill.transform.SetParent(barBack.transform, false); barFill.rectTransform.anchorMin = Vector2.zero; barFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(runProgress), 1f); barFill.rectTransform.offsetMin = new Vector2(2f, 2f); barFill.rectTransform.offsetMax = new Vector2(-2f, -2f);
            barFill.color = new Color(1f, 0.82f, 0.30f, 1f); barFill.raycastTarget = false;
        }
    }

    /// <summary>Re-reads Beta's demo countdown once a second so the en-route timer is live (row 2 and, when selected, the detail panel).</summary>
    public sealed class CargoLiveTimer : MonoBehaviour
    {
        private float _next;
        private System.Action _rebuild;
        private string _signature;

        public void Init(System.Action rebuild) { _rebuild = rebuild; _signature = Signature(); }

        private static string Signature()
        {
            CargoRunService svc = CargoRuns.Instance; var sb = new System.Text.StringBuilder();
            foreach (CargoConvoy c in svc.Active) sb.Append(c.id).Append(':').Append((int)svc.StateOf(c)).Append(';');
            return sb.ToString();
        }

        private void Update()
        {
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 1f;
            if (Signature() != _signature) { _rebuild?.Invoke(); return; }      // a convoy arrived: the board redraws (CLAIM appears)
            CargoRunService svc = CargoRuns.Instance;
            for (int i = 0; i < svc.Active.Count && i < 3; i++)
            {
                CargoConvoy c = svc.Active[i]; if ((CargoState)c.state != CargoState.EnRoute) continue;
                Transform t = transform.Find("Row_" + i + "/Time"); if (t != null) t.GetComponent<Text>().text = CargoRunService.FormatRemaining(svc.RemainingMs(c));
            }
        }
    }
}
