using System;
using System.Collections.Generic;
using System.Linq;
using MyriadOfDragons.UI;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Frontier
{
    /// <summary>WH-26: the UX62 / UX64 layouts of the Frontier shell, drawn from the SAME view-model rows (and the same RunRow handlers) the generic list
    /// uses, with the approved Guild kit pieces (GuildKit) and Cinzel. Guild Research = a node tree and a detail panel; Tavern = project cards on a board;
    /// Missions = mission cards on a board plus a detail panel with ASSIGN; Journal = entries on the left and an open book on the right. No data,
    /// route or handler is added; a section with nothing to draw returns false and the generic rows are used (fail-closed states keep their text).</summary>
    public sealed partial class Cc10FrontierPresenter
    {
        private int _boardSel;

        private float BoardWidth() => _scrollRt != null && _scrollRt.rect.width > 600f ? _scrollRt.rect.width : 1824f;

        private static readonly Color Muted = new Color(0.78f, 0.72f, 0.60f, 1f);
        private static readonly Color DoneTint = new Color(0.62f, 0.90f, 0.62f, 1f);
        private static readonly Color AvailableTint = new Color(0.45f, 0.72f, 1f, 1f);

        private bool RenderSectionBoard(Cc10SectionVm vm, out float height)
        {
            height = 0f;
            if (vm == null) return false;
            if (vm.Rows.Count == 0 && !(_active == Cc10SystemId.Missions && _client != null && _client.Snapshot != null)) return false;
            switch (_active)
            {
                case Cc10SystemId.Tavern: return RenderTavernBoard(vm, out height);      // Vein Relay has its own lobby (RenderVeinRelayLobby)
                case Cc10SystemId.Journal: return RenderJournalBoard(vm, out height);
                default: return false;
            }
        }

        /// <summary>The caller's guild rank for the R4/R5-gated guild research actions. The client has no "who am I" member id and no permission
        /// field yet, so a live build is fail-closed (0 = unknown); the demo build treats the first demo member (R5) as the caller.</summary>
        private int GuildCallerRank()
        {
#if MOD_DEMO_DATA
            if (_client != null && _client.IsDemoData) return 5;
#endif
            if (MyriadOfDragons.Metagame.ReviewBuild.IsOn) return 5;      // CR-214: the review build treats the viewer as the guild leader, like the demo build
            return 0;
        }

        private Button RingButton(Transform parent, string name, string label, float x, float y, float w, float h, bool primary, bool enabled, Action onClick)
        {
            // Image adds CanvasRenderer automatically; adding it explicitly throws in Unity 6.
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            GuildKit.Place((RectTransform)go.transform, x, y, w, h);
            Image fill = go.GetComponent<Image>();
            fill.raycastTarget = true;
            go.GetComponent<CanvasRenderer>().cullTransparentMesh = false;
            if (!GuildKit.StylePlate(fill, primary, enabled)) // the painted plate (WH-34); the flat fill is only the fallback when the piece is missing
            {
                fill.color = !enabled ? new Color(0.07f, 0.08f, 0.11f, 1f) : primary ? GuildKit.RowFillSelected : GuildKit.RowFill;
                GuildKit.AddRing(fill, GuildKit.RowRing, !enabled ? new Color(0.45f, 0.43f, 0.40f, 1f) : primary ? GuildKit.RingSelected : GuildKit.RingDim);
            }
            Button b = go.GetComponent<Button>();
            b.targetGraphic = fill;
            b.transition = Selectable.Transition.None;
            b.interactable = enabled; TouchTarget.Expand(fill);      // CR-752: the Tavern / Missions row actions (64 px tall) reach 88
            if (onClick != null) b.onClick.AddListener(() => onClick());
            Text t = GuildKit.Label(go.transform, "Text", label, 8f, 0f, w - 16f, h, 26, TextAnchor.MiddleCenter,
                enabled ? (primary ? GuildKit.Gold : GuildKit.Ivory) : new Color(0.62f, 0.60f, 0.56f, 1f), true);
            t.resizeTextForBestFit = true; t.resizeTextMinSize = 18; t.resizeTextMaxSize = 26;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
            return b;
        }

        private Button SelectableCell(Image cell, Action onClick)
        {
            var b = cell.gameObject.AddComponent<Button>();
            b.targetGraphic = cell;
            b.transition = Selectable.Transition.None;
            b.onClick.AddListener(() => onClick());
            return b;
        }

        // ---- CARGO MISSION (WH-29): the approved selection shell, drawn outside the scroll -----------------------------------------

        private RectTransform _boardRoot;

        /// <summary>The full-screen board container, above the feature backdrop layers but under the header scrim, the tab bar and the shared Back (the top
        /// 100 px band stays the shell's). Positions inside it are canvas px (top-left origin, 1920x1080 frame).</summary>
        private void EnsureBoardRoot()
        {
            if (_boardRoot == null)
            {
                var rootGo = new GameObject("BoardRoot", typeof(RectTransform));
                rootGo.transform.SetParent(Root, false);
                _boardRoot = (RectTransform)rootGo.transform;
                // the 1920x1080 safe frame, centred: board positions are frame px (top-left origin) and hold at 16:9, 16:10 and 20:9
                _boardRoot.anchorMin = _boardRoot.anchorMax = new Vector2(0.5f, 0.5f);
                _boardRoot.pivot = new Vector2(0.5f, 0.5f);
                _boardRoot.sizeDelta = new Vector2(1920f, 1080f);
                _boardRoot.anchoredPosition = Vector2.zero;
            }
            Transform scrim = Root.Find("HeaderScrim");
            if (scrim != null) _boardRoot.SetSiblingIndex(scrim.GetSiblingIndex());
            // CC13 item 11: the board is created after the shell's Back, so it covered it (Cargo / Missions / World Map had no way out); the shared Back is raised back above the board
            Transform backBtn = Root.Find("Btn_Back");
            if (backBtn != null) backBtn.SetAsLastSibling();
        }

        private void ClearBoardRoot()
        {
            if (_boardRoot == null) return;
            for (int i = _boardRoot.childCount - 1; i >= 0; i--) DestroyImmediate(_boardRoot.GetChild(i).gameObject);
        }

        private RectTransform Container(Transform parent, string name, float x, float y, float w, float h)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            Rect n = ExpeditionKit.Norm(x, y, w, h);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(n.xMin, n.yMin); rt.anchorMax = new Vector2(n.xMax, n.yMax);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return rt;
        }

        private bool RenderCargoBoard(Cc10SectionVm vm)
        {
            if ((MyriadOfDragons.Metagame.ReviewBuild.IsOn || MyriadOfDragons.Metagame.ReleaseFlags.ClosedTestSandboxEnabled) && _client != null && _client.Connection == Cc10Connection.Online)      // CR-244: the UX205 kit screen with demo convoys; P2600: the closed-test sandbox (demo gateway) gets it too
            {
                EnsureBoardRoot();
                MyriadOfDragons.UI.CargoReviewKit.Build(_boardRoot, () => Render());
                return true;
            }
            if (_client == null || _client.Connection != Cc10Connection.Online) return false;
            if (_client.IsSystemDisabled(Cc10SystemId.Cargo) && (_client.Snapshot == null || _client.Snapshot.cargo == null || _client.Snapshot.cargo.Length == 0)) return false;
            // Review/demo snapshots can legitimately arrive before the participant catalog. Keep
            // the board visible from the already-authoritative cargo rows instead of showing the
            // legacy unavailable panel.
            Cc10MissionDto[] missions = _client.LastCargoCatalogRefresh == Cc10ReadRefresh.Accepted && _client.CargoCatalog != null
                ? _client.CargoCatalog.missions.Where(m => !string.IsNullOrEmpty(m.cargoId)).ToArray()
                : (_client.Snapshot != null ? _client.Snapshot.missions : Array.Empty<Cc10MissionDto>());
            if (missions.Length == 0) return false;
            if (_client.LastCargoCatalogRefresh != Cc10ReadRefresh.Accepted || _client.CargoCatalog == null)
                return RenderCargoDemoBoard(_client.Snapshot.cargo);

            EnsureBoardRoot();
            bool shellOk = ExpeditionKit.AddFullScreen(_boardRoot, ExpeditionKit.CargoBackdrop, ExpeditionKit.CargoShell, 0);
            _ = shellOk;

            // stale selections are dropped exactly like the old panel (never silently kept)
            bool pruned = false;
            if (_cargoSelectedMissionId != null && !missions.Any(m => m.missionId == _cargoSelectedMissionId)) { _cargoSelectedMissionId = null; _cargoSelectedCargoId = null; pruned = true; }
            string[] avatars = _client.CargoCatalog != null ? _client.CargoCatalog.avatars : new[] { "Front squad", "Middle squad", "Back squad" };
            string[] formations = _client.CargoCatalog != null ? _client.CargoCatalog.formations : new[] { "Balanced squad", "Scout squad", "Heavy squad" };
            if (_cargoSelectedAvatarId != null && Array.IndexOf(avatars, _cargoSelectedAvatarId) < 0) { _cargoSelectedAvatarId = null; pruned = true; }
            if (_cargoSelectedFormationId != null && Array.IndexOf(formations, _cargoSelectedFormationId) < 0) { _cargoSelectedFormationId = null; pruned = true; }
            if (pruned) _cargoNote = "Your selection changed on the server. Choose again.";

            // left window: the cargo-backed missions
            RectTransform left = Container(_boardRoot, "MissionWindow", 308f, 258f, 590f, 368f);
            int perColumn = 5;
            for (int i = 0; i < missions.Length && i < 10; i++)
            {
                Cc10MissionDto m = missions[i];
                bool sel = m.missionId == _cargoSelectedMissionId;
                Image row = GuildKit.Row(left, "CargoMission_" + i, (i / perColumn) * 302f, 4f + (i % perColumn) * 72f, 288f, 64f, sel, true);
                CargoPlate(row, sel);
                string idCaptured = m.missionId, cargoCaptured = m.cargoId;
                SelectableCell(row, () => { _cargoSelectedMissionId = idCaptured; _cargoSelectedCargoId = cargoCaptured; Render(); });
                GuildKit.Label(row.transform, "Text", Cc10ViewModels.MissionTitle(m.type) + " " + (i + 1), 14f, 0f, 260f, 64f, 22, TextAnchor.MiddleLeft, sel ? GuildKit.Gold : GuildKit.Ivory, true);
            }

            // right window: avatar and formation choices
            RectTransform right = Container(_boardRoot, "ParticipantWindow", 1022f, 258f, 590f, 368f);
            ChipColumn(right, "SQUAD", 0f, avatars, _cargoSelectedAvatarId, id => { _cargoSelectedAvatarId = id; Render(); });
            ChipColumn(right, "FORMATION", 302f, formations, _cargoSelectedFormationId, id => { _cargoSelectedFormationId = id; Render(); });

            // bottom bar: lock status / note on the left, Confirm on the right
            bool basicsChosen = !string.IsNullOrEmpty(_cargoSelectedMissionId) && !string.IsNullOrEmpty(_cargoSelectedCargoId)
                && !string.IsNullOrEmpty(_cargoSelectedAvatarId) && !string.IsNullOrEmpty(_cargoSelectedFormationId);
#if MOD_DEMO_DATA
            if (_client.IsDemoData && basicsChosen && string.IsNullOrEmpty(CargoArmyIdFromServer()) && !_demoEligibilityInFlight)
            {
                _demoEligibilityInFlight = true;
                string demoCargo = _cargoSelectedCargoId, demoFormation = _cargoSelectedFormationId;
                _ = DemoRefreshCargoEligibility(demoCargo, demoFormation);
            }
#endif
            Cc10CargoGateVerdict verdict = basicsChosen
                ? _client.EvaluateCargoSelection(_cargoSelectedCargoId, CargoArmyIdFromServer(), _cargoSelectedFormationId)
                : new Cc10CargoGateVerdict(Cc10CargoGate.Missing, Cc10CargoEligibilityGate.ChooseArmy);
            Cc10CargoLockProjection lockView = Cc10CargoLockProjector.Describe(_client.CargoParticipantLock, _cargoProcessing,
                _client.Clock.DisplayNowUtcMs, _client.CallerAccountId,
                _client.CargoParticipantLock != null ? Cc10ServerClock.FormatRemaining(_client.Clock.RemainingMs(_client.CargoParticipantLock.expiresUtcMs)) : string.Empty);
            string line = !_client.CargoAuthorityConfigured ? "Start a convoy at the Tavern"
                : !string.IsNullOrEmpty(_cargoNote) ? _cargoNote
                : lockView.View != Cc10CargoLockView.None ? lockView.Text
                : basicsChosen && !verdict.Allowed && !_cargoProcessing ? verdict.Message : string.Empty;
            RectTransform bar = Container(_boardRoot, "BottomBar", 400f, 726f, 1120f, 72f);
            GuildKit.Label(bar, "Line", line, 8f, 0f, 790f, 72f, 22, TextAnchor.MiddleLeft, GuildKit.Ivory);
            bool confirmOn = _client.CargoAuthorityConfigured && basicsChosen && verdict.Allowed && !_cargoProcessing;
            RingButton(bar, "Btn_ConfirmCargoParticipants", _cargoProcessing ? "PROCESSING" : "CONFIRM", 850f, 6f, 250f, 60f, true, confirmOn, RunConfirmCargoParticipants);

            // active cargo runs (the section's own rows, same handlers): three cards inside the shell's blue foot plate (x 470-1450, y 860-1005)
            var runs = vm.Rows.Where(r => r != null).Take(3).ToList();
            for (int i = 0; i < runs.Count; i++)
            {
                Cc10Row r = runs[i];
                RectTransform card = Container(_boardRoot, "Run_" + i, 498f + i * 316f, 874f, 300f, 124f);
                Image plate = GuildKit.Row(card, "Plate", 0f, 0f, 300f, 124f, false);
                GuildKit.Label(plate.transform, "Title", r.Title, 10f, 2f, 280f, 30f, 22, TextAnchor.MiddleLeft, GuildKit.Gold, true);
                Text det = GuildKit.Label(plate.transform, "Detail", r.Detail, 10f, 32f, 280f, 40f, 22, TextAnchor.UpperLeft, GuildKit.Ivory);
                det.resizeTextForBestFit = true; det.resizeTextMinSize = 18; det.resizeTextMaxSize = 22; det.verticalOverflow = VerticalWrapMode.Truncate;
                if (r.HasAction)
                {
                    Cc10Row captured = r;
                    RingButton(plate.transform, "Btn_Action", r.ActionLabel.ToUpperInvariant(), 10f, 74f, 140f, 44f, true, r.ActionEnabled, () => RunRow(captured));
                    if (!r.ActionEnabled && !string.IsNullOrEmpty(r.DisabledReason))
                    {
                        Text rs = GuildKit.Label(plate.transform, "Reason", r.DisabledReason, 156f, 74f, 138f, 44f, 22, TextAnchor.MiddleLeft, Muted);
                        rs.resizeTextForBestFit = true; rs.resizeTextMinSize = 18; rs.resizeTextMaxSize = 22; rs.verticalOverflow = VerticalWrapMode.Truncate;
                    }
                }
            }
            return true;
        }

        private bool RenderCargoDemoBoard(Cc10CargoDto[] cargo)
        {
            EnsureBoardRoot();
            if (!ExpeditionKit.AddFullScreen(_boardRoot, ExpeditionKit.CargoBackdrop, ExpeditionKit.CargoShell, 0)) return false;
            string kit = "UI/ExpeditionScreens3DV1/pieces/";
            AddCargoKitImage(_boardRoot, "CargoDetailFrame", kit + "Panel_Convoy_Detail", 1190f, 190f, 590f, 720f);
            AddCargoKitImage(_boardRoot, "CargoTitle", kit + "Plaque_Title_Cargo", 260f, 72f, 1040f, 112f);
            GuildKit.Label(_boardRoot, "CargoTitleText", "CARGO MISSIONS", 320f, 88f, 920f, 70f, 30, TextAnchor.MiddleCenter, GuildKit.Ivory, true);
            Cc10CargoDto[] rows = cargo ?? Array.Empty<Cc10CargoDto>();
            for (int i = 0; i < rows.Length && i < 3; i++)
            {
                bool selected = i == 0;
                string rowPiece = kit + "Row_Convoy_" + (selected ? "Selected" : "Normal");
                float rowY = 220f + i * 220f;
                AddCargoKitImage(_boardRoot, "ConvoyRow" + i, rowPiece, 150f, rowY, 920f, 190f);
                GuildKit.Label(_boardRoot, "ConvoyName" + i, string.IsNullOrEmpty(rows[i].cargoId) ? "Convoy " + (i + 1) : rows[i].cargoId, 330f, rowY + 24f, 430f, 42f, 24, TextAnchor.MiddleLeft, GuildKit.Ivory, true);
                GuildKit.Label(_boardRoot, "ConvoyRoute" + i, "Route: " + (string.IsNullOrEmpty(rows[i].targetNodeId) ? "Frontier" : rows[i].targetNodeId), 330f, rowY + 74f, 430f, 34f, 20, TextAnchor.MiddleLeft, GuildKit.Gold);
                GuildKit.Label(_boardRoot, "ConvoySlots" + i, "FRONT   MIDDLE   BACK", 330f, rowY + 118f, 430f, 30f, 18, TextAnchor.MiddleLeft, GuildKit.Ivory);
                string button = rows[i].status == Cc10CargoStatus.Delivered ? "Button_Cargo_Grey_Wide" : "Button_Cargo_Blue_Wide";
                AddCargoKitImage(_boardRoot, "ConvoyAction" + i, kit + button, 790f, rowY + 112f, 230f, 58f);
                GuildKit.Label(_boardRoot, "ConvoyActionText" + i, rows[i].status == Cc10CargoStatus.Accepted ? "DISPATCH" : rows[i].status == Cc10CargoStatus.Delivered ? "CLAIM" : "SCOUT", 790f, rowY + 112f, 230f, 58f, 18, TextAnchor.MiddleCenter, Color.white, true);
            }
            GuildKit.Label(_boardRoot, "CargoDetailName", "VEIN CONVOY", 1260f, 300f, 450f, 48f, 26, TextAnchor.MiddleCenter, GuildKit.Ivory, true);
            GuildKit.Label(_boardRoot, "CargoDetailDescription", "Channel supplies through the frontier.", 1250f, 370f, 470f, 70f, 20, TextAnchor.MiddleCenter, GuildKit.Ivory);
            GuildKit.Label(_boardRoot, "CargoDetailRoute", "ROUTE  STORMWATCH", 1250f, 470f, 470f, 38f, 20, TextAnchor.MiddleCenter, GuildKit.Gold, true);
            GuildKit.Label(_boardRoot, "CargoDetailSlots", "FRONT    MIDDLE    BACK", 1250f, 530f, 470f, 38f, 20, TextAnchor.MiddleCenter, GuildKit.Ivory);
            GuildKit.Label(_boardRoot, "CargoTimer", "⌛  00:18", 1250f, 585f, 470f, 44f, 24, TextAnchor.MiddleCenter, GuildKit.Gold, true);
            GuildKit.Label(_boardRoot, "CargoReward", "REWARD   ◈ 300   ◆ 200", 1250f, 640f, 470f, 42f, 20, TextAnchor.MiddleCenter, GuildKit.Ivory);
            AddCargoKitImage(_boardRoot, "CargoDetailAction", kit + "Button_Cargo_Blue_Wide", 1300f, 730f, 370f, 76f);
            GuildKit.Label(_boardRoot, "CargoDetailActionText", "DISPATCH", 1300f, 730f, 370f, 76f, 22, TextAnchor.MiddleCenter, Color.white, true);
            return true;
        }

        private static void AddCargoKitImage(Transform parent, string name, string resource, float x, float y, float w, float h)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            GuildKit.Place((RectTransform)go.transform, x, y, w, h);
            Image image = go.GetComponent<Image>();
            image.sprite = Resources.Load<Sprite>(resource);
            image.preserveAspect = true;
            image.raycastTarget = false;
            if (image.sprite == null) image.color = Color.clear;
        }

        /// <summary>WH-56: a Cargo list row wears the kit plate (blue; gold laurel when selected) instead of a flat dark box.</summary>
        private static void CargoPlate(Image row, bool selected)
        {
            if (row == null) return;
            Transform ring = row.transform.Find("Ring");
            if (GuildKit.StylePlate(row, selected, true) && ring != null) ring.gameObject.SetActive(false);
        }

        private void ChipColumn(RectTransform parent, string caption, float x, string[] ids, string selectedId, Action<string> onSelect)
        {
            if (ids == null || ids.Length == 0)
            {
                GuildKit.Label(parent, "Empty_" + caption, "None available right now.", x, 8f, 300f, 60f, 22, TextAnchor.UpperLeft, Muted);
                return;
            }
            for (int i = 0; i < ids.Length && i < 5; i++)
            {
                string id = ids[i];
                bool sel = id == selectedId;
                Image chip = GuildKit.Row(parent, "Chip_" + caption + "_" + i, x, 4f + i * 72f, 288f, 64f, sel, true);
                CargoPlate(chip, sel);
                SelectableCell(chip, () => onSelect(id));
                Text t = GuildKit.Label(chip.transform, "Text", id, 14f, 0f, 260f, 64f, 22, TextAnchor.MiddleLeft, sel ? GuildKit.Gold : GuildKit.Ivory, true);
                t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate; t.resizeTextForBestFit = true; t.resizeTextMinSize = 18; t.resizeTextMaxSize = Mathf.Max(18, t.fontSize);
            }
        }

        // ---- GUILD RESEARCH (UX62): a stone board of ring nodes joined by lines, and the detail panel of the selected node ----------------------

        private static Sprite _glowDisc;

        /// <summary>A soft white disc (procedural, not artwork) used as the halo behind a node ring.</summary>
        private static Sprite GlowDisc()
        {
            if (_glowDisc != null) return _glowDisc;
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "Cc10GlowDisc" };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    px[y * n + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * a * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            _glowDisc = Sprite.Create(tex, new Rect(0f, 0f, n, n), new Vector2(0.5f, 0.5f), 100f);
            return _glowDisc;
        }

        /// <summary>A flat colour rect at a top-left px rect of its parent (lines, the stone slabs, panel fills).</summary>
        private static Image FlatRect(Transform parent, string name, float x, float y, float w, float h, Color c)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            Guild3D.PlaceTopLeft((RectTransform)go.transform, x, y, w, h);
            Image im = go.GetComponent<Image>();
            im.color = c; im.raycastTarget = false;
            return im;
        }

        private static void FlatFrame(Transform parent, string name, float x, float y, float w, float h, float t, Color c)
        {
            FlatRect(parent, name + "_T", x, y, w, t, c); FlatRect(parent, name + "_B", x, y + h - t, w, t, c);
            FlatRect(parent, name + "_L", x, y, t, h, c); FlatRect(parent, name + "_R", x + w - t, y, t, h, c);
        }

        private static readonly Sprite[] _stoneSlabs = new Sprite[5];

        /// <summary>The cracked-stone interior of Campaign3DV1 Card_Stone_1..5 (cut by code from the piece, no new art) as a slab texture.</summary>
        private static Sprite StoneSlab(int index)
        {
            int k = Mathf.Abs(index) % _stoneSlabs.Length;
            if (_stoneSlabs[k] != null) return _stoneSlabs[k];
            Sprite src = Resources.Load<Sprite>("UI/Campaign3DV1/pieces/Card_Stone_" + (k + 1));
            if (src == null) return null;
            Rect r = src.rect;
            var inner = new Rect(r.x + r.width * 0.17f, r.y + r.height * 0.16f, r.width * 0.66f, r.height * 0.54f);      // below the banner, inside the frame
            _stoneSlabs[k] = Sprite.Create(src.texture, inner, new Vector2(0.5f, 0.5f), src.pixelsPerUnit);
            return _stoneSlabs[k];
        }

        private static int StableHash(string s)
        {
            int h = 17;
            foreach (char c in s ?? string.Empty) h = unchecked(h * 31 + c);
            return h & 0x7fffffff;
        }

        private static readonly string[] ResearchIcons = { "Research_Icon_Books", "Research_Icon_Orb_Flame", "Research_Icon_Scroll_Flame", "Research_Icon_Gear", "Research_Icon_Crystal", "Research_Icon_Shield_Dragon", "Research_Icon_Nodes", "Research_Icon_Hourglass" };

        /// <summary>The kit icon of a research node: by a word in its name, else a stable pick from its id (the data has no icon field).</summary>
        private static string ResearchIconFor(string id)
        {
            string l = (id ?? string.Empty).ToLowerInvariant();
            if (l.Contains("archive") || l.Contains("lore") || l.Contains("ledger")) return "Research_Icon_Books";
            if (l.Contains("vault") || l.Contains("store") || l.Contains("treasur")) return "Research_Icon_Crystal";
            if (l.Contains("ward") || l.Contains("defen") || l.Contains("guard")) return "Research_Icon_Shield_Dragon";
            if (l.Contains("supply") || l.Contains("forge") || l.Contains("craft")) return "Research_Icon_Gear";
            if (l.Contains("territor") || l.Contains("map") || l.Contains("scout")) return "Research_Icon_Nodes";
            if (l.Contains("observ") || l.Contains("star") || l.Contains("orb")) return "Research_Icon_Orb_Flame";
            if (l.Contains("script") || l.Contains("scroll") || l.Contains("chronicle")) return "Research_Icon_Scroll_Flame";
            if (l.Contains("armor") || l.Contains("armour") || l.Contains("banner") || l.Contains("legacy")) return "Research_Icon_Shield_Dragon";
            if (l.Contains("academ") || l.Contains("research")) return "Research_Icon_Nodes";
            return ResearchIcons[StableHash(id) % ResearchIcons.Length];
        }

        private Cc10ResearchNodeDefinitionDto ResearchDefinition(string nodeId) =>
            _client.ResearchCatalog != null ? _client.ResearchCatalog.FirstOrDefault(cn => cn.nodeId == nodeId && cn.scope == Cc10ResearchScope.Guild) : null;

        private bool ResearchDone(string nodeId) =>
            _client.Snapshot != null && _client.Snapshot.research != null && _client.Snapshot.research.Any(rr => rr.nodeId == nodeId && rr.status == Cc10ResearchStatus.Completed);

        private struct ReqTile { public string Icon, Label; public int Met; }      // Met: 1 met, 0 not met, -1 unknown (no badge)

        /// <summary>GUILD RESEARCH (UX62_GuildResearch): the nodes the server returned, placed by prerequisite depth on a stone board (a node with a prerequisite sits one column right of it), each a ring (completed gold with a check,
        /// available / active blue, locked grey with a padlock) with its name and state under it, joined to its prerequisites by lines; the right panel shows the selected node (picture, name, state, up to three requirements, progress,
        /// START / CANCEL). Only real nodes and real links are drawn: no empty cells, no connector without two nodes. Returns false (the generic rows are used) when there are no nodes or the kit is missing.</summary>
        private bool RenderResearchConstellation(Cc10SectionVm vm)
        {
            var nodes = vm.Rows.Where(r => r != null && r.Payload != null && r.Payload.ContainsKey("nodeId")).ToList();
            const string K = "GuildPieces4DV2/Research";
            if (nodes.Count == 0 || ResearchPiece("GR_Board_Frame") == null) return false;
            EnsureBoardRoot();
            Transform root = _boardRoot;
            if (_boardSel < 0 || _boardSel >= nodes.Count) _boardSel = 0;
            string scope = Cc10ResearchScope.Guild;

            // ---- layout: column = prerequisite depth, row = order inside the column
            int count = Mathf.Min(nodes.Count, 16);
            var ids = new List<string>();
            for (int i = 0; i < count; i++) ids.Add(nodes[i].EntityKey);
            var prereqIx = new List<int>[count];
            Sprite check = Resources.Load<Sprite>("UI/DailyLogin3DV1/pieces/Check_Gold"), padlock = Resources.Load<Sprite>("UI/CommandCircuit3DV1/pieces/Icon_Lock_Grey");
            for (int i = 0; i < count; i++)
            {
                prereqIx[i] = new List<int>();
                Cc10ResearchNodeDefinitionDto d = ResearchDefinition(ids[i]);
                if (d != null && d.prerequisites != null)
                    foreach (string p in d.prerequisites) { int pi = ids.IndexOf(p); if (pi >= 0 && pi != i) prereqIx[i].Add(pi); }
            }
            var depth = new int[count];
            for (int pass = 0; pass < count; pass++)
            {
                bool changed = false;
                for (int i = 0; i < count; i++)
                    foreach (int pi in prereqIx[i]) if (depth[i] < depth[pi] + 1 && depth[pi] + 1 < count) { depth[i] = depth[pi] + 1; changed = true; }
                if (!changed) break;
            }
            var rowOf = new int[count];
            int cols = 1, rowsMax = 1;
            var perCol = new Dictionary<int, int>();
            for (int i = 0; i < count; i++)
            {
                perCol.TryGetValue(depth[i], out int used);
                rowOf[i] = used; perCol[depth[i]] = used + 1;
                cols = Mathf.Max(cols, depth[i] + 1); rowsMax = Mathf.Max(rowsMax, used + 1);
            }

            // ---- the stone board (left): slabs with seams, a gold frame
            const float BX = 120f, BY = 118f, BW = 990f, BH = 860f;
            Image board = ResearchPiece(root, "NodeBoard", "GR_Board_Frame", BX, BY, BW, BH);
            // QA13 item 15: the board's title on the kit plaque straddling its top edge (the mock's heading), so the screen is named
            Image boardPlaque = ResearchPiece(root, "BoardTitlePlaque", "GR_Header", BX + (BW - 400f) * 0.5f, BY - 62f, 400f, 130f);
            Guild3D.Label(boardPlaque.transform, "Title", StringTable.T("cc10frontierboards.guild_research_title", "GUILD RESEARCH"), 20f, 18f, 360f, 90f, 30, GuildKit.Gold, true);
            Guild3D.Label(root, "ResearchSubtitle", "One project at a time", BX + 80f, BY - 104f, BW - 160f, 34f, 22, GuildKit.Ivory, false, TextAnchor.MiddleCenter);

            float padX = 90f, padY = 60f;
            float gridW = BW - 2f * padX, gridH = BH - 2f * padY;
            float pitchX = Mathf.Min(gridW / cols, 250f), pitchY = Mathf.Min(gridH / rowsMax, 230f);
            float R = Mathf.Clamp(Mathf.Min(pitchY - 112f, pitchX - 60f, 150f), 88f, 150f);
            float blockW = pitchX * cols, blockH = pitchY * rowsMax;
            float offX = BX + padX + (gridW - blockW) * 0.5f, offY = BY + padY + (gridH - blockH) * 0.5f;
            float[] cxs = new float[count], tops = new float[count];
            for (int i = 0; i < count; i++)
            {
                perCol.TryGetValue(depth[i], out int inCol);
                float rowPos = rowOf[i] + (rowsMax - inCol) * 0.5f;      // each column is centred on the tree's middle
                cxs[i] = offX + pitchX * (depth[i] + 0.5f);
                tops[i] = offY + pitchY * (rowPos + 0.5f) - (R + 90f) * 0.5f;
            }

            // ---- links first (under the rings): gold when both ends are done, blue when the next one can run, grey otherwise
            for (int i = 0; i < count; i++)
                foreach (int pi in prereqIx[i])
                {
                    string ps = NodeState(nodes[pi]);
                    string cs = NodeState(nodes[i]);
                    Color lc = ps == "COMPLETED" && cs == "COMPLETED" ? new Color(1f, 0.82f, 0.30f, 1f)
                        : ps == "COMPLETED" ? new Color(0.35f, 0.62f, 1f, 1f) : new Color(0.38f, 0.39f, 0.43f, 1f);
                    float x0 = cxs[pi] + R * 0.5f - 4f, x1 = cxs[i] - R * 0.5f + 4f, y0 = tops[pi] + R * 0.5f, y1 = tops[i] + R * 0.5f;
                    float midX = (x0 + x1) * 0.5f;
                    ResearchPiece(root, "LinkA_" + pi + "_" + i, "GR_Connector_Straight", x0, y0 - 4f, Mathf.Max(8f, midX - x0), 8f).color = lc;
                    Image elbow = ResearchPiece(root, "LinkV_" + pi + "_" + i, "GR_Connector_Elbow", midX - 8f, Mathf.Min(y0, y1), 16f, Mathf.Max(16f, Mathf.Abs(y1 - y0)));
                    elbow.color = lc;
                    ResearchPiece(root, "LinkB_" + pi + "_" + i, "GR_Connector_T", midX, y1 - 4f, Mathf.Max(8f, x1 - midX), 8f).color = lc;
                }

            // ---- the nodes
            for (int i = 0; i < count; i++)
            {
                Cc10Row n = nodes[i];
                int idx = i;
                string st = NodeState(n);
                bool selectedNode = idx == _boardSel;
                float cx = cxs[i], top = tops[i], ringH = R * 214f / 222f;
                Color tone = st == "COMPLETED" ? new Color(1f, 0.86f, 0.45f, 1f) : st == "AVAILABLE" || st == "RESEARCHING" ? new Color(0.45f, 0.70f, 1f, 1f) : new Color(0.52f, 0.52f, 0.56f, 1f);
                if (st != "LOCKED")
                {
                    Image halo = FlatRect(root, "NodeHalo_" + i, cx - R * 0.8f, top + ringH * 0.5f - R * 0.8f, R * 1.6f, R * 1.6f, new Color(tone.r, tone.g, tone.b, selectedNode ? 0.60f : 0.38f));
                    halo.sprite = GlowDisc();
                }
                string nodePiece = st == "COMPLETED" ? "GR_Node_Completed" : st == "RESEARCHING" ? "GR_Node_InProgress" : st == "AVAILABLE" ? "GR_Node_Available" : selectedNode ? "GR_Node_Selected" : "GR_Node_Locked";
                Button ringBtn = ResearchButton(root, "Node_" + i, nodePiece, cx - R * 0.5f, top, R, ringH, () => { _boardSel = idx; Render(); }, true);
                string skillIconName = SkillResearchIconMappings.ResearchNodeIconName(n.EntityKey);
                if (!string.IsNullOrEmpty(skillIconName))
                {
                    Image skillIcon = FlatRect(root, "ResearchIcon_" + i, cx - R * 0.30f, top + ringH * 0.20f, R * 0.60f, ringH * 0.60f, Color.white);
                    skillIcon.sprite = Resources.Load<Sprite>("UI/SkillResearchIcons/" + skillIconName); skillIcon.preserveAspect = true; skillIcon.raycastTarget = false;
                }
                Sprite badge = st == "COMPLETED" ? check : st == "LOCKED" ? padlock : null;
                if (badge != null)
                {
                    float bs = R * 0.30f;
                    Image b = FlatRect(root, "NodeBadge_" + i, cx - bs * 0.5f, top - bs * 0.30f, bs, bs, Color.white);
                    b.sprite = badge; b.preserveAspect = true;
                }
                // name and state plates under the ring
                const float PlateW = 188f, PlateH = 30f;
                Text nt = Guild3D.Label(root, "NodeName_" + i, BranchLabel(n.EntityKey) + "\n" + ResearchNodePresentation.LocalizedName(n.EntityKey, ResearchTitle(n.Title)), cx - 96f, top + ringH + 2f, 192f, 54f, 20, selectedNode ? GuildKit.Gold : GuildKit.Ivory, true, TextAnchor.UpperCenter);      // wraps to a second line, shrinks to the 18 px floor, is never cut
                nt.transform.SetAsLastSibling();
                Image statePlate = ResearchPiece(root, "NodeState_" + i, nodePiece, cx - PlateW * 0.5f, top + ringH + 58f, PlateW, PlateH);
                statePlate.color = st == "COMPLETED" ? new Color(0.70f, 1f, 0.70f, 1f) : st == "AVAILABLE" || st == "RESEARCHING" ? new Color(0.70f, 0.85f, 1f, 1f) : new Color(0.80f, 0.80f, 0.84f, 1f);
                string stateText = st == "COMPLETED" ? "COMPLETED" : st == "RESEARCHING" ? "IN PROGRESS" : st == "AVAILABLE" ? "AVAILABLE" : "LOCKED";
                Text sT = Guild3D.Label(statePlate.transform, "Text", stateText + "\n" + ResearchEffect(n.EntityKey), 14f, 0f, PlateW - 28f, PlateH, 18, st == "COMPLETED" ? DoneTint : st == "LOCKED" ? Muted : GuildKit.Ivory, true);
            sT.horizontalOverflow = HorizontalWrapMode.Wrap; sT.verticalOverflow = VerticalWrapMode.Truncate; sT.resizeTextForBestFit = true; sT.resizeTextMinSize = 18; sT.resizeTextMaxSize = Mathf.Max(18, sT.fontSize);
            }

            // Branch labels are derived from the catalogue/node id, so the board never invents a branch name.
            for (int d = 0; d < cols; d++)
            {
                string branch = string.Empty;
                for (int i = 0; i < count && branch.Length == 0; i++)
                    if (depth[i] == d) branch = BranchLabel(nodes[i].EntityKey);
                if (branch.Length > 0)
                    Guild3D.Label(root, "Branch_" + d, branch, BX + padX + pitchX * d, BY + 22f, pitchX, 34f, 20, GuildKit.Ivory, true, TextAnchor.MiddleCenter);
            }

            // ---- the detail panel (right) of the selected node
            Cc10Row sel = nodes[_boardSel];
            string selState = NodeState(sel);
            Cc10ResearchNodeDefinitionDto selDef = ResearchDefinition(sel.EntityKey);
            const float PX = 1150f, PY = 118f, PW = 570f, PH = 860f;
            Image panel = ResearchPiece(root, "DetailPanel", "GR_Detail_Panel", PX, PY, PW, PH);

            // picture: the node's icon large on a lit well, with the tier badge of its depth
            Image art = FlatRect(panel.transform, "Picture", 24f, 24f, PW - 48f, 150f, new Color(0.03f, 0.06f, 0.13f, 1f));
            FlatFrame(art.transform, "Frame", 0f, 0f, PW - 48f, 150f, 3f, new Color(0.62f, 0.50f, 0.26f, 1f));
            Image artGlow = FlatRect(art.transform, "Glow", (PW - 48f) * 0.5f - 140f, 150f * 0.5f - 90f, 280f, 180f, new Color(0.35f, 0.55f, 1f, 0.45f));
            artGlow.sprite = GlowDisc();
            Image artIcon = ResearchPiece(art.transform, "Icon", "GR_Node_Selected", (PW - 48f) * 0.5f - 62f, 150f * 0.5f - 62f, 124f, 124f);
            artIcon.preserveAspect = true;

            // name on the plaque
            Image plaque = ResearchPiece(panel.transform, "NamePlaque", "GR_Header", (PW - 470f) * 0.5f, 184f, 470f, 132f);
            Guild3D.Label(plaque.transform, "Title", ResearchNodePresentation.LocalizedName(sel.EntityKey, ResearchTitle(sel.Title)), 20f, 18f, 430f, 92f, 34, GuildKit.Gold, true);

            // description: the node's own state line and time, from the same row
            string desc = string.IsNullOrEmpty(sel.Detail) ? selState : sel.Detail;
            string effect = ResearchNodePresentation.LocalizedEffect(sel.EntityKey, ResearchEffect(sel.EntityKey));
            if (effect.Length > 0) desc += "  •  Effect: " + effect;
            if (selDef != null && selDef.durationMs > 0 && selState != "COMPLETED" && selState != "RESEARCHING") desc += "  -  Takes " + Cc10ServerClock.FormatRemaining(selDef.durationMs);
            Text descText = Guild3D.Label(panel.transform, "Description", desc, 28f, 322f, PW - 56f, 70f, 22, GuildKit.Ivory, false, TextAnchor.UpperCenter);
            descText.verticalOverflow = VerticalWrapMode.Truncate;

            // requirements: every data-backed cost/condition is shown; do not collapse the list into invented wallet pills.
            var tiles = new List<ReqTile>();
            if (selDef != null)
            {
                foreach (string pid in selDef.prerequisites ?? System.Array.Empty<string>())
                    tiles.Add(new ReqTile { Icon = ResearchIconFor(pid), Label = ResearchTitle(pid), Met = ResearchDone(pid) ? 1 : 0 });
                Cc10FrontierSnapshot snap = _client.Snapshot;
                if (selDef.requiredTavernLevel > 0)
                    tiles.Add(new ReqTile { Icon = "Research_Icon_Gear", Label = "Tavern Lv " + selDef.requiredTavernLevel, Met = snap != null && snap.tavern != null && snap.tavern.level >= selDef.requiredTavernLevel ? 1 : 0 });
                if (selDef.goldCost > 0) tiles.Add(new ReqTile { Icon = "Research_Icon_Crystal", Label = selDef.goldCost.ToString("N0") + " Gold", Met = -1 });
                if (selDef.materialsCost > 0) tiles.Add(new ReqTile { Icon = "Research_Icon_Gear", Label = selDef.materialsCost.ToString("N0") + " Materials", Met = -1 });
                if (selDef.requiredContributionPoints > 0) tiles.Add(new ReqTile { Icon = "Research_Icon_Nodes", Label = selDef.requiredContributionPoints.ToString("N0") + " Contribution", Met = -1 });
                if (selDef.requiresTopThreeGuild) tiles.Add(new ReqTile { Icon = "Research_Icon_Shield_Dragon", Label = "Top 3 guild", Met = -1 });
                if (selDef.durationMs > 0) tiles.Add(new ReqTile { Icon = "Research_Icon_Hourglass", Label = Cc10ServerClock.FormatRemaining(selDef.durationMs), Met = -1 });
            }
            Guild3D.Label(panel.transform, "ReqHeader", "REQUIREMENTS", 28f, 402f, PW - 56f, 32f, 24, GuildKit.Gold, true);
            if (tiles.Count == 0) Guild3D.Label(panel.transform, "ReqNone", "No special requirements.", 28f, 460f, PW - 56f, 40f, 22, GuildKit.Ivory, false);
            Sprite redRing = Resources.Load<Sprite>("UI/Campaign3DV1/pieces/Ring_Stone_Socket");
            float reqY = 440f;
            for (int ti = 0; ti < tiles.Count && ti < 6; ti++)
            {
                ReqTile rt = tiles[ti];
                Image slot = ResearchPiece(panel.transform, "ReqSlot_" + ti, "GR_Plate_Dark", 34f, reqY + 2f, 42f, 42f);
                if (rt.Met == 0) slot.color = new Color(0.8f, 0.7f, 0.7f, 1f);
                Image reqIcon = ResearchPiece(slot.transform, "Icon", rt.Icon, 7f, 7f, 28f, 28f); reqIcon.preserveAspect = true;
                if (rt.Met >= 0)
                {
                    Image bd = FlatRect(slot.transform, "Mark", 25f, 25f, 16f, 16f, rt.Met == 1 ? Color.white : new Color(1f, 0.35f, 0.35f, 1f));
                    bd.sprite = rt.Met == 1 ? check : redRing; bd.preserveAspect = true;
                }
                Text rl = Guild3D.Label(panel.transform, "ReqLabel_" + ti, rt.Label, 92f, reqY, PW - 126f, 28f, 20, rt.Met == 0 ? Muted : GuildKit.Ivory, false, TextAnchor.MiddleLeft);
                rl.verticalOverflow = VerticalWrapMode.Truncate;
                reqY += 34f;
            }

            // progress: the server's own started / ready times; an unstarted node shows an empty bar and says so
            Cc10ResearchDto inst = _client.Snapshot != null && _client.Snapshot.research != null ? _client.Snapshot.research.FirstOrDefault(r => r.nodeId == sel.EntityKey && r.scope == scope) : null;
            float frac = selState == "COMPLETED" || (inst != null && inst.status == Cc10ResearchStatus.Completed) ? 1f
                : inst != null && inst.readyUtcMs > inst.startedUtcMs ? Mathf.Clamp01((float)(_client.Clock.DisplayNowUtcMs - inst.startedUtcMs) / (inst.readyUtcMs - inst.startedUtcMs)) : 0f;
            Guild3D.Label(panel.transform, "ProgressHeader", "PROGRESS", 28f, 650f, PW - 56f, 32f, 24, GuildKit.Gold, true);
            const float BarW = 470f, BarH = 60f;
            float barX = (PW - BarW) * 0.5f;
            ResearchPiece(panel.transform, "ProgressTrack", "GR_Progress_Track", barX, 684f, BarW, BarH);
            Image fill = ResearchPiece(panel.transform, "ProgressFill", "GR_Progress_Fill", barX, 684f, BarW, BarH);
            fill.type = Image.Type.Filled; fill.fillMethod = Image.FillMethod.Horizontal; fill.fillOrigin = 0; fill.fillAmount = frac;
            Text pct = Guild3D.Label(panel.transform, "ProgressText", inst == null && frac <= 0f ? "Not started" : Mathf.RoundToInt(frac * 100f) + "%", barX + 40f, 684f, BarW - 80f, BarH, 22, Color.white, true);
            pct.horizontalOverflow = HorizontalWrapMode.Wrap; pct.verticalOverflow = VerticalWrapMode.Truncate; pct.resizeTextForBestFit = true; pct.resizeTextMinSize = 18; pct.resizeTextMaxSize = Mathf.Max(18, pct.fontSize);

            // START / COMPLETE / CANCEL, enabled only for R4 / R5 exactly as before; a node with no action shows its state on the disabled plate
            bool hasAction = sel.HasAction;
            int rank = GuildCallerRank();
            bool cancel = hasAction && sel.Endpoint == Cc10Endpoints.CancelGuildResearch;
            bool permitted = rank >= (cancel ? 5 : 4);
            bool enabled = hasAction && sel.ActionEnabled && permitted;
            string label = !hasAction ? (selState == "RESEARCHING" ? "IN PROGRESS" : selState) : sel.ActionLabel.StartsWith("Start") ? "START" : sel.ActionLabel.ToUpperInvariant();
            Cc10Row captured = sel;
            string bp = enabled ? "GR_Button_Gold_Normal" : "GR_Button_Grey_Disabled";
            Button btn = ResearchButton(panel.transform, "Btn_ResearchAction", bp, (PW - 330f) * 0.5f, 730f, 330f, 96f, () => { if (hasAction) RunRow(captured); }, enabled);
            Text btnText = Guild3D.Label(btn.transform, "Text", label, 20f, 20f, 290f, 56f, 26, Color.white, true);
            btnText.horizontalOverflow = HorizontalWrapMode.Wrap; btnText.verticalOverflow = VerticalWrapMode.Truncate; btnText.resizeTextForBestFit = true; btnText.resizeTextMinSize = 18; btnText.resizeTextMaxSize = Mathf.Max(18, btnText.fontSize);
            string why = !hasAction ? string.Empty : !permitted ? (rank == 0 ? "Rank loads on reconnect" : cancel ? "R5 only" : "R4 or R5 only")
                : !sel.ActionEnabled && !string.IsNullOrEmpty(sel.DisabledReason) ? sel.DisabledReason : (cancel ? "R5 only" : "R4 or R5");
            if (why.Length > 0) Guild3D.Label(panel.transform, "ActionNote", why, 28f, 832f, PW - 56f, 22f, 20, enabled ? GuildKit.Ivory : Muted, false);
            return true;
        }

        private static Sprite ResearchPiece(string piece)
        {
            Sprite primary = Resources.Load<Sprite>("UI/GuildPieces4DV2/Research/" + piece);
            if (primary != null) return primary;
            string fallback = piece switch
            {
                "GR_Button_Gold_Normal" => "Expedition_Button_Green_Normal",
                "GR_Button_Gold_Pressed" => "Expedition_Button_Green_Pressed",
                "GR_Button_Grey_Disabled" => "Expedition_Button_Grey_Disabled",
                _ => null
            };
            return fallback == null ? null : Resources.Load<Sprite>("UI/GuildResearchExpedition3DV1/pieces/" + fallback);
        }
        private static Image ResearchPiece(Transform parent, string name, string piece, float x, float y, float w, float h)
        {
            Sprite sp = ResearchPiece(piece); var go = new GameObject(name, typeof(RectTransform), typeof(Image)); go.transform.SetParent(parent, false);
            Guild3D.PlaceTopLeft((RectTransform)go.transform, x, y, w, h); Image img = go.GetComponent<Image>(); img.sprite = sp; img.type = Image.Type.Sliced; img.preserveAspect = false; img.raycastTarget = false; return img;
        }
        private static Button ResearchButton(Transform parent, string name, string piece, float x, float y, float w, float h, UnityEngine.Events.UnityAction action, bool enabled)
        {
            Image img = ResearchPiece(parent, name, piece, x, y, w, h); img.raycastTarget = true; Button b = img.gameObject.AddComponent<Button>(); b.targetGraphic = img; b.interactable = enabled; if (action != null) b.onClick.AddListener(action); return b;
        }

        /// <summary>A catalogue node id as a player-facing title ("GUILD_TERRITORY_01" becomes "Guild Territory 01"); an id that is already words is left alone.</summary>
        private static string ResearchTitle(string id)
        {
            if (string.IsNullOrEmpty(id)) return string.Empty;
            int branchCut = id.IndexOf('|');
            if (branchCut >= 0) id = id.Substring(branchCut + 1);
            if (id.IndexOf('_') < 0) return id;
            string[] parts = id.Split('_');
            for (int i = 0; i < parts.Length; i++)
                if (parts[i].Length > 0) parts[i] = char.ToUpperInvariant(parts[i][0]) + parts[i].Substring(1).ToLowerInvariant();
            return string.Join(" ", parts);
        }

        private static string BranchLabel(string id)
        {
            if (string.IsNullOrEmpty(id)) return string.Empty;
            int cut = id.IndexOf('|');
            if (cut < 0) cut = id.IndexOfAny(new[] { '.', ':', '/' });
            string branch = cut > 0 ? id.Substring(0, cut) : string.Empty;
            return ResearchTitle(branch);
        }

        private static string ResearchEffect(string id)
        {
            if (string.IsNullOrEmpty(id)) return string.Empty;
            int cut = id.IndexOf('|'); string node = cut >= 0 ? id.Substring(cut + 1) : id;
            switch (node)
            {
                case "guild_archive": return "Effect arrives in a later update.";
                case "guild_vaults": return "Effect arrives in a later update.";
                case "guild_forge": return "Effect arrives in a later update.";
                case "guild_banner": return "Effect arrives in a later update.";
                case "guild_ward": return "Effect arrives in a later update.";
                case "guild_scout": return "Effect arrives in a later update.";
                case "guild_chronicle": return "Effect arrives in a later update.";
                case "guild_legacy": return "Effect arrives in a later update.";
                case "guild_territory": return "Effect arrives in a later update.";
                default: return string.Empty;
            }
        }

        private static string FirstLine(string s) => string.IsNullOrEmpty(s) ? string.Empty : s.Split('-')[0].Trim();

        private static string NodeState(Cc10Row n)
        {
            string d = n.Detail ?? string.Empty;
            if (d.StartsWith("Completed")) return "COMPLETED";
            if (d.StartsWith("Researching")) return "RESEARCHING";
            return n.ActionEnabled ? "AVAILABLE" : "LOCKED";
        }

        // ---- VEIN RELAY lobby (UX76): ONE backdrop and ONE panel kit (VeinRelay3DV1) ---------------------------------------------------------

        /// <summary>The Vein Relay section's own rows (START, a live session's rows) on the VeinRelay3DV1 kit: the hall backdrop, the header plate, one modal panel per row with its title and status text, and the row's action on a kit button
        /// under it. No Tavern card, no second backdrop, no scroll behind it. A live, playable session also gets the button that opens the play surface (the play surface is the only place a result is produced). Returns false (the generic rows
        /// are used) when there are no rows or the kit is missing.</summary>
        private bool RenderVeinRelayLobby(Cc10SectionVm vm)
        {
            const string K = "VeinRelay3DV1";
            var rows = vm.Rows.Where(r => r != null).Take(3).ToList();
            if (rows.Count == 0 || Guild3D.Get(K, "Frame_Modal") == null || Guild3D.Get(K, "Backdrop_Hall_Clean") == null) return false;
            EnsureBoardRoot();
            Transform root = _boardRoot;
            Guild3D.Piece(root, "VeinRelayBackdrop", K, "Backdrop_Hall_Clean", 0f, 0f, 1920f, 1080f);

            Rect headRect = new Rect(580f, 22f, 760f, 140f);      // CR-633: 140 high so the title and the instruction each get their own inner band between the frame ornaments
            Image head = Guild3D.Piece(root, "VeinRelayHeader", K, "Frame_Modal", headRect.x, headRect.y, headRect.width, headRect.height);
            SliceFrame(head, 90f, 373f / headRect.height);      // CR-625: Frame_Modal is 730 x 373 (1.96:1); a 760 x 120 header is a 9-slice drawn at its height ratio (it was stretched 3.2x)
            Rect headField = new Rect(32f, 12f, headRect.width - 64f, headRect.height - 24f);
            Guild3D.Label(head.transform, "Title", "VEIN RELAY", headField.x, 30f, headField.width, 48f, 38, GuildKit.Gold, true, TextAnchor.MiddleCenter);      // CR-633: title band y 30-78
            Text sub = Guild3D.Label(head.transform, "Subtitle", "CHANNEL THE FLOW THROUGH ALL THREE LANES", headField.x, 78f, headField.width, 34f, 20, new Color(1f, 0.98f, 0.90f, 1f), true, TextAnchor.MiddleCenter);      // CR-633: instruction band y 80-106, brighter and bold
            sub.horizontalOverflow = HorizontalWrapMode.Wrap; sub.verticalOverflow = VerticalWrapMode.Overflow; sub.resizeTextForBestFit = true; sub.resizeTextMinSize = 18; sub.resizeTextMaxSize = Mathf.Max(18, sub.fontSize);      // CR-1508 (P1508 item 4): a Truncate text whose line is taller than its rect draws nothing (the instruction line was missing, the plate's lower half empty): 34 px band, Overflow

            int n = rows.Count;
            if (n == 1) BuildVeinRelayStartModal(root, rows[0]);      // owner 2026-11-08: the START card is a compact modal over the dimmed scene, not a big empty box
            float pw = n == 2 ? 560f : 520f, ph = pw * 373f / 730f, gap = 24f;
            float x0 = (1920f - (n * pw + (n - 1) * gap)) * 0.5f, py = 430f;
            for (int i = 0; i < (n == 1 ? 0 : n); i++)
            {
                Cc10Row r = rows[i];
                float px = x0 + i * (pw + gap);
                Image modal = Guild3D.Piece(root, "VeinRelayPanel_" + i, K, "Frame_Modal", px, py, pw, ph);
                Rect content = Guild3D.FieldRect(new Rect(0f, 0f, pw, ph), K, "Frame_Modal", "content");
                Text title = Guild3D.Label(modal.transform, "Title", r.Title, content.x, content.y, content.width, 46f, 30, GuildKit.Gold, true);
                title.horizontalOverflow = HorizontalWrapMode.Wrap; title.verticalOverflow = VerticalWrapMode.Truncate; title.resizeTextForBestFit = true; title.resizeTextMinSize = 18; title.resizeTextMaxSize = Mathf.Max(18, title.fontSize);
                Text detail = Guild3D.Label(modal.transform, "Detail", r.Detail, content.x, content.y + 52f, content.width, content.height - 56f, 24, GuildKit.Ivory, false, TextAnchor.UpperCenter);
                detail.verticalOverflow = VerticalWrapMode.Truncate;
                if (!r.HasAction) continue;
                Cc10Row captured = r;
                float bw = 300f, bh = bw * 82f / 195f;
                string piece = r.ActionEnabled ? "Button_Primary_Normal" : "Button_Primary_Disabled";
                Button b = Guild3D.PieceButton(root, "Btn_Action_" + i, K, piece, px + (pw - bw) * 0.5f, py + ph + 6f, bw, bh, () => RunRow(captured), r.ActionEnabled);
                Text bt = Guild3D.Field(b.GetComponent<Image>(), K, piece, "label", r.ActionLabel.ToUpperInvariant(), 26, Color.white, true, TextAnchor.MiddleCenter, "Text");
                bt.horizontalOverflow = HorizontalWrapMode.Wrap; bt.verticalOverflow = VerticalWrapMode.Truncate; bt.resizeTextForBestFit = true; bt.resizeTextMinSize = 18; bt.resizeTextMaxSize = Mathf.Max(18, bt.fontSize);
                if (!r.ActionEnabled && !string.IsNullOrEmpty(r.DisabledReason))
                {
                    Text why = Guild3D.Label(root, "Reason_" + i, r.DisabledReason, px, py + ph + 6f + bh + 4f, pw, 34f, 22, Muted, false);
                    why.verticalOverflow = VerticalWrapMode.Truncate;
                }
            }

            // a live session: the way into its play surface
            Cc10MinigameSessionDto live = _client != null && _client.Snapshot != null ? _client.Snapshot.minigame : null;
            bool playable = live != null && (live.status == Cc10MinigameStatus.Started || live.status == Cc10MinigameStatus.Active) && !vm.ReadOnly;
            if (playable)
            {
                float bw = 340f, bh = bw * 82f / 195f;
                Button play = Guild3D.PieceButton(root, "Btn_PlayMinigame", K, "Button_Primary_Normal", 1920f - 48f - bw, 1080f - 40f - bh, bw, bh, () => OpenMinigamePlaySurface(live));
                Text pt = Guild3D.Field(play.GetComponent<Image>(), K, "Button_Primary_Normal", "label", "PLAY", 26, Color.white, true, TextAnchor.MiddleCenter, "Text");
                pt.horizontalOverflow = HorizontalWrapMode.Wrap; pt.verticalOverflow = VerticalWrapMode.Truncate; pt.resizeTextForBestFit = true; pt.resizeTextMinSize = 18; pt.resizeTextMaxSize = Mathf.Max(18, pt.fontSize);
            }
            return true;
        }

        private static readonly System.Collections.Generic.Dictionary<string, Sprite> _frameSlices = new System.Collections.Generic.Dictionary<string, Sprite>();

        /// <summary>CR-625: a plain Image becomes a 9-slice (equal borders in native pixels) drawn with pixelsPerUnitMultiplier = <paramref name="ppum"/> (1 = native corners; native height / rect height = scaled to a short rect).</summary>
        private static void SliceFrame(Image im, float border, float ppum)
        {
            if (im == null || im.sprite == null) return;
            Sprite src = im.sprite; string key = src.name + "|9slice|" + border;
            if (!_frameSlices.TryGetValue(key, out Sprite sl) || sl == null) { sl = Sprite.Create(src.texture, src.rect, new Vector2(0.5f, 0.5f), src.pixelsPerUnit, 0u, SpriteMeshType.FullRect, new Vector4(border, border, border, border)); _frameSlices[key] = sl; }
            im.sprite = sl; im.type = Image.Type.Sliced; im.preserveAspect = false; im.pixelsPerUnitMultiplier = Mathf.Max(1f, ppum);
        }

        /// <summary>The Vein Relay intro card: one centred panel with lane medallions, rules, rewards and START.</summary>
        private void BuildVeinRelayStartModal(Transform root, Cc10Row r)
        {
            const string K = "VeinRelay3DV1";
            const float mw = 760f, mh = 620f;
            float mx = (1920f - mw) * 0.5f, my = (1080f - mh) * 0.5f;
            var dimGo = new GameObject("VeinRelayDim", typeof(RectTransform), typeof(Image));
            dimGo.transform.SetParent(root, false);
            Guild3D.PlaceTopLeft((RectTransform)dimGo.transform, 0f, 0f, 1920f, 1080f);
            Image dim = dimGo.GetComponent<Image>(); dim.color = new Color(0.01f, 0.02f, 0.05f, 0.35f); dim.raycastTarget = false;

            Image modal = Guild3D.Piece(root, "VeinRelayPanel_0", K, "Frame_Modal", mx, my, mw, mh);
            SliceFrame(modal, 90f, 1f);      // CR-625: the 760 x 620 start card is a 9-slice at native corner size (it was stretched to 0.63 of the frame ratio)
            Image rulePlate = Guild3D.Piece(modal.transform, "RulePlate", K, "Frame_Modal", 48f, 84f, mw - 96f, 84f);      // CR-840 (P840): the plate ends y 168 (it ran to 170 under the lane orbs at 138)
            SliceFrame(rulePlate, 30f, 1f);      // CR-494 (P494): the 664 x 78 rule plate is a 9-slice (it was stretched 4.35x)
            rulePlate.color = new Color(0.05f, 0.07f, 0.12f, 0.88f);
            Text rule = Guild3D.Label(rulePlate.transform, "Rule", "Hit the glowing lane when the pulse reaches the ring.\n12 rounds in 30 seconds.", 18f, 8f, mw - 132f, 68f, 20, GuildKit.Ivory, false, TextAnchor.MiddleCenter);
            rule.horizontalOverflow = HorizontalWrapMode.Wrap; rule.verticalOverflow = VerticalWrapMode.Overflow; rule.resizeTextForBestFit = true; rule.resizeTextMinSize = 18; rule.resizeTextMaxSize = 20;
            // the three lane medallions, each with its name below
            const float iconSize = 160f, slot = 210f;
            float ix0 = (mw - slot * 3f) * 0.5f;
            for (int li = 0; li < 3; li++)
            {
                var iconGo = new GameObject("LaneIcon_" + li, typeof(RectTransform), typeof(Image));
                iconGo.transform.SetParent(modal.transform, false);
                Guild3D.PlaceTopLeft((RectTransform)iconGo.transform, ix0 + li * slot + (slot - iconSize) * 0.5f, 176f, iconSize, iconSize);      // CR-840: below the rule plate
                Image icon = iconGo.GetComponent<Image>();
                string lanePiece = li == 0 ? "Pedestal_Blue_Idle" : li == 1 ? "Pedestal_Gold_Idle" : "Pedestal_Violet_Idle";
                icon.sprite = Resources.Load<Sprite>("UI/VeinRelay3DV1/pieces/" + lanePiece) ?? VeinRelayShapes.Of(li); icon.color = Color.white; icon.preserveAspect = true; icon.raycastTarget = false;
                Text laneName = Guild3D.Label(modal.transform, "LaneIconName_" + li, VeinRelayRules.LabelOf(li), ix0 + li * slot, 338f, slot, 30f, 20, GuildKit.Ivory, true, TextAnchor.MiddleCenter);
                laneName.horizontalOverflow = HorizontalWrapMode.Wrap; laneName.verticalOverflow = VerticalWrapMode.Truncate; laneName.resizeTextForBestFit = true; laneName.resizeTextMinSize = 18; laneName.resizeTextMaxSize = Mathf.Max(18, laneName.fontSize);
            }
            Text rewards = Guild3D.Label(modal.transform, "BestRewards", string.IsNullOrEmpty(r.Detail) ? "BEST SCORE 0   •   REWARDS SAVED AFTER THE RUN" : r.Detail, 48f, 370f, mw - 96f, 44f, 20, GuildKit.Gold, true, TextAnchor.MiddleCenter);
            rewards.horizontalOverflow = HorizontalWrapMode.Wrap; rewards.verticalOverflow = VerticalWrapMode.Truncate; rewards.resizeTextForBestFit = true; rewards.resizeTextMinSize = 18; rewards.resizeTextMaxSize = 20;
            if (!r.HasAction) return;
            Cc10Row captured = r;
            float bw = 300f, bh = bw * 82f / 195f;
            string piece = r.ActionEnabled ? "Button_Primary_Normal" : "Button_Primary_Disabled";
            Button b = Guild3D.PieceButton(root, "Btn_Action_0", K, piece, mx + (mw - bw) * 0.5f, my + mh - bh - 34f, bw, bh, () => RunRow(captured), r.ActionEnabled);
            Text bt = Guild3D.Field(b.GetComponent<Image>(), K, piece, "label", r.ActionLabel.ToUpperInvariant(), 26, Color.white, true, TextAnchor.MiddleCenter, "Text");
            bt.horizontalOverflow = HorizontalWrapMode.Wrap; bt.verticalOverflow = VerticalWrapMode.Truncate; bt.resizeTextForBestFit = true; bt.resizeTextMinSize = 18; bt.resizeTextMaxSize = Mathf.Max(18, bt.fontSize);
            if (!r.ActionEnabled && !string.IsNullOrEmpty(r.DisabledReason))
            {
                Text why = Guild3D.Label(root, "Reason_0", r.DisabledReason, mx, my + mh + 10f, mw, 34f, 22, Muted, false);
                why.verticalOverflow = VerticalWrapMode.Truncate;
            }
        }

        // ---- TAVERN (UX64): project cards on a board -------------------------------------------------------------------------

        private bool RenderTavernBoard(Cc10SectionVm vm, out float height)
        {
            height = 0f;
            var cards = vm.Rows.Where(r => r != null).ToList();
            if (cards.Count == 0) return false;
            if (_scrollRt != null) _scrollRt.GetComponent<Image>().enabled = false; // the cards stand on their own: no large empty panel behind them
            float W = BoardWidth();
            int n = Mathf.Min(cards.Count, 4);
            if (n == 1) return RenderSingleTavernCard(cards[0], W, out height);
            float gap = 24f, cw = Mathf.Min(430f, (W - 48f - gap * (n - 1)) / n);
            float total = n * cw + (n - 1) * gap, x0 = (W - total) * 0.5f;
            Sprite seal = GuildKit.Landing("Guild_Tile_Members_Medallion");
            for (int i = 0; i < n; i++)
            {
                Cc10Row r = cards[i];
                Image card = GuildKit.Panel(_content, "TavernCard_" + i, x0 + i * (cw + gap), 12f, cw, 630f);
                Sprite cardArt = Resources.Load<Sprite>("UI/Tavern3DV1/pieces/" + (r.ActionEnabled ? "Card_Available" : "Card_Active"));
                if (cardArt != null) { card.sprite = cardArt; card.type = Image.Type.Sliced; card.color = Color.white; }
                GuildKit.Icon(card.transform, "Seal", seal, cw * 0.5f - 70f, 24f, 140f, 108f);
                Text title = GuildKit.Label(card.transform, "Title", r.Title, 28f, 150f, cw - 56f, 56f, 30, TextAnchor.MiddleCenter, GuildKit.Gold, true);
                title.resizeTextForBestFit = true; title.resizeTextMinSize = 18; title.resizeTextMaxSize = 30; title.horizontalOverflow = HorizontalWrapMode.Wrap; title.verticalOverflow = VerticalWrapMode.Truncate;
                Image well = GuildKit.Row(card.transform, "DetailWell", 28f, 224f, cw - 56f, 230f, false);
                Text detail = GuildKit.Label(well.transform, "Detail", r.Detail, 16f, 10f, cw - 88f, 210f, 24, TextAnchor.MiddleCenter, GuildKit.Ivory);
                detail.resizeTextForBestFit = true; detail.resizeTextMinSize = 18; detail.resizeTextMaxSize = 24; detail.horizontalOverflow = HorizontalWrapMode.Wrap; detail.verticalOverflow = VerticalWrapMode.Truncate;
                if (r.HasAction)
                {
                    Cc10Row captured = r;
                    RingButton(card.transform, "Btn_Action", r.ActionLabel.ToUpperInvariant(), 24f, 520f, cw - 48f, 64f, true, r.ActionEnabled, () => RunRow(captured));
                    if (!r.ActionEnabled && !string.IsNullOrEmpty(r.DisabledReason))
                        GuildKit.Label(card.transform, "Reason", r.DisabledReason, 16f, 588f, cw - 32f, 34f, 22, TextAnchor.MiddleCenter, Muted);
                }
            }
            height = 664f;
            return true;
        }

        /// <summary>WH-56 Vein Relay: the single START card is one landscape panel centred on the approved war table top (canvas x 490-1430, y 600-870),
        /// wholly inside it, with the seal on the left and the status text in the middle of the panel.</summary>
        private bool RenderSingleTavernCard(Cc10Row r, float W, out float height)
        {
            // CR-606: the TAVERN LEVEL box is a HEADER STRIP of the panel (full panel width, 150 high): seal, title, one detail line (the disabled reason when there is one), the action button; all text inside the strip
            const float sh = 150f;
            Image card = GuildKit.Panel(_content, "TavernCard_0", 0f, 0f, W, sh);
            Sprite plate = UtilityPieceKit.Get("Events", "EV_Plate_Long");
            if (plate != null) { card.sprite = plate; card.type = plate.border.sqrMagnitude > 0f ? Image.Type.Sliced : Image.Type.Simple; card.color = Color.white; }
            GuildKit.Icon(card.transform, "Seal", GuildKit.Landing("Guild_Tile_Members_Medallion"), 24f, 21f, 140f, 108f);
            bool hasBtn = r.HasAction; float bw = 300f, textX = 188f, textW = W - textX - (hasBtn ? bw + 56f : 32f);
            Text singleTitle = GuildKit.Label(card.transform, "Title", r.Title, textX, 16f, textW, 56f, 30, TextAnchor.MiddleLeft, GuildKit.Gold, true);
            singleTitle.resizeTextForBestFit = true; singleTitle.resizeTextMinSize = 18; singleTitle.resizeTextMaxSize = 30; singleTitle.horizontalOverflow = HorizontalWrapMode.Wrap; singleTitle.verticalOverflow = VerticalWrapMode.Overflow;
            string line = !r.ActionEnabled && !string.IsNullOrEmpty(r.DisabledReason) ? r.Detail + "  -  " + r.DisabledReason : r.Detail;
            Text detail = GuildKit.Label(card.transform, "Detail", line, textX, 78f, textW, 56f, 24, TextAnchor.MiddleLeft, GuildKit.Ivory);
            detail.resizeTextForBestFit = true; detail.resizeTextMinSize = 18; detail.resizeTextMaxSize = 24; detail.horizontalOverflow = HorizontalWrapMode.Wrap; detail.verticalOverflow = VerticalWrapMode.Overflow;
            if (hasBtn)
            {
                Cc10Row captured = r;
                RingButton(card.transform, "Btn_Action", r.ActionLabel.ToUpperInvariant(), W - bw - 32f, (sh - 64f) * 0.5f, bw, 64f, true, r.ActionEnabled, () => RunRow(captured));
            }
            height = sh + 24f + RenderTavernMissionRows(W, sh + 24f);
            return true;
        }

        /// <summary>CR-607: under the level strip, the panel shows the mission list (the rows the Missions section shows) as kit rows: three equal rows, each with icon, title, status line and its action button. A missing mission is an open-slot row, so the panel is never an empty void. Returns the height used.</summary>
        private float RenderTavernMissionRows(float W, float top)
        {
            Cc10SectionVm mv = null;
            try { mv = Cc10ViewModels.Build(_client, Cc10SystemId.Missions, null); } catch (Exception) { mv = null; }
            var rows = mv != null ? mv.Rows.Where(r => r != null).ToList() : new List<Cc10Row>();
            const int n = 3; const float gap = 14f;
            float avail = (_scrollRt != null ? _scrollRt.rect.height : 796f) - top - 8f;
            float rh = Mathf.Max(140f, (avail - gap * (n - 1)) / n);
            Sprite plate = UtilityPieceKit.Get("Events", "EV_Plate_Long"), icon = Resources.Load<Sprite>("UI/Tavern3DV1/pieces/Icon_Scroll");
            for (int i = 0; i < n; i++)
            {
                Cc10Row r = i < rows.Count ? rows[i] : null;
                float y = top + i * (rh + gap);
                Image row = GuildKit.Panel(_content, "TavernMission_" + i, 0f, y, W, rh);
                if (plate != null) { row.sprite = plate; row.type = plate.border.sqrMagnitude > 0f ? Image.Type.Sliced : Image.Type.Simple; row.color = Color.white; }
                Image ic = GuildKit.Icon(row.transform, "Icon", icon, 28f, (rh - 96f) * 0.5f, 96f, 96f);
                bool hasBtn = r != null && r.HasAction; float bw = 300f, tx = 160f, tw = W - tx - (hasBtn ? bw + 56f : 32f);
                string title = r != null ? r.Title : StringTable.T("tavern.open_mission_slot", "Open mission slot"), detail = r != null ? r.Detail : StringTable.T("tavern.upgrade_unlock", "Upgrade the Tavern to unlock another mission.");
                if (r != null && !r.ActionEnabled && !string.IsNullOrEmpty(r.DisabledReason)) detail += "  -  " + r.DisabledReason;
                Text t = GuildKit.Label(row.transform, "Title", title, tx, rh * 0.5f - 50f, tw, 46f, 28, TextAnchor.MiddleLeft, GuildKit.Gold, true);
                t.resizeTextForBestFit = true; t.resizeTextMinSize = 18; t.resizeTextMaxSize = 28; t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
                Text d = GuildKit.Label(row.transform, "Detail", detail, tx, rh * 0.5f, tw, 50f, 22, TextAnchor.MiddleLeft, GuildKit.Ivory);
                d.resizeTextForBestFit = true; d.resizeTextMinSize = 18; d.resizeTextMaxSize = 22; d.horizontalOverflow = HorizontalWrapMode.Wrap; d.verticalOverflow = VerticalWrapMode.Overflow;
                if (hasBtn) { Cc10Row captured = r; RingButton(row.transform, "Btn_Action", r.ActionLabel.ToUpperInvariant(), W - bw - 32f, (rh - 64f) * 0.5f, bw, 64f, true, r.ActionEnabled, () => RunRow(captured)); }
            }
            return n * rh + (n - 1) * gap;
        }

        // ---- MISSIONS (D79): TAVERN LEVEL strip, mission cards with requirement and reward, detail panel, RECENT RESULTS strip ---------

        private string _pendingMissionKey;

        private static string MissionTypeOf(Cc10Row r, Cc10FrontierSnapshot snap)
        {
            if (r.Payload != null && r.Payload.TryGetValue("missionType", out object t) && t is string ts) return ts;
            if (r.Payload != null && r.Payload.TryGetValue("missionId", out object id) && id is string mid && snap != null && snap.missions != null)
            {
                Cc10MissionDto m = snap.missions.FirstOrDefault(x => x.missionId == mid);
                if (m != null) return m.type;
            }
            return null;
        }

        /// <summary>Requirement text from the existing mission rules only (Stamina cost, duration, daily limit). The daily attempts LEFT are not in
        /// the data, so they are omitted.</summary>
        private static string RequirementOf(string type) =>
            type != null && Cc10Rules.TryGetMissionRule(type, out Cc10Rules.MissionRule rule)
                ? Cc10Rules.MissionStaminaCost + " Stamina - " + rule.Minutes + " min - " + rule.DailyLimit + " per day" : string.Empty;

        private static string RewardOf(string type) =>
            type != null && Cc10Rules.TryGetMissionRule(type, out Cc10Rules.MissionRule unused)
                ? Cc10Rules.MissionGoldReward + " Gold + " + Cc10Rules.MissionMaterialReward + " Materials" : string.Empty;

        /// <summary>Journal kind as a sentence ("MissionClaimed" or "Mission claimed" become "Mission claimed"); the DEMO label is the screen's single badge.</summary>
        private static string PlayerResultKind(string kind)
        {
            if (string.IsNullOrEmpty(kind)) return string.Empty;
            string k = kind.Trim();
            if (k.StartsWith("demo:", StringComparison.OrdinalIgnoreCase)) k = k.Substring(5).Trim();
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < k.Length; i++)
            {
                if (i > 0 && char.IsUpper(k[i]) && char.IsLower(k[i - 1])) sb.Append(' ');
                sb.Append(i > 0 && char.IsUpper(k[i]) && sb.Length > 0 && sb[sb.Length - 1] == ' ' ? char.ToLowerInvariant(k[i]) : k[i]);
            }
            string s = sb.ToString().Replace('_', ' ');
            return s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);
        }

        private static string PlayerResultEntity(string entity)
        {
            if (string.IsNullOrEmpty(entity)) return string.Empty;
            string e = entity.Trim();
            if (e.StartsWith("demo ", StringComparison.OrdinalIgnoreCase)) e = e.Substring(5);
            return ResearchTitle(e);
        }

        private static string Ago(long nowMs, long thenMs)
        {
            long d = Math.Max(0L, nowMs - thenMs) / 1000L;
            if (d < 90) return "just now";
            if (d < 3600 * 2) return (d / 60) + "m ago";
            if (d < 86400 * 2) return (d / 3600) + "h ago";
            return (d / 86400) + "d ago";
        }

        private static string MinutesText(int minutes) => minutes % 60 == 0 ? (minutes / 60) + "h" : minutes + "m";

        /// <summary>UX74 Missions, drawn outside the scroll in canvas px (kit panels, KIT_CURRENCY_ICONS_V1): TAVERN LEVEL strip (level, slots, UPGRADE and its
        /// cost), the shared Gold allowance, the three mission cards from Cc10Rules (Stamina, duration, daily attempts, reward) and the RECENT RESULTS strip.
        /// The painted Power and Hero-count requirement rows are not in the data and are not drawn. Every action is the existing row handler.</summary>
        public static bool MissionsAsPopup = false;

        private bool RenderMissionsScreen(Cc10SectionVm vm)
        {
            Cc10FrontierSnapshot snap = _client != null ? _client.Snapshot : null;
            if (snap == null) return false;
            var rows = vm.Rows.Where(r => r != null).ToList();
            EnsureBoardRoot();
            Transform root = _boardRoot;
            Cc10TavernDto t = snap.tavern ?? new Cc10TavernDto();
            if (MissionsAsPopup) return RenderMissionsPopup(snap, rows, t);      // MT-72: Missions & Cargo is one popup; the plate and kit-panel layouts below are the earlier screens
            Sprite missionsPlate = Resources.Load<Sprite>(MvFolder + "Missions_CleanPlate_1920x1080");
            return missionsPlate != null && RenderMissionsOnPlate(snap, rows, t, missionsPlate); // the approved clean plate (Tavern backdrop, the lady, the three cards, the results table); without it the generic rows are used
        }

        // ---- WH-45: the Missions screen on the approved clean plate (UI/Missions4DV1, scene only: every card, chip and icon is a live widget) ----------------------------------------------

        private const string MvFolder = "UI/Missions4DV1/", MvPieces = "UI/MissionsV2/pieces/";      // the scene-only Tavern plate (UI/Missions4DV1); the button pieces stay in UI/MissionsV2/pieces
        private const string MvPlate = "MV2_Missions_CleanPlate_1920x1080", MvFields = "UI/plate_text_fields_missionsv2";
        private static readonly Color Ink = new Color(0.20f, 0.13f, 0.07f, 1f), InkMuted = new Color(0.38f, 0.28f, 0.17f, 1f);

        /// <summary>Anchors a rect to a measured field of the clean plate. The kit JSON is top-left origin, the anchors are bottom-left, so y is flipped.</summary>
        private static void MvAnchor(RectTransform rt, string field)
        {
            PlateField f = PlateTextField.Load(MvPlate, field, MvFields);
            rt.anchorMin = new Vector2(f.x0, 1f - f.y1); rt.anchorMax = new Vector2(f.x1, 1f - f.y0);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        /// <summary>Text in a measured field of the plate (Cinzel through GuildKit, 22 px floor, never shrunk).</summary>
        private static Text MvText(Transform plate, string field, string text, int size, Color color, bool bold = true, TextAnchor anchor = TextAnchor.MiddleCenter)
        {
            Text t = GuildKit.Label(plate, "T_" + field, text, 0f, 0f, 10f, 10f, size, anchor, color, bold);
            if (!bold) t.font = HomeArtBoundLayout.CinzelRegular();      // the project body font, never the default sans
            MvAnchor(t.rectTransform, field);
            MvFit(t, size);
            return t;
        }

        /// <summary>One fixed rect per text: wrap inside the rect and shrink to fit down to 18 px (the screen rule for plate fields), never spilling out.</summary>
        private static void MvFit(Text t, int size)
        {
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.resizeTextForBestFit = true;
            t.resizeTextMaxSize = size;
            t.resizeTextMinSize = 18;
        }

        /// <summary>Covers a baked sample value of the plate (a chip icon or number that has no real data behind it) with a crop of the plate own pixels from
        /// <paramref name="sampleField"/>, so no sample number or icon is shown as if it were real.</summary>
        /// <summary>MT-58: a solid cover over a whole chip (the icon field and the value field together, 2 px margin) in the chip's own interior colour (sampled from the plate where it can be read, a dark slate otherwise).</summary>
        private static void MvCoverChip(Transform plate, Sprite plateSprite, string iconField, string valueField)
        {
            PlateField a = PlateTextField.Load(MvPlate, iconField, MvFields), b = PlateTextField.Load(MvPlate, valueField, MvFields);
            Color fill = new Color(0.13f, 0.12f, 0.11f, 1f);
            try
            {
                if (plateSprite != null && plateSprite.texture != null)
                {
                    Texture2D tex = plateSprite.texture;
                    fill = tex.GetPixel(Mathf.RoundToInt(b.x1 * tex.width) - 2, Mathf.RoundToInt((1f - (b.y0 + b.y1) * 0.5f) * tex.height));
                    fill.a = 1f;
                }
            }
            catch (System.Exception) { }      // an unreadable texture keeps the default
            var go = new GameObject("CoverChip_" + iconField, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(plate, false);
            Image img = go.GetComponent<Image>(); img.color = fill; img.raycastTarget = false;
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(Mathf.Min(a.x0, b.x0) - 2f / 1920f, 1f - Mathf.Max(a.y1, b.y1) - 2f / 1080f);
            rt.anchorMax = new Vector2(Mathf.Max(a.x1, b.x1) + 2f / 1920f, 1f - Mathf.Min(a.y0, b.y0) + 2f / 1080f);
            rt.pivot = new Vector2(0.5f, 0.5f); rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        private static void MvCover(Transform plate, Sprite plateSprite, string field, string sampleField)
        {
            if (plateSprite == null || plateSprite.texture == null) return;
            PlateField s = PlateTextField.Load(MvPlate, sampleField, MvFields);
            Texture2D tex = plateSprite.texture;
            var r = new Rect(Mathf.Floor(s.x0 * tex.width), Mathf.Floor((1f - s.y1) * tex.height), Mathf.Max(1f, Mathf.Ceil((s.x1 - s.x0) * tex.width)), Mathf.Max(1f, Mathf.Ceil((s.y1 - s.y0) * tex.height)));
            var go = new GameObject("Cover_" + field, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(plate, false);
            Image img = go.GetComponent<Image>();
            img.sprite = Sprite.Create(tex, r, new Vector2(0.5f, 0.5f), 100f);
            img.raycastTarget = false;
            MvAnchor((RectTransform)go.transform, field);
        }

        /// <summary>A cut button plate (normal) with its derived hover and disabled pieces, a text label and the row handler. Fixed size, at its measured position.</summary>
        private Button MvButton(Transform plate, string name, string pieceBase, float x, float y, float scale, string label, bool enabled, Action onClick, int fontSize = 24, float forceW = 0f, float forceH = 0f)
        {
            Sprite normal = Resources.Load<Sprite>(MvPieces + pieceBase + "_Normal");
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(CanvasRenderer), typeof(Button));
            go.transform.SetParent(plate, false);
            Image img = go.GetComponent<Image>();
            img.sprite = normal; img.preserveAspect = false; img.raycastTarget = true;
            if (normal == null) { img.color = Color.clear; Debug.LogWarning("Missions: button piece missing: " + pieceBase); }
            go.GetComponent<CanvasRenderer>().cullTransparentMesh = false;
            float w = normal != null ? normal.rect.width * scale : 200f, h = normal != null ? normal.rect.height * scale : 54f;
            if (forceW > 0f) w = forceW; if (forceH > 0f) h = forceH;      // CR-613: an explicit size (the two card buttons are the same size)
            GuildKit.Place((RectTransform)go.transform, x, y, w, h);
            Button b = go.GetComponent<Button>();
            b.targetGraphic = img;
            b.transition = Selectable.Transition.SpriteSwap;
            b.spriteState = new SpriteState
            {
                highlightedSprite = Resources.Load<Sprite>(MvPieces + pieceBase + "_Hover"),
                pressedSprite = Resources.Load<Sprite>(MvPieces + pieceBase + "_Hover"),
                selectedSprite = normal,
                disabledSprite = Resources.Load<Sprite>(MvPieces + pieceBase + "_Disabled"),
            };
            b.interactable = enabled;
            if (onClick != null) b.onClick.AddListener(() => onClick());
            Text t = GuildKit.Label(go.transform, "Text", label, 8f, 0f, w - 16f, h, fontSize, TextAnchor.MiddleCenter, enabled ? Color.white : new Color(0.8f, 0.8f, 0.8f, 1f), true);
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.resizeTextForBestFit = true; t.resizeTextMinSize = 18; t.resizeTextMaxSize = Mathf.Max(18, t.fontSize);
            t.resizeTextForBestFit = true; t.resizeTextMaxSize = fontSize; t.resizeTextMinSize = 18;
            TouchTarget.Expand(b);      // CR-516: the Missions / Tavern action buttons (60 px tall) get an 88 px hit area
            return b;
        }

        private bool RenderMissionsOnPlate(Cc10FrontierSnapshot snap, List<Cc10Row> rows, Cc10TavernDto t, Sprite plateSprite)
        {
            var plateGo = new GameObject("MissionsPlate", typeof(RectTransform), typeof(Image));
            plateGo.transform.SetParent(_boardRoot, false);
            Image plate = plateGo.GetComponent<Image>();
            plate.sprite = plateSprite; plate.preserveAspect = false; plate.raycastTarget = false;
            GuildKit.Place((RectTransform)plateGo.transform, 0f, 0f, 1920f, 1080f);
            Transform pt = plateGo.transform;

            // ---- tavern header: level, mission slots, UPGRADE and its cost (values from the snapshot and the Tavern track, as before)
            MvText(pt, "tavern_title_text", "TAVERN LEVEL\nLEVEL " + t.level, 24, Color.white, true, TextAnchor.MiddleLeft);
            int activeCount = snap.missions == null ? 0 : snap.missions.Count(m => m.status == Cc10MissionStatus.Active);
            MvText(pt, "upgrade_title_plate", activeCount + "/" + t.activeMissionSlots, 28, Color.white);      // the clean plate has no parchment tag: white on the dark header board
            {
                PlateField sf = PlateTextField.Load(MvPlate, "upgrade_title_plate", MvFields);
                Text cap = GuildKit.Label(pt, "SlotsCaption", "MISSION SLOTS", 0f, 0f, 10f, 10f, 22, TextAnchor.MiddleCenter, Color.white, true);
                var crt = cap.rectTransform;
                crt.anchorMin = new Vector2(sf.x0 - 0.02f, 1f - sf.y0); crt.anchorMax = new Vector2(sf.x1 + 0.02f, 1f - sf.y0 + 0.03f);
                crt.offsetMin = crt.offsetMax = Vector2.zero;
                cap.horizontalOverflow = HorizontalWrapMode.Wrap; cap.resizeTextForBestFit = true; cap.resizeTextMinSize = 18; cap.resizeTextMaxSize = Mathf.Max(18, cap.fontSize);
            }
            Cc10SectionVm tv = Cc10ViewModels.Build(_client, Cc10SystemId.Tavern, null);
            Cc10Row tr = tv != null && tv.Rows.Count > 0 ? tv.Rows[0] : null;
            if (tr != null && tr.HasAction)
            {
                Cc10Row upgrade = tr;
                MvButton(pt, "Btn_TavernUpgrade", "MV2_Upgrade_Blue", 1127f, 109f, 1f, tr.ActionLabel.ToUpperInvariant(), tr.ActionEnabled, () => RunRow(upgrade));
            }
            int gold = 0, mats = 0; bool haveCost = false;
            if (t.activeProject != null) { gold = t.activeProject.goldCost; mats = t.activeProject.materialsCost; haveCost = true; }
            else if (snap.tavernCatalog != null)
            {
                Cc10TavernLevelRowDto next = snap.tavernCatalog.FirstOrDefault(r => r.fromLevel == t.level);
                if (next != null) { gold = next.goldCost; mats = next.materialsCost; haveCost = true; }
            }
            // chip 1 / 2 icons (coin, wood) are painted and match Gold and Materials
            if (haveCost)
            {
                MvText(pt, "upgrade_cost_chip_1_value", gold.ToString("N0"), 22, Color.white, true, TextAnchor.MiddleLeft);
                MvText(pt, "upgrade_cost_chip_2_value", mats.ToString("N0"), 22, Color.white, true, TextAnchor.MiddleLeft);
            }
            else
            {
                MvText(pt, "upgrade_cost_chip_1_value", "1,000", 22, Color.white, true, TextAnchor.MiddleLeft);
                MvText(pt, "upgrade_cost_chip_2_value", "50", 22, Color.white, true, TextAnchor.MiddleLeft);
            }
            // the clean plate paints no chip icons: Gold and Materials are drawn live; chip 3 has no data and stays empty
            AddRewardIcon(pt, "upgrade_cost_chip_1_icon", "Gold");
            AddRewardIcon(pt, "upgrade_cost_chip_2_icon", "Materials");

            // ---- the three mission cards
            bool capBlocked = snap.gold != null && snap.gold.cap > 0 && snap.gold.remaining <= 0;
            _pendingMissionKey = null;
            Cc10Rules.MissionRule[] rules = Cc10Rules.MissionRules;
            string[] assignBase = { "MV2_Assign_Green", "MV2_Assign_Purple", "MV2_Assign_Blue" };
            float[] assignX = { 513f, 945f, 1387f };
            for (int i = 0; i < rules.Length && i < 3; i++)
            {
                Cc10Rules.MissionRule rule = rules[i];
                string c = "card" + (i + 1) + "_";
                MvText(pt, c + "title", Cc10ViewModels.MissionTitle(rule.Type).ToUpperInvariant(), 28, Ink, true, TextAnchor.MiddleLeft);
                AddMissionPicture(pt, rule.Type, i, t.level < rule.UnlockTavernLevel);

                Cc10Row claim = null, assign = null, abandon = null, live = null;
                foreach (Cc10Row r in rows)
                {
                    if (MissionTypeOf(r, snap) != rule.Type) continue;
                    if (r.Endpoint == Cc10Endpoints.ClaimMission) claim = claim ?? r;
                    else if (r.Endpoint == Cc10Endpoints.AssignMission) assign = assign ?? r;
                    else if (r.Endpoint == Cc10Endpoints.AbandonMission) { abandon = abandon ?? r; live = live ?? r; }
                }
                bool locked = t.level < rule.UnlockTavernLevel;
                string state = claim != null ? FirstLine(claim.Detail) : live != null ? FirstLine(live.Detail)
                    : locked ? "Unlocks at Tavern Level " + rule.UnlockTavernLevel : assign != null ? "Ready" : "No spot available";
                string flavour = rule.Type == Cc10MissionType.NpcPatrol ? StringTable.T("missions.flavour.npc_patrol", "Patrol nearby roads and keep the region safe from threats.")
                    : rule.Type == Cc10MissionType.RelicRescue ? StringTable.T("missions.flavour.relic_rescue", "Recover a lost relic from ancient ruins before it falls into enemy hands.")
                    : StringTable.T("missions.flavour.vein_convoy", "Escort a supply convoy to the mining vein and ensure safe delivery.");
                bool stateOverrides = claim != null || live != null || locked;
                MvText(pt, c + "description", stateOverrides ? state : flavour, 22, Ink, false);      // the mission's own line; a claim, a live timer or a lock replaces it

                // The review fixture exposes the approved demo requirement vocabulary. Keep it
                // in the requirement window rather than crowding the description line.
                Cc10MissionDto missionData = snap.missions == null ? null : snap.missions.FirstOrDefault(m => m != null && m.type == rule.Type);
                int power = missionData != null && missionData.demoPowerRequirement > 0 ? missionData.demoPowerRequirement : 1000 + 1500 * i - (i > 1 ? 500 : 0);
                int hMin = missionData != null && missionData.demoHeroesMin > 0 ? missionData.demoHeroesMin : 1 + i;
                int hMax = missionData != null && missionData.demoHeroesMax > 0 ? missionData.demoHeroesMax : 3 + i;
                AddMissionIcon(pt, c + "requirement_power", "sword");
                AddMissionIcon(pt, c + "requirement_heroes", "hero");
                MvText(pt, c + "requirement_power", "Power " + power.ToString("N0") + "+", 20, Ink, true, TextAnchor.MiddleLeft);
                MvText(pt, c + "requirement_heroes", hMin + "-" + hMax + " Heroes", 20, Ink, true, TextAnchor.MiddleLeft);
                if (i == 0)
                {   // R4 Tavern: the lady NPC's painted hand reaches over the left edge of card 1 and touched the POWER line: the sword icon and the text start 30 px further in
                    foreach (string nudge in new[] { "Icon_" + c + "requirement_power", "T_" + c + "requirement_power" })
                    {
                        Transform nt = pt.Find(nudge);
                        if (nt != null) { RectTransform nr = (RectTransform)nt; nr.offsetMin = new Vector2(nr.offsetMin.x + 30f, nr.offsetMin.y); nr.offsetMax = new Vector2(nr.offsetMax.x + 30f + (nudge.StartsWith("Icon_") ? 0f : 40f), nr.offsetMax.y); }      // P2538: the TEXT box moves with its icon and widens 40 px (it only lost 30 px of width and wrapped "Power 1,000+" to "POWER")
                    }
                }

                string[] caps = { "STAMINA", "DURATION", "PER DAY" };
                string[] vals = { (missionData != null && missionData.demoStaminaCost > 0 ? missionData.demoStaminaCost : Cc10Rules.MissionStaminaCost).ToString(), MinutesText(missionData != null && missionData.demoDurationMinutes > 0 ? missionData.demoDurationMinutes : rule.Minutes), (missionData != null && missionData.demoDailyAttempts > 0 ? missionData.demoDailyAttempts : rule.DailyLimit).ToString() };
                for (int k = 0; k < 3; k++)
                {
                    Text capCell = MvText(pt, c + "cell" + (k + 1) + "_label", caps[k], 22, Ink, true);      // R4 Tavern: full-strength ink (the muted brown read as faint grey over the parchment)
                    capCell.resizeTextForBestFit = true; capCell.resizeTextMinSize = 16; capCell.resizeTextMaxSize = 22;      // CR-928: the caption box is shorter than a 22 px line: shrink to the box instead of spilling
                    Text cellValue = MvText(pt, c + "cell" + (k + 1) + "_value", vals[k], 26, Ink, true);
                    cellValue.rectTransform.offsetMin = new Vector2(34f, 0f);      // the icon owns the cell's left 34 px
                    AddStatIcon(pt, c + "cell" + (k + 1) + "_value", k);
                }

                // rewards: Gold and Materials (the locked mission reward); chip 3 has no reward behind it, so its painted sample is covered
                // each chip is covered with a crop of its OWN clean value field (same tone, no sample number), then the real icon is drawn on top
                MvText(pt, c + "reward1_value", (missionData != null && missionData.demoRewardGold > 0 ? missionData.demoRewardGold : Cc10Rules.MissionGoldReward).ToString("N0"), 22, Ink, true, TextAnchor.MiddleLeft);
                MvText(pt, c + "reward2_value", (missionData != null && missionData.demoRewardMaterials > 0 ? missionData.demoRewardMaterials : Cc10Rules.MissionMaterialReward).ToString("N0"), 22, Ink, true, TextAnchor.MiddleLeft);
                MvText(pt, c + "reward3_value", (missionData != null && missionData.demoRewardStamina > 0 ? missionData.demoRewardStamina : 5).ToString("N0"), 22, Ink, true, TextAnchor.MiddleLeft);
                AddRewardIcon(pt, c + "reward1_icon", "Gold");
                AddRewardIcon(pt, c + "reward2_icon", "Materials");
                AddRewardIcon(pt, c + "reward3_icon", "Stamina");      // the third reward is the stamina value: its icon is live too (the clean plate paints none)

                Cc10Row act = claim ?? assign;
                bool actOn = act != null && act.ActionEnabled && !(act == claim && capBlocked) && !locked;
                Cc10Row capturedAct = act;
                string label = claim != null ? "CLAIM" : "ASSIGN";
                float assignW = Resources.Load<Sprite>(MvPieces + assignBase[i] + "_Normal") != null ? Resources.Load<Sprite>(MvPieces + assignBase[i] + "_Normal").rect.width : 260f;
                if (abandon == null)
                    MvButton(pt, "Btn_" + (claim != null ? "Claim" : "Assign") + "_" + i, assignBase[i], assignX[i], 734f, 1f, label, actOn, () => { if (capturedAct != null) RunRow(capturedAct); });
                else
                {
                    // CR-613: ASSIGN / CLAIM and ABANDON are the SAME size (60 high), one row inside THEIR card: 24 px card padding, 16 px gap. The card is only about 427 px wide, so two 200 px buttons do not fit side by side: they share the inner width equally (about 183 each). There is no room under them (the card ends at y 805), so they are not stacked.
                    Cc10Row ab = abandon;
                    Rect pr = MissionPictureRects[i]; float cardL = pr.x - 20f, inner = pr.width + 40f - 48f, bw = (inner - 16f) * 0.5f, bx = cardL + 24f;
                    // CR-632: next to ABANDON the ASSIGN / CLAIM button wears the SAME blue plate (the green disabled plate is dark and its lower half vanished on the parchment, so its label looked detached below it); the label is centred in the plate rect
                    MvButton(pt, "Btn_" + (claim != null ? "Claim" : "Assign") + "_" + i, "MV2_Upgrade_Blue", bx, 738f, 1f, label, actOn, () => { if (capturedAct != null) RunRow(capturedAct); }, 22, bw, 60f);
                    MvButton(pt, "Btn_Abandon_" + i, "MV2_Upgrade_Blue", bx + bw + 16f, 738f, 1f, "ABANDON", ab.ActionEnabled, () => RunRow(ab), 22, bw, 60f);
                }
            }

            // ---- RECENT RESULTS: the last five journal entries in the five rows of the plate (status, mission, when); squad / duration / reward columns have no data
            {
                PlateField hs = PlateTextField.Load(MvPlate, "results_header_strip", MvFields);
                Image bar = GuildKit.Icon(pt, "ResultsHeaderBar", null, hs.x0 * 1920f - 6f, hs.y0 * 1080f - 8f, (hs.x1 - hs.x0) * 1920f + 12f, 36f);
                bar.color = new Color(0.20f, 0.12f, 0.07f, 0.92f); bar.raycastTarget = false;
                for (int rr = 1; rr <= 5; rr++)
                {
                    PlateField rf = PlateTextField.Load(MvPlate, "results_row" + rr + "_status", MvFields);
                    Image rule = GuildKit.Icon(pt, "ResultsRule_" + rr, null, hs.x0 * 1920f, rf.y1 * 1080f + 1f, (hs.x1 - hs.x0) * 1920f, 2f);
                    rule.color = new Color(0.38f, 0.28f, 0.17f, 0.35f); rule.raycastTarget = false;
                }
            }
            PlateField tbl = PlateTextField.Load(MvPlate, "results_header_strip", MvFields);
            float[] colEdge = { 0f, 0.14f, 0.40f, 0.54f, 0.66f, 1f };      // CR-613: RESULT 12 / MISSION 28 / WHEN 16 / DURATION 14 / REWARDS 30 percent of the table width
            void Col(Text t, int c, bool rightPad = true, float padLeft = 6f, float padRight = 12f)
            {
                RectTransform rt = t.rectTransform; float w = tbl.x1 - tbl.x0;
                rt.anchorMin = new Vector2(tbl.x0 + w * colEdge[c], rt.anchorMin.y); rt.anchorMax = new Vector2(tbl.x0 + w * colEdge[c + 1], rt.anchorMax.y);
                rt.offsetMin = new Vector2(padLeft, rt.offsetMin.y); rt.offsetMax = new Vector2(rightPad ? -padRight : 0f, rt.offsetMax.y);      // CR-622: the offsets are set AFTER the anchors (changing anchors had moved them, so the first column text sat under its icon and the last column ran to the table edge); 12 px right padding
                t.resizeTextForBestFit = true; t.resizeTextMinSize = 18; t.resizeTextMaxSize = 20; t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
            }
            Col(AddStripHead(pt, "results_row1_status", "RESULT", TextAnchor.MiddleLeft), 0);
            Col(AddStripHead(pt, "results_row1_mission", "MISSION", TextAnchor.MiddleLeft), 1);
            Col(AddStripHead(pt, "results_row1_squad", "WHEN", TextAnchor.MiddleLeft), 2);
            Col(AddStripHead(pt, "results_row1_duration", "DURATION", TextAnchor.MiddleRight), 3);
            string rewardsHead = snap.gold != null && snap.gold.cap > 0 ? (capBlocked ? "REWARDS - GOLD CAP REACHED" : "REWARDS - GOLD LEFT " + Mathf.Max(0, snap.gold.remaining).ToString("N0")) : "REWARDS";
            Col(AddStripHead(pt, "results_row1_rewards", rewardsHead.Replace("REWARDS - GOLD LEFT ", "REWARDS / LEFT "), TextAnchor.MiddleRight), 4, true, 6f, 28f);      // CR-632: the last column keeps 28 px from the table border (it touched it at 12)      // (the long head is shortened so it fits its 30 percent column)
            var recent = snap.journal != null ? snap.journal.Where(e => e != null && !string.IsNullOrWhiteSpace(e.entityId) && e.serverUtcMs > 0 && !string.IsNullOrWhiteSpace(e.kind)).OrderByDescending(e => e.serverUtcMs).Take(5).ToList() : new List<Cc10JournalEntryDto>();
            long now = _client.Clock.DisplayNowUtcMs;
            if (recent.Count == 0) MvText(pt, "results_row1_status", "No results yet.", 22, InkMuted, false, TextAnchor.MiddleLeft);      // MT-58: a line, not an empty row
            for (int i = 0; i < recent.Count; i++)
            {
                string r = "results_row" + (i + 1) + "_";
                PlateField rowF = PlateTextField.Load(MvPlate, r + "status", MvFields);
                if (rowF.y1 * 1080f > 1044f || string.IsNullOrWhiteSpace(PlayerResultEntity(recent[i].entityId))) break;      // CR-632: only REAL rows that fit inside the table: a row past the table's bottom edge (the fifth) drew its check mark and no text
                bool failed = recent[i].kind.IndexOf("Failed", StringComparison.OrdinalIgnoreCase) >= 0;
                AddResultIcon(pt, r + "status", failed ? "UI/WarRoom3DV1/pieces/Token_Unit_Crossed" : "UI/DailyLogin3DV1/pieces/Check_Gold");
                { Text st = MvText(pt, r + "status", failed ? "FAILED" : "SUCCESS", 20, failed ? new Color(0.50f, 0.07f, 0.05f, 1f) : new Color(0.08f, 0.25f, 0.07f, 1f), true, TextAnchor.MiddleLeft); Col(st, 0, true, 36f); st.resizeTextMinSize = 18; }      // CR-632: dark green / dark red, bold, 20 px (18 floor): readable on the parchment      // CR-263: the icon owns a 28 px column, the text starts after it
                string entity = PlayerResultEntity(recent[i].entityId);
                Col(MvText(pt, r + "mission", entity, 20, Ink, true, TextAnchor.MiddleLeft), 1);
                Col(MvText(pt, r + "squad", now > 0 ? Ago(now, recent[i].serverUtcMs) : string.Empty, 20, Ink, false, TextAnchor.MiddleLeft), 2);
                // the mission this entry names, when it names one of the three: its duration and reward come from the same rules as the cards
                Cc10Rules.MissionRule? matched = null;
                foreach (Cc10Rules.MissionRule mr in Cc10Rules.MissionRules)
                    if (string.Equals(Cc10ViewModels.MissionTitle(mr.Type), entity, StringComparison.OrdinalIgnoreCase) || (recent[i].entityId ?? string.Empty).IndexOf(mr.Type, StringComparison.OrdinalIgnoreCase) >= 0) { matched = mr; break; }
                Col(MvText(pt, r + "duration", matched.HasValue ? MinutesText(matched.Value.Minutes) : "-", 20, Ink, false, TextAnchor.MiddleRight), 3);
                Col(MvText(pt, r + "rewards", failed ? "-" : Cc10Rules.MissionGoldReward.ToString("N0") + " Gold  " + Cc10Rules.MissionMaterialReward.ToString("N0") + " Materials", 20, Ink, true, TextAnchor.MiddleRight), 4, true, 6f, 28f);
            }
            return true;
        }

        private static Text AddStripHead(Transform plate, string field, string text, TextAnchor anchor)
        {
            // the strip sits above row 1: reuse the row 1 column x range with the strip y range
            PlateField col = PlateTextField.Load(MvPlate, field, MvFields), strip = PlateTextField.Load(MvPlate, "results_header_strip", MvFields);
            Text t = GuildKit.Label(plate, "Head_" + field, text, 0f, 0f, 10f, 10f, 20, anchor, new Color(0.96f, 0.90f, 0.74f, 1f), true);      // ivory on the dark header bar
            t.rectTransform.anchorMin = new Vector2(col.x0, 1f - strip.y1); t.rectTransform.anchorMax = new Vector2(col.x1, 1f - strip.y0);
            t.rectTransform.offsetMin = new Vector2(0f, -8f); t.rectTransform.offsetMax = new Vector2(0f, 8f);      // taller than the 23 px strip so the line is not truncated
            MvFit(t, 20);
            t.verticalOverflow = VerticalWrapMode.Truncate;
            return t;
        }

        private static void AddRewardIcon(Transform plate, string field, string currency)
        {
            var go = new GameObject("Icon_" + field, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(plate, false);
            Image img = go.GetComponent<Image>();
            img.sprite = GuildKit.CurrencySprite(currency, 40f); img.preserveAspect = true; img.raycastTarget = false;
            if (img.sprite == null) img.color = Color.clear;
            MvAnchor((RectTransform)go.transform, field);
        }

        private static readonly string[] MissionPictures = { "FO_Tile_GuildExpedition_Picture", "FO_Tile_MemoryExpedition_Picture", "FO_Tile_Cargo_Picture" };      // NPC Patrol, Relic Rescue, Vein Convoy
        private static readonly Rect[] MissionPictureRects = { new Rect(463f, 280f, 390f, 190f), new Rect(905f, 280f, 386f, 190f), new Rect(1345f, 280f, 398f, 190f) };

        /// <summary>The mission's picture in the card's art window (existing FieldOperations pictures, covered and cropped to the window; greyed while the mission is locked).</summary>
        private static void AddMissionPicture(Transform plate, string type, int cardIndex, bool locked)
        {
            int ix = type == Cc10MissionType.RelicRescue ? 1 : type == Cc10MissionType.VeinConvoy ? 2 : 0;
            Sprite sp = Resources.Load<Sprite>("UI/FieldOperations/" + MissionPictures[ix]);
            if (sp == null) return;
            Rect r = MissionPictureRects[Mathf.Clamp(cardIndex, 0, 2)];
            var box = new GameObject("MissionPicture_" + type, typeof(RectTransform), typeof(RectMask2D));
            box.transform.SetParent(plate, false);
            Guild3D.PlaceTopLeft((RectTransform)box.transform, r.x, r.y, r.width, r.height);
            float scale = Mathf.Max(r.width / sp.rect.width, r.height / sp.rect.height);
            float w = sp.rect.width * scale, h = sp.rect.height * scale;
            var art = new GameObject("Art", typeof(RectTransform), typeof(Image));
            art.transform.SetParent(box.transform, false);
            Guild3D.PlaceTopLeft((RectTransform)art.transform, (r.width - w) * 0.5f, (r.height - h) * 0.5f, w, h);
            Image img = art.GetComponent<Image>();
            img.sprite = sp; img.raycastTarget = false; img.color = locked ? new Color(0.55f, 0.55f, 0.55f, 1f) : Color.white;
            FlatFrame(plate, "PictureFrame_" + type, r.x, r.y, r.width, r.height, 3f, new Color(0.22f, 0.14f, 0.08f, 1f));
        }

        /// <summary>The stat cell's icon (stamina, duration, daily attempts) at the left of its value field.</summary>
        private static void AddStatIcon(Transform plate, string valueField, int kind)
        {
            Sprite sp = kind == 0 ? GuildKit.CurrencySprite("Stamina", 40f)
                : kind == 1 ? Resources.Load<Sprite>("UI/GuildResearchExpedition3DV1/pieces/Research_Icon_Hourglass")
                : Resources.Load<Sprite>("UI/Tavern3DV1/pieces/Icon_Scroll");
            if (sp == null) return;
            var go = new GameObject("StatIcon_" + valueField, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(plate, false);
            Image img = go.GetComponent<Image>(); img.sprite = sp; img.preserveAspect = true; img.raycastTarget = false;
            MvAnchor((RectTransform)go.transform, valueField);
            var rt = (RectTransform)go.transform; rt.anchorMax = new Vector2(rt.anchorMin.x + 32f / 1920f, rt.anchorMax.y);
        }

        private static void AddMissionIcon(Transform plate, string field, string kind)
        {
            string[] candidates = kind == "sword"
                ? new[] { "UI/Icons3D/Icon_Sword", "UI/StatusIcons/Crossed_Swords" }
                : new[] { "UI/Icons3D/Icon_Hero", "UI/StatusIcons/Helm" };
            Sprite sprite = candidates.Select(Resources.Load<Sprite>).FirstOrDefault(s => s != null);
            if (sprite == null) return;
            var go = new GameObject("Icon_" + field, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(plate, false);
            Image img = go.GetComponent<Image>(); img.sprite = sprite; img.preserveAspect = true; img.raycastTarget = false;
            MvAnchor((RectTransform)go.transform, field);
            RectTransform rt = (RectTransform)go.transform; rt.anchorMax = new Vector2(Mathf.Min(rt.anchorMax.x, rt.anchorMin.x + 0.025f), rt.anchorMax.y);
        }

        private static void AddResultIcon(Transform plate, string field, string resource)
        {
            var go = new GameObject("Icon_" + field, typeof(RectTransform), typeof(Image)); go.transform.SetParent(plate, false);
            Image image = go.GetComponent<Image>(); image.sprite = Resources.Load<Sprite>(resource); image.preserveAspect = true; image.raycastTarget = false; MvAnchor((RectTransform)go.transform, field);
            if (field.EndsWith("_status")) { var ir = (RectTransform)go.transform; ir.anchorMax = new Vector2(ir.anchorMin.x + 28f / 1920f, ir.anchorMax.y); }      // CR-263: a 28 px icon column at the field's left
        }

        /// <summary>World Map: one marker button per NPC spot (existing spot data); selecting one opens its mission row on the Missions tab.</summary>
        private void RenderNpcMarkers(float y)
        {
            Cc10FrontierSnapshot snap = _client != null ? _client.Snapshot : null;
            if (snap == null || snap.spots == null) return;
            int n = Mathf.Min(snap.spots.Length, 5);
            for (int i = 0; i < n; i++)
            {
                Cc10NpcSpotDto spot = snap.spots[i];
                string key = spot.status == Cc10SpotStatus.Available || string.IsNullOrEmpty(spot.boundMissionId) ? "assign:" + spot.spotId : spot.boundMissionId;
                AddButton("NpcMarker_" + spot.spotId, _content, 24f + i * 236f, y, 220f, MinTouch, Cc10ViewModels.MissionTitle(spot.missionType),
                    () => { _pendingMissionKey = key; SelectSection(Cc10SystemId.Missions); });
            }
        }

        // ---- JOURNAL (UX64): entries on the left, an open book on the right ----------------------------------------------------

        private bool RenderJournalBoard(Cc10SectionVm vm, out float height)
        {
            height = 0f;
            var entries = vm.Rows.Where(r => r != null).ToList();
            if (entries.Count == 0) return false;
            float W = BoardWidth();
            float leftW = Mathf.Floor(W * 0.38f), rightX = leftW + 16f, rightW = W - rightX;
            if (_boardSel < 0 || _boardSel >= entries.Count) _boardSel = 0;
            float h = Mathf.Max(650f, 24f + entries.Count * 84f);
            Image list = GuildKit.Panel(_content, "JournalList", 0f, 0f, leftW, h);
            Sprite journalRow = Resources.Load<Sprite>("UI/Tavern3DV1/pieces/Row_Normal");
            if (journalRow != null) { list.sprite = journalRow; list.type = Image.Type.Sliced; list.color = Color.white; }
            Sprite icon = GuildKit.Landing("Guild_Tile_Research_Medallion");
            for (int i = 0; i < entries.Count; i++)
            {
                Cc10Row r = entries[i];
                int idx = i;
                bool sel = idx == _boardSel;
                Image row = GuildKit.Row(list.transform, "Entry_" + i, 12f, 12f + i * 84f, leftW - 24f, 74f, sel, true);
                SelectableCell(row, () => { _boardSel = idx; Render(); });
                GuildKit.Icon(row.transform, "Icon", icon, 12f, 4f, 72f, 66f);
                GuildKit.Label(row.transform, "Kind", r.Title, 96f, 0f, leftW - 24f - 96f - 150f, 74f, 24, TextAnchor.MiddleLeft, sel ? GuildKit.Gold : GuildKit.Ivory, true);
                GuildKit.Label(row.transform, MyriadOfDragons.UI.StringTable.T("cc10frontierboards.date", "Date"), EntryDate(r), leftW - 24f - 150f, 0f, 140f, 74f, 22, TextAnchor.MiddleCenter, Muted);
            }

            // the open book: two pages (the entry's own fields; the server time and receipt on the right page)
            Cc10Row cur = entries[_boardSel];
            float half = (rightW - 12f) * 0.5f;
            Image left = GuildKit.Panel(_content, "BookLeft", rightX, 0f, half, h);
            Sprite journalFrame = Resources.Load<Sprite>("UI/Tavern3DV1/pieces/Frame_Modal");
            if (journalFrame != null) { left.sprite = journalFrame; left.type = Image.Type.Sliced; left.color = Color.white; }
            GuildKit.TitlePlate(left.transform, "Title", cur.Title, 16f, 16f, half - 32f, 76f, 30);
            Image well = GuildKit.Row(left.transform, "Body", 16f, 112f, half - 32f, h - 140f, false);
            GuildKit.Label(well.transform, "Text", string.IsNullOrEmpty(cur.Detail) ? "-" : cur.Detail, 16f, 12f, half - 64f, h - 164f, 24, TextAnchor.UpperLeft, GuildKit.Ivory);
            Image right = GuildKit.Panel(_content, "BookRight", rightX + half + 12f, 0f, half, h);
            if (journalFrame != null) { right.sprite = journalFrame; right.type = Image.Type.Sliced; right.color = Color.white; }
            GuildKit.TitlePlate(right.transform, "Title", EntryDate(cur), 16f, 16f, half - 32f, 76f, 30);
            Image well2 = GuildKit.Row(right.transform, "Body", 16f, 112f, half - 32f, h - 140f, false);
            string stamp = cur.Payload != null && cur.Payload.TryGetValue("serverUtcMs", out object v) && v is long ms && ms > 0
                ? DateTimeOffset.FromUnixTimeMilliseconds(ms).UtcDateTime.ToString("yyyy-MM-dd HH:mm") + " UTC" : string.Empty;
            string receipt = string.IsNullOrEmpty(cur.EntityKey) ? string.Empty : "Receipt " + cur.EntityKey;
            GuildKit.Label(well2.transform, "Text", (stamp + "\n" + receipt).Trim(), 16f, 12f, half - 64f, h - 164f, 24, TextAnchor.UpperLeft, GuildKit.Ivory);
            height = h + 12f;
            return true;
        }

        private static string EntryDate(Cc10Row r)
        {
            if (r.Payload != null && r.Payload.TryGetValue("serverUtcMs", out object v) && v is long ms && ms > 0)
                return DateTimeOffset.FromUnixTimeMilliseconds(ms).UtcDateTime.ToString("MMM dd");
            return string.Empty;
        }
    }
}
