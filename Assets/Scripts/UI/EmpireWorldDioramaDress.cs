using System.Collections.Generic;
using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// CR-472: the dressing of the Home diorama against the approved mock, from pieces that already exist (no new art): pine billboards from Resources/UI/Empire/Props3D instead of the orange leaf cards, stone paving between the buildings,
    /// torches with a flickering light at the buildings. Each piece has a null-safe fallback: a missing sprite places nothing.
    /// </summary>
    public sealed partial class EmpireWorldPilot
    {
        public const string PropsResource = "UI/Empire/Props3D/";
        private readonly Dictionary<string, Material> _pineMats = new Dictionary<string, Material>();
        private Mesh _pineQuad;
        private readonly List<Material> _swayDress = new List<Material>();      // materials whose _PilotTime follows the scene clock
        public int PineCount { get; private set; }

        private EmpireWeatherLayer _homeWeather;
        /// <summary>CR-475: the weather simulation of the 3D Home (null before the tags canvas exists); the same plain logic as the 2D Home, drawn on the tags canvas.</summary>
        public EmpireWeather HomeWeather => _homeWeather != null ? _homeWeather.Sim : null;

        /// <summary>CR-475: snow (the default), or rain for the configured chapters, over the 3D Home: the plain <see cref="EmpireWeather"/> on a 1920x1080 screen extent, drawn by the same <see cref="EmpireWeatherLayer"/> as the 2D Home, first under the tags. Dust motes drift anywhere; sparks are the torches' own embers.</summary>
        private void BuildHomeWeather(Transform canvas, MyriadOfDragons.Save.PlayerProfile profile)
        {
            if (!DeviceTiers.WeatherNow) return;      // CR-1605: no weather layer on Lite
            TextAsset json = Resources.Load<TextAsset>("Config/empire_ambient");
            EmpireAmbientData cfg = EmpireAmbientData.Parse(json != null ? json.text : null);
            var go = new GameObject("HomeWeather", typeof(RectTransform)); go.transform.SetParent(canvas, false); go.transform.SetAsFirstSibling();
            var rt = (RectTransform)go.transform; rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            int chapter = EmpireAmbientData.ChapterOfProgress(profile != null ? profile.unlockedStageIds : null);
            _homeWeather = new EmpireWeatherLayer(rt, new EmpireWeather(cfg, new List<Vector2>(), 7, cfg.PrecipFor(chapter), DeviceTiers.ParticleScaleNow), new Vector2(1920f, 1080f));
        }

        /// <summary>One pine as a camera-facing quad of the Props3D sprite: the PilotSway shader (soft sharpened edge, a little sway), added to <see cref="Trees"/> so it turns to the camera, casts a soft blob shadow and can carry a light shaft. False when the spot is taken or the sprite is missing.</summary>
        private bool PlaceBillboardPine(Transform root, string spriteName, float x, float z, float height, List<Vector3> centres)
        {
            foreach (Vector3 c in centres) { float dx = x - c.x, dz = z - c.y; if (dx * dx + dz * dz < c.z * c.z) return false; }
            if (Mathf.Abs(x) > PatchSize * 0.5f - 3f || Mathf.Abs(z) > PatchSize * 0.5f - 3f) { if (Mathf.Abs(x) > 95f || Mathf.Abs(z) > 95f) return false; }
            if (Cam != null) { Vector3 vp = Cam.WorldToViewportPoint(new Vector3(x, TerrainHeight(x, z), z)); if (vp.z > 0f && vp.y < 0.36f && vp.x > -0.1f && vp.x < 1.1f) return false; }      // nothing in the bottom third of the first view (the HUD band)
            Sprite sp = Resources.Load<Sprite>(PropsResource + spriteName);
            if (sp == null) return false;
            if (!_pineMats.TryGetValue(spriteName, out Material mat))
            {
                mat = MakeSwayTex(sp.texture, DioramaLook.PineTint, 1f, 0.02f, 0.5f);      // quad height is 1 in object space (the sway height); the edge is the sharpened alpha of CR-455
                _pineMats[spriteName] = mat; _swayDress.Add(mat);
            }
            if (_pineQuad == null) { _pineQuad = BillboardQuad(); _owned.Add(_pineQuad); }
            float width = height * sp.rect.width / sp.rect.height;
            var go = new GameObject("Pine_" + PineCount); go.transform.SetParent(root, false);
            go.transform.position = new Vector3(x, TerrainHeight(x, z) - 0.05f, z); go.transform.localScale = new Vector3(width, height, 1f);
            go.AddComponent<MeshFilter>().sharedMesh = _pineQuad; var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
            AddBlobShadow(root, new Bounds(go.transform.position + Vector3.up * 0.5f, new Vector3(width * 0.55f, 1f, width * 0.55f)));
            Trees.Add(go.transform); _treeYaw.Add(0f); _billboardCount++; PineCount++;
            centres.Add(new Vector3(x, z, width * 0.28f + 0.4f));
            return true;
        }
        private Mesh _flatTile;

        /// <summary>CR-472 (3): stone paving laid between the buildings (the 2D city has roads between them): the Props3D paving_straight sprite on flat quads along the line between each pair of buildings, outside the buildings, lifted a hand above the ground.
        /// The tiles are added to <paramref name="centres"/> so no tree or prop is placed on the path. A missing sprite lays nothing.</summary>
        private void BuildDioramaPaths(Vector3[] anchor, List<Vector3> centres)
        {
            Sprite tile = Resources.Load<Sprite>(PropsResource + "paving_straight");
            if (tile == null || anchor == null) return;
            Material mat = MakeSwayTex(tile.texture, DioramaLook.PavingTint, 1f, 0f, 0.5f);
            if (_flatTile == null)
            {
                _flatTile = new Mesh { name = "DioramaPavingTile" }; _owned.Add(_flatTile);
                _flatTile.vertices = new[] { new Vector3(-0.5f, 0f, -0.5f), new Vector3(0.5f, 0f, -0.5f), new Vector3(0.5f, 0f, 0.5f), new Vector3(-0.5f, 0f, 0.5f) };
                _flatTile.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
                _flatTile.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
                _flatTile.triangles = new[] { 0, 2, 1, 0, 3, 2 }; _flatTile.RecalculateBounds();
            }
            float length = DioramaLook.PavingWidth * tile.rect.height / tile.rect.width;      // the tile keeps its proportions
            var root = new GameObject("DioramaPaths").transform; root.SetParent(transform, false);
            int made = 0;
            foreach (int[] link in DioramaLook.PathLinks)
            {
                Vector3 a3 = anchor[link[0]], b3 = anchor[link[1]];
                if (a3 == Vector3.zero || b3 == Vector3.zero) continue;      // that building is not in the scene
                Vector2 a = new Vector2(a3.x, a3.y), b = new Vector2(b3.x, b3.y), dir = b - a; float total = dir.magnitude; if (total < 1f) continue; dir /= total;
                float startD = a3.z + DioramaLook.PavingGap, endD = total - b3.z - DioramaLook.PavingGap;      // (not "from": a contextual keyword)
                for (float d = startD; d <= endD && made < DioramaLook.PavingMaxTiles; d += DioramaLook.PavingStep)
                {
                    Vector2 p = a + dir * d;
                    bool blocked = false; foreach (Vector3 c in centres) { float dx = p.x - c.x, dz = p.y - c.y; if (dx * dx + dz * dz < c.z * c.z) { blocked = true; break; } }
                    if (blocked) continue;      // the lake, another building
                    var go = new GameObject("Paving_" + made); go.transform.SetParent(root, false);
                    go.transform.position = new Vector3(p.x, TerrainHeight(p.x, p.y) + DioramaLook.PavingLift, p.y);
                    go.transform.rotation = Quaternion.LookRotation(new Vector3(dir.x, 0f, dir.y), Vector3.up);
                    go.transform.localScale = new Vector3(DioramaLook.PavingWidth, 1f, length);
                    go.AddComponent<MeshFilter>().sharedMesh = _flatTile; var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = true;
                    made++;
                }
            }
            for (int i = 0; i < root.childCount; i++) { Vector3 q = root.GetChild(i).position; centres.Add(new Vector3(q.x, q.z, DioramaLook.PavingWidth * 0.8f)); }      // props keep off the path
            if (made > 1) StaticBatchGuard.TryCombine(root.gameObject, "diorama dress");      // CR-493
        }
        public int TorchCount { get; private set; }
        public int BannerCount { get; private set; }

        /// <summary>CR-472 (5): life at the buildings from existing sprites: Props3D torches (flame painted in) standing at the front corners with a flickering warm light, and Props3D banners that sway; both turn to the camera. Lights are capped by tier; a missing sprite places nothing.</summary>
        private void BuildDioramaTorches(Vector3[] anchor)
        {
            Sprite torch = Resources.Load<Sprite>(PropsResource + "torch"), banner = Resources.Load<Sprite>(PropsResource + "banner");
            if (anchor == null || (torch == null && banner == null)) return;
            if (_pineQuad == null) { _pineQuad = BillboardQuad(); _owned.Add(_pineQuad); }
            var root = new GameObject("DioramaLife").transform; root.SetParent(transform, false);
            Material torchMat = torch != null ? MakeSwayTex(torch.texture, Color.white, 1f, 0f, 0.5f) : null;
            Material bannerMat = null;
            if (banner != null) { bannerMat = MakeSwayTex(banner.texture, Color.white, 1f, 0.05f, 0.5f); if (bannerMat.HasProperty("_SwayMode")) bannerMat.SetFloat("_SwayMode", 1f); _swayDress.Add(bannerMat); }      // a banner hangs: the lower end swings
            DeviceTier tier = DeviceTiers.Current; int lightsLeft = DioramaLook.TorchLights(tier);
            PilotCameraMath.GroundAxes(out Vector2 right, out Vector2 fwd);
            for (int b = 0; b < anchor.Length; b++)
            {
                if (anchor[b] == Vector3.zero) continue;
                Vector2 c = new Vector2(anchor[b].x, anchor[b].y); float r = Mathf.Max(2f, anchor[b].z - 2f);
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector2 p = c - fwd * (r * DioramaLook.TorchFront) + right * (side * r * DioramaLook.TorchSide);
                    if (torch != null)
                    {
                        GameObject go = MakeBillboard(root, "Torch_" + TorchCount, torch, torchMat, p, DioramaLook.TorchHeight);
                        var bb = go.AddComponent<DioramaBillboard>(); bb.Cam = Cam; bb.Phase = TorchCount * 1.7f;
                        if (lightsLeft > 0)
                        {
                            lightsLeft--;
                            var lg = new GameObject("TorchLight"); lg.transform.SetParent(go.transform.parent, false); lg.transform.position = go.transform.position + Vector3.up * DioramaLook.TorchHeight * 0.88f;
                            Light l = lg.AddComponent<Light>(); l.type = LightType.Point; l.color = DioramaLook.FireColour; l.range = DioramaLook.TorchRange; l.intensity = DioramaLook.TorchIntensity; l.shadows = LightShadows.None;
                            bb.Fire = l; bb.FireBase = DioramaLook.TorchIntensity;
                        }
                        TorchCount++;
                    }
                    if (banner != null && side > 0 && !HomeMode)      // P2541: no billboard banners on the Home (one stood 3.4 units tall over the QUESTS icon at the left edge)
                    {
                        Vector2 q = c + fwd * (r * 0.4f) + right * (r * 0.95f);
                        GameObject go = MakeBillboard(root, "Banner_" + BannerCount, banner, bannerMat, q, DioramaLook.BannerHeight);
                        go.AddComponent<DioramaBillboard>().Cam = Cam; BannerCount++;
                    }
                }
            }
        }

        private GameObject MakeBillboard(Transform root, string name, Sprite sp, Material mat, Vector2 xz, float height)
        {
            var go = new GameObject(name); go.transform.SetParent(root, false);
            go.transform.position = new Vector3(xz.x, TerrainHeight(xz.x, xz.y), xz.y);
            go.transform.localScale = new Vector3(height * sp.rect.width / sp.rect.height, height, 1f);
            go.AddComponent<MeshFilter>().sharedMesh = _pineQuad; var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
            return go;
        }
    }

    /// <summary>CR-472: turns a quad to the camera (yaw only) and, for a torch, flickers its light. Reduced Motion holds the light steady.</summary>
    public sealed class DioramaBillboard : MonoBehaviour
    {
        public Camera Cam; public Light Fire; public float FireBase = 1f, Phase;

        private void LateUpdate()
        {
            if (Cam != null) { Vector3 away = transform.position - Cam.transform.position; away.y = 0f; if (away.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(away); }
            if (Fire != null) Fire.intensity = FireBase * (MotionPolicy.ReduceMotion ? 1f : DioramaLook.Flicker(Time.time, Phase));
        }
    }
}
