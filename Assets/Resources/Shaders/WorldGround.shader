// CR-354: WorldGround - one UI shader that paints the whole World Map ground as ONE continuous surface in world space (no cell, tile or diamond edge can show).
// Three seamless 512 px textures (grass, dry earth, rocky; the _Blended versions of the last two) are sampled by world position at _Scale plane px per texel, each twice at different scale/rotation
// and mixed by a low-frequency noise so no repeat pattern reads; a second, lower-frequency noise picks the region (grass / dry earth / rocky). Built-in pipeline, shader model 3.0, no grab pass.
Shader "MyriadOfDragons/UI/WorldGround"
{
    Properties
    {
        [PerRendererData] _MainTex ("Unused", 2D) = "white" {}
        _Grass ("Grass", 2D) = "white" {}
        _Dry ("Dry earth", 2D) = "white" {}
        _Rock ("Rocky", 2D) = "white" {}
        _Centre ("Camera centre (map plane px)", Vector) = (0,0,0,0)
        _View ("Viewport px", Vector) = (1920,1080,0,0)
        _Zoom ("Zoom", Float) = 1
        _Scale ("Plane px per texel", Float) = 2
        _Color ("Tint", Color) = (1,1,1,1)
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="False" }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Name "Default"
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            sampler2D _Grass, _Dry, _Rock;
            float4 _Centre, _View, _Color;
            float _Zoom, _Scale;

            struct appdata_t { float4 vertex : POSITION; float4 color : COLOR; float2 texcoord : TEXCOORD0; };
            struct v2f { float4 vertex : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };

            v2f vert(appdata_t v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord;
                o.color = v.color * _Color;
                return o;
            }

            float hash21(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float vnoise(float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(hash21(i), hash21(i + float2(1, 0)), f.x), lerp(hash21(i + float2(0, 1)), hash21(i + float2(1, 1)), f.x), f.y);
            }
            float fbm(float2 p) { return vnoise(p) * 0.6 + vnoise(p * 2.07 + 17.3) * 0.3 + vnoise(p * 4.1 + 5.9) * 0.1; }

            // one texture sampled at two different scales and rotations, mixed by a slow noise: hides the repeat
            // seamless repeat: four copies shifted by half a period, cross-faded by smooth sin^2 weights that sum to exactly 1 and are 0 (with zero slope) at each copy's own wrap edge: no seam, no crease
            fixed3 seamless(sampler2D t, float2 tc)
            {
                float2 f = frac(tc);
                float2 sa = sin(3.14159265 * f); sa *= sa; float2 sb = 1.0 - sa;      // weight of the unshifted copy / of the half-shifted copy, per axis
                fixed3 c = tex2D(t, f).rgb * (sa.x * sa.y);
                c += tex2D(t, frac(f + float2(0.5, 0.0))).rgb * (sb.x * sa.y);
                c += tex2D(t, frac(f + float2(0.0, 0.5))).rgb * (sa.x * sb.y);
                c += tex2D(t, frac(f + float2(0.5, 0.5))).rgb * (sb.x * sb.y);
                return c;
            }
            // two scales / rotations of that, mixed by a slow noise: hides the repeat
            fixed3 anti(sampler2D t, float2 tc, float2 plane)
            {
                float2 r = float2(tc.x * 0.8 - tc.y * 0.6, tc.x * 0.6 + tc.y * 0.8) * 0.71 + float2(0.37, 0.11);
                float w = smoothstep(0.3, 0.7, vnoise(plane / 900.0));
                return lerp(seamless(t, tc), seamless(t, r), w);
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 plane = _Centre.xy + float2(i.uv.x - 0.5, 0.5 - i.uv.y) * _View.xy / _Zoom;
                float2 tc = plane / (412.0 * _Scale);
                float n = fbm(plane / 3200.0);
                float dryW = smoothstep(0.46, 0.58, n), rockW = smoothstep(0.66, 0.78, n);
                fixed3 c = anti(_Grass, tc, plane);
                if (dryW > 0.001) c = lerp(c, anti(_Dry, tc, plane), dryW);
                if (rockW > 0.001) c = lerp(c, anti(_Rock, tc, plane), rockW);
                return fixed4(c, 1) * i.color;
            }
            ENDCG
        }
    }
}
