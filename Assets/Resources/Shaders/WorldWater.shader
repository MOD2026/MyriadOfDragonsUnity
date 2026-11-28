// CR-354: WorldWater - the lake and river pieces. Two normal-ish layers of procedural noise scroll in opposite directions and (a) nudge the sprite's UV a few texels so the painted water ripples inside its own
// shape, (b) lighten / darken it a little. Alpha and the shoreline come from the sprite, so the piece keeps its drawn edge. Built-in pipeline, shader model 3.0, no grab pass.
// Reduced Motion (_MOD_ReduceMotion = 1): time stops, the water stands still.
Shader "MyriadOfDragons/UI/WorldWater"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Ripple ("UV ripple", Float) = 0.006
        _Speed ("Scroll speed", Float) = 0.05
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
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

            sampler2D _MainTex;
            float4 _Color;
            float _Ripple, _Speed, _MOD_ReduceMotion, _MOD_TestTimeEnabled, _MOD_TestTime;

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

            fixed4 frag(v2f i) : SV_Target
            {
                float t = _MOD_ReduceMotion > 0.5 ? 0.0 : (_MOD_TestTimeEnabled > 0.5 ? _MOD_TestTime : _Time.y) * _Speed * 10.0;      // MT-63: a capture sets _MOD_TestTime; _Time does not advance inside one editor frame
                float a = vnoise(i.uv * 9.0 + float2(t, t * 0.6));      // layer 1 scrolls one way
                float b = vnoise(i.uv * 14.0 - float2(t * 0.8, t));     // layer 2 the other way
                float2 off = (float2(a, b) - 0.5) * _Ripple * 2.0;
                fixed4 c = tex2D(_MainTex, i.uv + off);
                float shimmer = 0.92 + 0.16 * (a * 0.5 + b * 0.5);
                c.rgb *= shimmer;
                return c * i.color;
            }
            ENDCG
        }
    }
}
