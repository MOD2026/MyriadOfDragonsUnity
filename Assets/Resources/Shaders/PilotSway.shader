Shader "MyriadOfDragons/PilotSway"
{
    // CR-384: wind sway in the vertex stage for trees (the crown moves more than the trunk foot) and banners (the hanging end moves more than the pole end).
    // Built-in render pipeline surface shader; the shadow caster follows the sway (addshadow).
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
        _MainTex ("Albedo", 2D) = "white" {}
        _SwayAmp ("Sway amplitude (world units)", Float) = 0.18
        _SwayFreq ("Sway frequency", Float) = 1.6
        _SwayHeight ("Height (object units) of full sway", Float) = 3
        _SwayMode ("0 = grows with height, 1 = grows downward from the top (banner)", Float) = 0
        _PilotTime ("Time (seconds, set by the pilot)", Float) = 0
        _Cutoff ("Alpha edge centre (0 = opaque)", Range(0, 1)) = 0
        _ClipLow ("Lowest alpha that is drawn (set by the pilot: 0.02 with MSAA, 0.5 without)", Range(0, 1)) = 0
        _Gust ("Wind gust (0 = calm, 1 = double the sway; set by the pilot)", Range(0, 2)) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        Cull Off
        AlphaToMask On      // CR-455: with MSAA the leaf edge is antialiased by coverage; without it the line above _ClipLow behaves as a clip
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows vertex:vert addshadow alphatest:_ClipLow
        #pragma target 3.0

        sampler2D _MainTex;
        fixed4 _Color;
        float _SwayAmp, _SwayFreq, _SwayHeight, _SwayMode, _PilotTime, _Gust, _Cutoff;

        struct Input { float2 uv_MainTex; };

        void vert (inout appdata_full v)
        {
            float h = saturate(v.vertex.y / max(_SwayHeight, 0.001));
            float w = lerp(h, 1.0 - h, step(0.5, _SwayMode));
            float3 wp = mul(unity_ObjectToWorld, v.vertex).xyz;
            float phase = wp.x * 0.7 + wp.z * 0.5;
            float s = sin(_PilotTime * _SwayFreq + phase) * _SwayAmp * (1.0 + _Gust) * w * w;
            v.vertex.x += s;
            v.vertex.z += s * 0.6;
        }

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            fixed4 c = tex2D(_MainTex, IN.uv_MainTex) * _Color;
            o.Albedo = c.rgb;
            o.Emission = c.rgb * 0.3;      // a banner seen from behind is not left black by the one-sided normal
            o.Metallic = 0;
            o.Smoothness = 0.12;
            // CR-455: the alpha is sharpened to about one pixel around _Cutoff (a distance-style edge): a soft, antialiased leaf outline instead of a jagged stair-step
            o.Alpha = _Cutoff <= 0.0 ? c.a : saturate((c.a - _Cutoff) / max(fwidth(c.a), 0.0001) + 0.5);
        }
        ENDCG
    }
    FallBack "Diffuse"
}
