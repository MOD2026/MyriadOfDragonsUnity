Shader "MyriadOfDragons/PilotBuilding"
{
    // CR-388: the camera-projected texture of a pilot building, with a tip clean-up: above _TipStart (object-space Y) the texels fade to a dark desaturated slate,
    // so the smeared yellow / blue blobs on the spire and flag tips end as clean dark pointed roofs. Built-in render pipeline surface shader (real-time shadows in and out).
    Properties
    {
        _MainTex ("Projected texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _TipStart ("Tip start (object Y)", Float) = 100000
        _TipEnd ("Tip end (object Y)", Float) = 100001
        _TipCut ("Discard above (object Y)", Float) = 100002
        _TipColor ("Tip colour", Color) = (0.17, 0.18, 0.21, 1)
        _TipMix ("Tip clean-up amount", Range(0,1)) = 0.92
        _Smooth ("Smoothness", Range(0,1)) = 0.1
        _WindowGlow ("Window glow (0 = off; set by the pilot from the dusk slider)", Range(0,2)) = 0
        _WindowColor ("Window colour", Color) = (1.0, 0.7, 0.32, 1)
        _Dissolve ("Dissolve (CR-526: a figure's death; 0 = whole)", Range(0,1)) = 0
        _DissolveEdge ("Dissolve edge width", Range(0,0.2)) = 0.06
        _DissolveColor ("Dissolve edge colour", Color) = (1, 0.45, 0.15, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows vertex:vert addshadow
        #pragma target 3.0

        sampler2D _MainTex;
        fixed4 _Color, _TipColor;
        float _TipStart, _TipEnd, _TipMix, _Smooth, _TipCut, _WindowGlow;
        fixed4 _WindowColor, _DissolveColor;
        float _Dissolve, _DissolveEdge;

        struct Input { float2 uv_MainTex; float localY; };

        void vert (inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.localY = v.vertex.y;
        }

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            clip(_TipCut - IN.localY);      // the bent goose-neck blobs above the cut vanish; a small cone cap and a flag are added in code
            float edge = 0;
            if (_Dissolve > 0.001)      // CR-526: the death dissolve of a 3D card figure: a procedural noise cuts the model away (no new art), with a glowing edge
            {
                float2 g = floor(IN.uv_MainTex * 64.0);
                float n = frac(sin(dot(g, float2(12.9898, 78.233))) * 43758.5453);
                clip(n - _Dissolve);
                edge = 1.0 - smoothstep(_Dissolve, _Dissolve + _DissolveEdge, n);
            }
            fixed4 c = tex2D(_MainTex, IN.uv_MainTex) * _Color;
            float lum = dot(c.rgb, float3(0.299, 0.587, 0.114));
            float t = smoothstep(_TipStart, _TipEnd, IN.localY) * _TipMix;
            fixed3 slate = _TipColor.rgb * (0.55 + lum);
            c.rgb = lerp(c.rgb, slate, t);
            // warm window texels (yellow-orange: red high, green middle, blue low) glow in step with the dusk slider
            float warm = smoothstep(0.50, 0.78, c.r) * smoothstep(0.30, 0.56, c.g) * (1.0 - smoothstep(0.16, 0.40, c.b));
            o.Emission = _WindowColor.rgb * warm * _WindowGlow + _DissolveColor.rgb * edge * 2.0;
            o.Albedo = c.rgb;
            o.Metallic = 0;
            o.Smoothness = _Smooth;
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
