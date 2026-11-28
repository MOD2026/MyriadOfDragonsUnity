using System.Collections.Generic;
using MyriadOfDragons.Empire;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// CR-487: the 2D Home's walker simulation (<see cref="EmpireWalkerSim"/>: plain logic, roads from <see cref="EmpireBaseLayout.BuildPaths"/> that never cross a building footprint, work stops at the doors) drives camera-facing billboards on the 3D Home ground.
    /// Positions are scene px converted with <see cref="EmpireWorld3DMapping.ScenePxToWorld"/>; the sprites are the 2D scene's own sheets (Resources/UI/Empire/Living) cut into frames by the texture offset; each walker has a soft shadow blob.
    /// Counts and speed come from empire_ambient.json "npc"; Low tier has none; Reduced Motion: they stand still on frame 0.
    /// </summary>
    public sealed partial class EmpireWorldPilot
    {
        private sealed class HomeWalker { public Transform T, Shadow; public Mesh Quad; public Material Mat; public string Sheet; public int Cols = 8, Rows = 1; public float Fps = 12f, Feet; }

        private EmpireWalkerSim _homeSim;
        private readonly List<HomeWalker> _homeWalkers = new List<HomeWalker>();
        private readonly Dictionary<string, Texture2D> _walkerSheets = new Dictionary<string, Texture2D>();
        private readonly Dictionary<string, Vector2Int> _walkerCells = new Dictionary<string, Vector2Int>();
        private float _walkerWorldHeight = HomeWalkerRules.DefaultWorldHeight;
        private GameObject _encounterMarker;
        private EmpireEncounterState _encounterState;
        private float _encounterPulse;
        private GameObject _encounterPanel;
        private bool _encounterClaiming;
        public int HomeWalkerCount => _homeWalkers.Count;
        public EmpireWalkerSim HomeSim => _homeSim;

        private static readonly Dictionary<WalkerKind, string> WalkSheetNames = new Dictionary<WalkerKind, string>
        {
            { WalkerKind.Villager, "UX108_Villager_Walk_8x4_64px" }, { WalkerKind.Worker, "NPC_Worker_Walk_96x96" }, { WalkerKind.Soldier, "UX108_Soldier_Walk_8x4_64px" },
            { WalkerKind.Merchant, "UX108_Merchant_Walk_8x4_64px" }, { WalkerKind.Cart, "UX108_CartHorse_Walk_8x4_96x64" },
        };

        private static string WorkSheetNameFor(string anim)
        {
            switch (anim)
            {
                case "Worker_CarryingCrate": return "NPC_Worker_CarryingCrate_96x96";
                case "Soldier_Drilling": return "NPC_Soldier_Drilling_96x96";
                case "Scholar_Reading": return "NPC_Scholar_Reading_96x96";
                default: return "NPC_Worker_Hammering_96x96";
            }
        }

        /// <summary>Builds the simulation and the billboards for the placed buildings (kind to top-left cell).</summary>
        private void BuildHomeWalkers(Transform root, EmpireGrid g, IDictionary<string, Vector2Int> layout)
        {
            TextAsset ambientJson = Resources.Load<TextAsset>("Config/empire_ambient");
            EmpireAmbientData cfg = EmpireAmbientData.Parse(ambientJson != null ? ambientJson.text : null);
            DeviceTier tier = DeviceTiers.Current;
            int configuredCount = HomeWalkerRules.CountFor(cfg, tier);
            int count = tier == DeviceTier.Low ? Mathf.Max(4, configuredCount) : configuredCount;
            _walkerWorldHeight = Mathf.Max(1.8f, cfg.NpcWorldHeight > 0f ? cfg.NpcWorldHeight : HomeWalkerRules.DefaultWorldHeight);      // FR-377: target about 72 screen px
            var loadedSheets = new List<string>();
            foreach (string sheetName in WalkSheetNames.Values)
            {
                if (loadedSheets.Contains(sheetName)) continue;
                string resourcePath = sheetName.StartsWith("UX108_") ? "UI/Empire/Npc/" + sheetName : "UI/Empire/Living/" + sheetName;
                if (Resources.Load<Texture2D>(resourcePath) != null) loadedSheets.Add(sheetName);
            }
            if (layout == null || layout.Count == 0)
            {
                Debug.Log("[FR-371] walkers tier=" + tier + " count=0 roads=no sheetsLoaded=" + string.Join(",", loadedSheets.ToArray()) + " worldHeight=" + _walkerWorldHeight);
                return;
            }
            EmpireWalkerSim.SpeedScale = Mathf.Clamp(cfg.NpcSpeedScale, 0.25f, 3f);

            TextAsset mapJson = Resources.Load<TextAsset>("Config/empire_base_map");
            EmpireBaseMap map = EmpireBaseMap.Parse(mapJson != null ? mapJson.text : null);
            map.ApplyFootprints(g);
            map.Register3D(path => { Texture2D tex = Resources.Load<Texture2D>(path); return tex != null ? new Vector2(tex.width, tex.height) : (Vector2?)null; });
            LivingPaths paths = EmpireBaseLayout.BuildPaths(map, g, layout);
            if (paths.Roads.Count == 0)
            {
                Debug.Log("[FR-371] walkers tier=" + tier + " count=0 roads=no sheetsLoaded=" + string.Join(",", loadedSheets.ToArray()) + " worldHeight=" + _walkerWorldHeight);
                return;
            }
            _homeSim = new EmpireWalkerSim(paths, 4711);
            _homeSim.Spawn(count, paths);
            Debug.Log("[FR-371] walkers tier=" + tier + " count=" + _homeSim.Walkers.Length + " roads=yes sheetsLoaded=" + string.Join(",", loadedSheets.ToArray()) + " worldHeight=" + _walkerWorldHeight);

            Texture2D dot = SoftDot(32); _owned.Add(dot);
            var shadowMat = new Material(Shader.Find("Sprites/Default") ?? Shader.Find("Standard")) { mainTexture = dot, color = new Color(0f, 0f, 0f, 0.4f) }; _owned.Add(shadowMat);
            Mesh flat = new Mesh { name = "WalkerShadow" }; _owned.Add(flat);
            flat.vertices = new[] { new Vector3(-0.5f, 0f, -0.5f), new Vector3(0.5f, 0f, -0.5f), new Vector3(0.5f, 0f, 0.5f), new Vector3(-0.5f, 0f, 0.5f) };
            flat.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) }; flat.triangles = new[] { 0, 2, 1, 0, 3, 2 }; flat.RecalculateBounds();
            Shader figShader = Shader.Find("Sprites/Default") ?? Shader.Find("Unlit/Transparent Cutout");

            var holder = new GameObject("HomeWalkers"); holder.transform.SetParent(root, false);
            for (int i = 0; i < _homeSim.Walkers.Length; i++)
            {
                var go = new GameObject("HomeWalker_" + i); go.transform.SetParent(holder.transform, false);
                Mesh quad = BillboardQuad(); _owned.Add(quad); go.layer = root.gameObject.layer; go.AddComponent<MeshFilter>().sharedMesh = quad; var mr = go.AddComponent<MeshRenderer>();
                var m = new Material(figShader); _owned.Add(m); if (m.HasProperty("_Cutoff")) m.SetFloat("_Cutoff", 0.1f); if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white);
                mr.sharedMaterial = m; mr.sortingOrder = 30; mr.allowOcclusionWhenDynamic = false; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
                var sh = new GameObject("Shadow_" + i); sh.transform.SetParent(holder.transform, false);
                sh.AddComponent<MeshFilter>().sharedMesh = flat; var sr = sh.AddComponent<MeshRenderer>(); sr.sharedMaterial = shadowMat; sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; sr.receiveShadows = false;
                sh.transform.localScale = new Vector3(_walkerWorldHeight * 0.55f, 1f, _walkerWorldHeight * 0.25f);
                _homeWalkers.Add(new HomeWalker { T = go.transform, Shadow = sh.transform, Quad = quad, Mat = m });
            }
            TickHomeWalkers(0f);
            BuildEncounterMarker();
        }

        private void BuildEncounterMarker()
        {
            EmpireEncounterConfig config = EmpireEncounterConfig.Load();
            EmpireEncounterState state = EmpireEncounterStore.Load() ?? new EmpireEncounterState { utcDayKey = System.DateTime.UtcNow.ToString("yyyy-MM-dd") };
            EmpireEncounterResult result = EmpireEncounterRules.Evaluate(System.DateTime.UtcNow, state, config);
            if (result.Decision == EmpireEncounterDecision.Recover || result.Decision == EmpireEncounterDecision.Expire || result.State == null || _homeWalkers.Count == 0) return;
            _encounterState = result.State;
            HomeWalker walker = _homeWalkers[0];
            if (walker.T == null) return;
            _encounterMarker = new GameObject("EmpireEncounterMarker", typeof(TextMesh), typeof(BoxCollider));
            _encounterMarker.transform.SetParent(walker.T, false);
            _encounterMarker.transform.localPosition = Vector3.up * (_walkerWorldHeight * 0.8f);
            _encounterMarker.transform.localScale = Vector3.one * 0.012f;
            TextMesh text = _encounterMarker.GetComponent<TextMesh>(); text.text = "!"; text.anchor = TextAnchor.MiddleCenter; text.alignment = TextAlignment.Center; text.fontSize = 96; text.characterSize = 1f; text.color = new Color(1f, 0.82f, 0.18f, 1f);
            BoxCollider hit = _encounterMarker.GetComponent<BoxCollider>(); hit.size = new Vector3(8f, 8f, 1f); hit.isTrigger = true;
            _encounterMarker.AddComponent<EncounterTapRelay>().Owner = this;
            Debug.Log("[EMPIRE_ENCOUNTER] marker npc=" + result.Npc + " tier=" + result.Tier + " walker=0 tapPx=96");
        }

        private void OpenEncounterPanel()
        {
            if (_encounterPanel != null || Hud == null || _encounterState == null || _encounterState.active == null) return;
            _encounterPanel = new GameObject("EmpireEncounterDetail", typeof(RectTransform), typeof(Image));
            _encounterPanel.transform.SetParent(Hud.transform, false);
            RectTransform panel = (RectTransform)_encounterPanel.transform; panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.5f); panel.pivot = new Vector2(0.5f, 0.5f); panel.sizeDelta = new Vector2(620f, 260f); panel.anchoredPosition = Vector2.zero;
            Image bg = _encounterPanel.GetComponent<Image>(); bg.color = new Color(0.05f, 0.07f, 0.12f, 0.98f); bg.raycastTarget = true;
            Text line = EncounterText(_encounterPanel.transform, "Line", EncounterLine(_encounterState.active.npcType), 26, new Vector2(0f, 48f), new Vector2(560f, 88f));
            line.alignment = TextAnchor.MiddleCenter;
            Button accept = EncounterButton(_encounterPanel.transform, "ACCEPT", new Vector2(-90f, -76f), ClaimEncounter);
            EncounterButton(_encounterPanel.transform, "CLOSE", new Vector2(90f, -76f), CloseEncounterPanel);
        }

        private static string EncounterLine(string npc)
        {
            switch (npc)
            {
                case "Wayfarer": return "A Wayfarer offers a small gift for the road.";
                case "Quartermaster": return "The Quartermaster has materials ready for your builders.";
                case "Scout": return "A Scout returns with a little stamina to spare.";
                default: return "TODO_ST: Encounter line missing.";
            }
        }

        private static Text EncounterText(Transform parent, string name, string value, int size, Vector2 pos, Vector2 dimensions)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Text)); go.transform.SetParent(parent, false); RectTransform rt = (RectTransform)go.transform; rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); rt.pivot = new Vector2(0.5f, 0.5f); rt.sizeDelta = dimensions; rt.anchoredPosition = pos; Text text = go.GetComponent<Text>(); text.font = MyriadOfDragons.UI.BodyFont.Regular(); text.fontSize = size; text.color = Color.white; text.text = value; text.alignment = TextAnchor.MiddleCenter; text.raycastTarget = false; return text;
        }

        private static Button EncounterButton(Transform parent, string label, Vector2 pos, UnityEngine.Events.UnityAction action)
        {
            GameObject go = new GameObject(label, typeof(RectTransform), typeof(Image), typeof(Button)); go.transform.SetParent(parent, false); RectTransform rt = (RectTransform)go.transform; rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); rt.pivot = new Vector2(0.5f, 0.5f); rt.sizeDelta = new Vector2(150f, 96f); rt.anchoredPosition = pos; Image image = go.GetComponent<Image>(); image.color = new Color(0.35f, 0.18f, 0.08f, 1f); Button button = go.GetComponent<Button>(); button.onClick.AddListener(action); EncounterText(go.transform, "Label", label, 20, Vector2.zero, new Vector2(150f, 96f)); return button;
        }

        private void CloseEncounterPanel()
        {
            if (_encounterPanel != null) Destroy(_encounterPanel);
            _encounterPanel = null;
        }

        private void ClaimEncounter()
        {
            if (_encounterClaiming || _encounterState == null || _encounterState.active == null) return;
            _encounterClaiming = true;
            EmpireEncounterConfig config = EmpireEncounterConfig.Load();
            MyriadOfDragons.Save.PlayerProfile profile = MyriadOfDragons.Data.SaveManager.SaveData;
            int goldBefore = profile != null ? profile.gold : 0, materialsBefore = profile != null ? profile.constructionMaterials : 0, staminaBefore = profile != null ? profile.stamina : 0;
            EmpireEncounterRewardResult grant = EmpireEncounterReward.Grant(profile, _encounterState, System.DateTime.UtcNow, config);
            if (grant.Applied)
            {
                if (profile != null) MyriadOfDragons.Save.SaveSystem.Save(profile);
                if (EmpireEncounterStore.Save(_encounterState))
                {
                    if (_encounterMarker != null) _encounterMarker.SetActive(false);
                    EncounterText(Hud.transform, "EncounterRewardToast", "+" + (grant.Npc == EmpireEncounterNpc.Wayfarer ? grant.Gold + " Gold" : grant.Npc == EmpireEncounterNpc.Quartermaster ? grant.Materials + " Materials" : grant.Stamina + " Stamina"), 24, new Vector2(0f, -260f), new Vector2(520f, 80f));
                    CloseEncounterPanel();
                }
                else if (profile != null)
                {
                    profile.gold = goldBefore; profile.constructionMaterials = materialsBefore; profile.stamina = staminaBefore; MyriadOfDragons.Save.SaveSystem.Save(profile);
                }
            }
            _encounterClaiming = false;
        }

        private bool TryTapEncounter(Vector2 screenPos)
        {
            if (_encounterMarker == null || !_encounterMarker.activeSelf || Cam == null) return false;
            Ray ray = Cam.ScreenPointToRay(new Vector3(screenPos.x, screenPos.y, 0f));
            if (Physics.Raycast(ray, out RaycastHit hit, 500f, ~0, QueryTriggerInteraction.Collide) && hit.collider != null && hit.collider.transform.IsChildOf(_encounterMarker.transform)) { OpenEncounterPanel(); return true; }
            return false;
        }

        private sealed class EncounterTapRelay : MonoBehaviour
        {
            public EmpireWorldPilot Owner;
            private void OnMouseDown() { if (Owner != null) Owner.OpenEncounterPanel(); }
        }

        private Texture2D WalkerSheet(string name, out Vector2Int cell)
        {
            if (!_walkerCells.TryGetValue(name, out cell))
            {
                cell = name == "UX108_CartHorse_Walk_8x4_96x64" ? new Vector2Int(96, 64) : (name.StartsWith("UX108_") ? new Vector2Int(64, 64) : (name.EndsWith("128x96") ? new Vector2Int(128, 96) : new Vector2Int(96, 96)));
                _walkerCells[name] = cell;
            }
            if (_walkerSheets.TryGetValue(name, out Texture2D tex)) return tex;
            tex = Resources.Load<Texture2D>((name.StartsWith("UX108_") ? "UI/Empire/Npc/" : "UI/Empire/Living/") + name); _walkerSheets[name] = tex;
            if (tex != null) { tex.filterMode = FilterMode.Bilinear; tex.wrapMode = TextureWrapMode.Clamp; }
            if (tex != null && tex.width / cell.x * (tex.height / cell.y) < 32) Debug.LogWarning("[FR-368] walker sheet " + name + " imported with " + (tex.width / cell.x * (tex.height / cell.y)) + " frames; walker skipped");
            return tex;
        }

        /// <summary>One frame of the walkers: advance the simulation (not under Reduced Motion), then place, face, bob and frame every billboard.</summary>
        private void TickHomeWalkers(float dt)
        {
            if (_homeSim == null) return;
            bool rm = MotionPolicy.ReduceMotion;
            if (!rm && dt > 0f) _homeSim.Update(dt);
            int visible = 0;
            for (int i = 0; i < _homeSim.Walkers.Length && i < _homeWalkers.Count; i++)
            {
                Walker w = _homeSim.Walkers[i]; HomeWalker h = _homeWalkers[i];
                if (h.T == null) continue;
                string sheet = w.Working ? WorkSheetNameFor(w.WorkAnim) : (WalkSheetNames.TryGetValue(w.Kind, out string s) ? s : WalkSheetNames[WalkerKind.Villager]);
                Texture2D tex = WalkerSheet(sheet, out Vector2Int cell);
                if (tex == null) { h.T.gameObject.SetActive(false); h.Shadow.gameObject.SetActive(false); continue; }
                if (h.Sheet != sheet)
                {
                    h.Sheet = sheet; h.Cols = Mathf.Max(1, tex.width / cell.x); h.Rows = Mathf.Max(1, tex.height / cell.y);
                    h.Fps = sheet.StartsWith("UX108_") ? 8f : 12f;
                    h.Mat.mainTexture = tex; h.Mat.mainTextureScale = new Vector2(1f / h.Cols, 1f / h.Rows);
                }
                h.T.gameObject.SetActive(true); h.Shadow.gameObject.SetActive(true);
                Vector3 feet = HomeWalkerRules.ToWorld(w.Pos);
                bool walking = !w.Working && !w.Stationary;
                float bob = HomeWalkerRules.BobMetres(w.AnimTime, h.Fps, walking, rm, _walkerWorldHeight);
                float height = HomeWalkerRules.QuadHeight(_walkerWorldHeight), width = height * cell.x / cell.y;
                h.T.position = feet + Vector3.up * (bob + height * 0.5f + 0.08f); h.Shadow.position = feet + Vector3.up * 0.01f;
                int row = HomeWalkerRules.RowFor(w.Heading, h.Rows, out bool flip);
                h.T.localScale = new Vector3(width, height, 1f);
                if (Cam != null) { Vector3 away = h.T.position - Cam.transform.position; away.y = 0f; if (away.sqrMagnitude > 0.0001f) h.T.rotation = Quaternion.LookRotation(away); }
                int frame = HomeWalkerRules.FrameOf(w.AnimTime, h.Fps, h.Cols, rm);
                SetWalkerFrame(h.Quad, frame, row, h.Cols, h.Rows, flip);
                h.Mat.mainTextureScale = Vector2.one; h.Mat.mainTextureOffset = Vector2.zero;
                if (Cam != null) { Vector3 onscreen = Cam.WorldToScreenPoint(h.T.position); if (onscreen.z > 0f && onscreen.x >= 0f && onscreen.x <= Screen.width && onscreen.y >= 0f && onscreen.y <= Screen.height) visible++; }
                if (dt == 0f) LogWalkerVisibility(i, h, feet, height, new Rect((flip ? frame + 1 : frame) / (float)h.Cols, (h.Rows - 1 - row) / (float)h.Rows, 1f / h.Cols, 1f / h.Rows), tex, cell);
            }
            if (_encounterMarker != null && _encounterMarker.activeSelf)
            {
                _encounterPulse += dt;
                float pulse = 1f + 0.12f * Mathf.Sin(_encounterPulse * 5.5f);
                _encounterMarker.transform.localScale = Vector3.one * (0.012f * pulse);
                if (Cam != null) { Vector3 away = _encounterMarker.transform.position - Cam.transform.position; away.y = 0f; if (away.sqrMagnitude > 0.0001f) _encounterMarker.transform.rotation = Quaternion.LookRotation(away); }
            }
            if (dt == 0f) Debug.Log("[FR-374] walkers onScreen=" + visible + " total=" + _homeWalkers.Count);
        }

        private void LogWalkerVisibility(int index, HomeWalker walker, Vector3 feet, float height, Rect frameRect, Texture2D texture, Vector2Int cell)
        {
            Vector3 screen = Cam != null ? Cam.WorldToScreenPoint(walker.T.position) : Vector3.zero;
            Vector3 top = Cam != null ? Cam.WorldToScreenPoint(walker.T.position + Vector3.up * height * 0.5f) : Vector3.zero;
            Vector3 bottom = Cam != null ? Cam.WorldToScreenPoint(walker.T.position - Vector3.up * height * 0.5f) : Vector3.zero;
            float pixelHeight = Mathf.Abs(top.y - bottom.y);
            bool behindTerrain = walker.T.position.y - height * 0.5f < feet.y;
            Debug.Log("[FR-376] walker " + index + " world=" + walker.T.position + " screen=" + screen + " pixelHeight=" + pixelHeight + " sprite=" + walker.Sheet + " enabled=" + walker.T.gameObject.activeSelf + " layer=" + walker.T.gameObject.layer + " sortingOrder=30 behindBuilding=no behindTerrain=" + behindTerrain);
            Debug.Log("[FR-378] walker " + index + " frameRect=" + frameRect + " spriteSize=" + texture.width + "x" + texture.height + " cell=" + cell.x + "x" + cell.y + " filter=" + texture.filterMode + " renderers=" + walker.T.GetComponentsInChildren<Renderer>(true).Length + " children=" + walker.T.childCount + " shader=" + walker.Mat.shader.name);
        }

        private static void SetWalkerFrame(Mesh quad, int frame, int row, int cols, int rows, bool flip)
        {
            float u0 = (flip ? frame + 1 : frame) / (float)cols, u1 = (flip ? frame : frame + 1) / (float)cols;
            float v0 = (rows - 1 - row) / (float)rows, v1 = v0 + 1f / rows;
            quad.uv = new[] { new Vector2(u0, v0), new Vector2(u1, v0), new Vector2(u1, v1), new Vector2(u0, v1) };
        }
    }
}
