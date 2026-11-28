using System.Collections.Generic;
using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// CR-396: the LIT-SPRITE test. The three painted buildings (Resources/UI/Empire/BuildingsV2/{Castle,Barracks,Gate}) stand in the pilot as camera-facing quads lit in real time by
    /// MyriadOfDragons/PilotLitSprite: a normal map built in code from the picture's luminance (Sobel, slightly blurred, alpha kept as the cutout) so the sun and the torch lights move over the stones,
    /// plus a soft ground shadow projected from the silhouette along the sun. The CR-392 life layer runs on these quads with their own anchors (ids Castle_Lit, Barracks_Lit, Gate_Lit).
    /// </summary>
    public sealed partial class EmpireWorldPilot
    {
        /// <summary>When true the pilot draws the painted sprites on lit quads instead of the GLB models.</summary>
        public static bool LitSprites;
        public const int NormalMapMaxSide = 768;
        public static readonly string[] LitArt = { "UI/Empire/BuildingsV2/Castle", "UI/Empire/BuildingsV2/Barracks", "UI/Empire/BuildingsV2/Gate" };
        public static readonly float[] LitHeights = { 11f, 8f, 9f };
        /// <summary>Strength of the normal map (0 = the flat painted look); applied to every lit material each frame.</summary>
        public float LitNormalScale = 1.5f;
        private static readonly int IdNormalScale = Shader.PropertyToID("_NormalScale"), IdBase = Shader.PropertyToID("_Base");
        private readonly Vector3[] _shC = new Vector3[4], _shV = new Vector3[4];
        public readonly List<Transform> LitQuads = new List<Transform>();
        public Texture2D LitNormalMap(int index) => index >= 0 && index < _litNormals.Count ? _litNormals[index] : null;
        private readonly List<Texture2D> _litNormals = new List<Texture2D>();
        private readonly List<Material> _litMaterials = new List<Material>();
        private sealed class LitShadow { public Mesh Mesh; public Vector3 Base; public float W, H; public Quaternion Rot; }
        private readonly List<LitShadow> _litShadows = new List<LitShadow>();

        private float LifeYaw => LitSprites ? PilotCameraMath.YawDegrees : BuildingYawDegrees;
        private string AnchorId(int index) => BuildingNames[index] + (LitSprites ? "_Lit" : "");

        /// <summary>Read a (possibly non-readable) texture's pixels by blitting it into a temporary render texture, scaled so the longest side is at most <paramref name="maxSide"/>.</summary>
        private static Color32[] ReadPixels(Texture src, int maxSide, out int w, out int h)
        {
            float k = Mathf.Min(1f, maxSide / (float)Mathf.Max(src.width, src.height));
            w = Mathf.Max(8, Mathf.RoundToInt(src.width * k)); h = Mathf.Max(8, Mathf.RoundToInt(src.height * k));
            RenderTexture rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear), prev = RenderTexture.active;
            Graphics.Blit(src, rt); RenderTexture.active = rt;
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false, true); t.ReadPixels(new Rect(0, 0, w, h), 0, 0); t.Apply();
            RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
            Color32[] px = t.GetPixels32(); if (Application.isPlaying) Destroy(t); else DestroyImmediate(t);
            return px;
        }

        /// <summary>Pure: a tangent-space normal map (rgb = xyz * 0.5 + 0.5, alpha = the picture's alpha) from a luminance height field: one box blur, then a Sobel gradient scaled by <paramref name="strength"/>. No Unity objects, so EditMode can test the relationships.</summary>
        public static Color32[] NormalsFromLuminance(Color32[] src, int w, int h, float strength)
        {
            var lum = new float[w * h];
            for (int i = 0; i < lum.Length; i++) lum[i] = (0.299f * src[i].r + 0.587f * src[i].g + 0.114f * src[i].b) / 255f * (src[i].a / 255f);
            var blur = new float[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float s = 0f; int n = 0;
                    for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++) { int xx = Mathf.Clamp(x + dx, 0, w - 1), yy = Mathf.Clamp(y + dy, 0, h - 1); s += lum[yy * w + xx]; n++; }
                    blur[y * w + x] = s / n;
                }
            var o = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int x0 = Mathf.Max(0, x - 1), x1 = Mathf.Min(w - 1, x + 1), y0 = Mathf.Max(0, y - 1), y1 = Mathf.Min(h - 1, y + 1);
                    float gx = (blur[y0 * w + x1] + 2f * blur[y * w + x1] + blur[y1 * w + x1]) - (blur[y0 * w + x0] + 2f * blur[y * w + x0] + blur[y1 * w + x0]);
                    float gy = (blur[y1 * w + x0] + 2f * blur[y1 * w + x] + blur[y1 * w + x1]) - (blur[y0 * w + x0] + 2f * blur[y0 * w + x] + blur[y0 * w + x1]);
                    // brighter = higher: the surface tilts away from the bright side; image rows run upward in texture space
                    var n = new Vector3(-gx * strength, -gy * strength, 1f).normalized;
                    o[y * w + x] = new Color32((byte)Mathf.RoundToInt((n.x * 0.5f + 0.5f) * 255f), (byte)Mathf.RoundToInt((n.y * 0.5f + 0.5f) * 255f), (byte)Mathf.RoundToInt((n.z * 0.5f + 0.5f) * 255f), src[y * w + x].a);
                }
            return o;
        }

        private static Mesh LitQuadMesh(float w, float h)
        {
            var m = new Mesh { name = "PilotLitQuad" };
            m.vertices = new[] { new Vector3(-w * 0.5f, 0f, 0f), new Vector3(w * 0.5f, 0f, 0f), new Vector3(w * 0.5f, h, 0f), new Vector3(-w * 0.5f, h, 0f) };
            m.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
            m.normals = new[] { -Vector3.forward, -Vector3.forward, -Vector3.forward, -Vector3.forward };
            m.tangents = new[] { new Vector4(1f, 0f, 0f, -1f), new Vector4(1f, 0f, 0f, -1f), new Vector4(1f, 0f, 0f, -1f), new Vector4(1f, 0f, 0f, -1f) };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 }; m.RecalculateBounds(); return m;
        }

        /// <summary>Place the three painted buildings as lit quads. Returns false (and builds nothing) when the lit shader or the art is missing.</summary>
        private bool BuildLitSprites(Transform root)
        {
            Shader sh = Shader.Find("MyriadOfDragons/PilotLitSprite"); if (sh == null || !sh.isSupported) return false;
            var textures = new Texture2D[3];
            for (int k = 0; k < 3; k++) { textures[k] = Resources.Load<Texture2D>(LitArt[k]); if (textures[k] == null) return false; }
            Shader shadowSh = Shader.Find("Sprites/Default") ?? Shader.Find("Standard");
            for (int k = 0; k < 3; k++)
            {
                Texture2D tex = textures[k];
                Color32[] px = ReadPixels(tex, NormalMapMaxSide, out int w, out int h);
                var nm = new Texture2D(w, h, TextureFormat.RGBA32, false, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "PilotNormal_" + BuildingNames[k] };
                nm.SetPixels32(NormalsFromLuminance(px, w, h, 3.0f)); nm.Apply(); _owned.Add(nm); _litNormals.Add(nm);
                var mat = new Material(sh) { mainTexture = tex }; mat.SetTexture("_NormalTex", nm); _owned.Add(mat); _litMaterials.Add(mat);
                float hh = LitHeights[k], ww = hh * tex.width / tex.height;
                Mesh quad = LitQuadMesh(ww, hh); _owned.Add(quad);
                Vector3 p = BuildingPos[k]; float y = TerrainHeight(p.x, p.z);
                var go = new GameObject("Lit_" + BuildingNames[k]); go.transform.SetParent(root, false);
                go.transform.rotation = Quaternion.Euler(0f, PilotCameraMath.YawDegrees, 0f); go.transform.position = new Vector3(p.x, y, p.z);
                go.AddComponent<MeshFilter>().sharedMesh = quad; var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
                Buildings.Add(go.transform); LitQuads.Add(go.transform);
                var b = new Bounds(new Vector3(p.x, y + hh * 0.5f, p.z), new Vector3(ww, hh, 0.2f));
                _models.Add(new ModelInfo { Root = go.transform, Renderers = new[] { mr }, Bounds = b, CutWorldY = y + hh * 10f, Index = k });

                // the projected ground shadow: a mesh rebuilt from the sun direction every frame
                var shMesh = new Mesh { name = "PilotLitShadow" }; _owned.Add(shMesh);
                shMesh.vertices = new Vector3[4]; shMesh.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) }; shMesh.triangles = new[] { 0, 2, 1, 0, 3, 2, 0, 1, 2, 0, 2, 3 };
                var smat = new Material(shadowSh) { mainTexture = tex, color = new Color(0f, 0f, 0f, 0.32f) }; _owned.Add(smat);
                var sg = new GameObject("LitShadow_" + BuildingNames[k]); sg.transform.SetParent(root, false);
                sg.AddComponent<MeshFilter>().sharedMesh = shMesh; var sr = sg.AddComponent<MeshRenderer>(); sr.sharedMaterial = smat; sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; sr.receiveShadows = false;
                _litShadows.Add(new LitShadow { Mesh = shMesh, Base = go.transform.position, W = ww, H = hh, Rot = go.transform.rotation });
                if (k == 1)
                {
                    var anchor = new GameObject("ChimneyAnchor"); anchor.transform.SetParent(go.transform, false);
                    anchor.transform.localPosition = new Vector3(-1.6f, hh * 0.74f, -0.2f); _chimney = anchor.transform;
                }
            }
            return true;
        }

        /// <summary>Per-frame lit state: the normal strength, the painted base light (dims toward dusk) and the sun-projected shadows.</summary>
        private void ApplyLit(float dusk)
        {
            if (!(LitSprites || HomeMode) || _litMaterials.Count == 0) return;
            for (int mi = 0; mi < _litMaterials.Count; mi++)
            {
                Material m = _litMaterials[mi]; if (m == null) continue;
                m.SetFloat(IdNormalScale, LitNormalScale); m.SetFloat(IdBase, Mathf.Lerp(0.5f, 0.3f, dusk));      // CR-409: cached ids, indexed loop
            }
            if (Sun == null) return;
            Vector3 L = Sun.transform.forward; if (L.y > -0.2f) { L.y = -0.2f; L = L.normalized; }
            for (int si = 0; si < _litShadows.Count; si++)
            {
                LitShadow s = _litShadows[si];
                if (s.Mesh == null) continue;
                Vector3 right = s.Rot * Vector3.right * s.W * 0.5f, top = Vector3.up * s.H;
                _shC[0] = s.Base - right; _shC[1] = s.Base + right; _shC[2] = s.Base + right + top; _shC[3] = s.Base - right + top;      // CR-409: two reused arrays, nothing allocated per frame
                for (int i = 0; i < 4; i++)
                {
                    float r = (s.Base.y - _shC[i].y) / L.y;      // along the sun ray down to the ground plane
                    Vector3 q = _shC[i] + L * r; q.y = s.Base.y + 0.05f; _shV[i] = q;
                }
                s.Mesh.SetVertices(_shV); s.Mesh.RecalculateBounds();
            }
        }
    }
}
