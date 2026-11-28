using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// CR-1617 (P1617): a few birds crossing the Home. The existing 8-frame strip <c>UI/Empire/Ambient/Birds_Crossing_loop_8</c> (2048 x 256, 256 px cells) on a camera-facing quad, drifting across the land at height, then resting a while before the next crossing.
    /// One cheap quad per bird (no light, no shadow, no particles); the count comes from the tier data (Lite 0, Mid 1, High 3); none under Reduced Motion. The flight is plain math (<see cref="PositionAt"/>) so it can be tested.
    /// </summary>
    public sealed class HomeBirdFlyer : MonoBehaviour
    {
        public const string SheetResource = "UI/Empire/Ambient/Birds_Crossing_loop_8";
        public const int Frames = 8;
        public const float Fps = 9f, FlightSeconds = 16f, RestSeconds = 14f, SpanMetres = 60f, Height = 13f, Size = 2.6f;

        public Camera Cam; public Vector3 Centre; public Vector2 Right, Forward; public float Phase, LaneOffset;
        private Material _mat; private float _t;

        public static Vector3 PositionAt(float t, float phase, Vector3 centre, Vector2 right, Vector2 forward, float laneOffset, out bool flying)
        {
            float cycle = FlightSeconds + RestSeconds, u = Mathf.Repeat(t + phase, cycle);
            flying = u < FlightSeconds;
            float k = flying ? u / FlightSeconds : 1f;
            float x = Mathf.Lerp(-SpanMetres * 0.5f, SpanMetres * 0.5f, k);
            float bob = Mathf.Sin(u * 1.3f) * 0.5f;
            Vector2 g = new Vector2(centre.x, centre.z) + right * x + forward * laneOffset;
            return new Vector3(g.x, Height + bob + laneOffset * 0.15f, g.y);
        }

        public static GameObject Build(Transform parent, Camera cam, Vector3 centre, Vector2 right, Vector2 forward, int index, Material shared, Mesh quad)
        {
            var go = new GameObject("HomeBird_" + index); go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = quad;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = shared; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
            go.transform.localScale = new Vector3(Size, Size, 1f);
            var b = go.AddComponent<HomeBirdFlyer>(); b.Cam = cam; b.Centre = centre; b.Right = right; b.Forward = forward; b.Phase = index * 11.3f; b.LaneOffset = (index - 1) * 7f;
            b._mat = shared;
            return go;
        }

        private void Update()
        {
            _t += Time.unscaledDeltaTime;
            Vector3 p = PositionAt(_t, Phase, Centre, Right, Forward, LaneOffset, out bool flying);
            transform.position = p;
            var mr = GetComponent<MeshRenderer>(); if (mr != null && mr.enabled != flying) mr.enabled = flying;      // resting: nothing is drawn
            if (!flying) return;
            if (Cam != null) transform.rotation = Cam.transform.rotation;
            // each bird uses its own frame offset on the SHARED material through a property block (one draw state, no material copies)
            int frame = (int)(_t * Fps + Phase) % Frames;
            var block = new MaterialPropertyBlock(); mr.GetPropertyBlock(block);
            block.SetVector("_MainTex_ST", new Vector4(1f / Frames, 1f, frame / (float)Frames, 0f));
            mr.SetPropertyBlock(block);
        }
    }

    public sealed partial class EmpireWorldPilot
    {
        /// <summary>CR-1617: the birds of the Home (count from the tier data); nothing under Reduced Motion or when the sheet is missing.</summary>
        private void BuildHomeBirds(Transform parent, DeviceTier tier)
        {
            int count = DeviceTiers.Birds(tier);
            if (count <= 0 || MotionPolicy.ReduceMotion || Cam == null) return;
            Texture2D sheet = Resources.Load<Texture2D>(HomeBirdFlyer.SheetResource);
            if (sheet == null) return;
            Shader sh = Shader.Find("Unlit/Transparent Cutout") ?? Shader.Find("Sprites/Default");
            var mat = new Material(sh) { mainTexture = sheet }; _owned.Add(mat); if (mat.HasProperty("_Cutoff")) mat.SetFloat("_Cutoff", 0.4f);
            Mesh quad = BillboardQuad(); _owned.Add(quad);
            PilotCameraMath.GroundAxes(out Vector2 right, out Vector2 fwd);
            Vector3 centre = HomeLandRect.HasValue ? new Vector3(HomeLandRect.Value.center.x, 0f, HomeLandRect.Value.center.y) : new Vector3(Target.x, 0f, Target.y);
            for (int i = 0; i < count; i++) HomeBirdFlyer.Build(parent, Cam, centre, right, fwd, i, mat, quad);
            Debug.Log("[HOMEAMBIENT] birds=" + count + " tier=" + tier);
        }
    }
}
