// MT-60 (CR-351): FigureMotion - a UI shader for standee and figure Images (built-in pipeline, the project's UI path; GLES3 / Vulkan safe: shader model 3.0, no grab pass, no loops, no texture arrays).
// Needs the Image's vertices to carry uv1 = (local x 0..1, local height 0..1) and uv2 = (phase seconds, rect height px): FigureMotionRig (a BaseMeshEffect) writes them and enables the canvas channels.
// One shared material (FigureMotionMaterial) serves every figure; nothing is per instance.
//   vertex : breathing warp weighted to the head (height^2), cape sway on the top 30 percent
//   fragment: emissive pulse on the bright pixels, warm rim light from the upper left at 18 percent, soft grounded shadow under the feet
// Reduced Motion (_MOD_ReduceMotion = 1, set by FigureMotionRig from MotionPolicy) stops every moving term and keeps the rim light and the shadow.
// The constants below mirror FigureMotionMath in FigureMotionRig.cs (tested there).
Shader "MyriadOfDragons/UI/FigureMotion"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            Name "Default"
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            struct appdata_t
            {
                float4 vertex   : POSITION;
                float4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
                float2 local    : TEXCOORD1;   // x 0..1 across, y 0..1 from the feet to the head
                float2 extra    : TEXCOORD2;   // x phase (seconds), y rect height (px)
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex   : SV_POSITION;
                fixed4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
                float4 worldPosition : TEXCOORD1;
                float2 local    : TEXCOORD2;
                float  pulse    : TEXCOORD3;
                float  rimOnly  : TEXCOORD4;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            fixed4 _Color;
            fixed4 _TextureSampleAdd;
            float4 _ClipRect;
            float4 _MainTex_ST;
            float4 _MainTex_TexelSize;
            float _MOD_ReduceMotion;      // 1 = Reduced Motion: nothing moves, the rim light stays
            float _MOD_TestTimeEnabled;
            float _MOD_TestTime;

            // constants shared with FigureMotionMath
            static const float BreathPeriod = 3.2;
            static const float BreathScale = 0.012;
            static const float BreathBobPx = 3.0;
            static const float CapeStart = 0.7;          // the top 30 percent
            static const float CapeAmplitudePx = 4.0;
            static const float RimStrength = 0.18;
            static const float2 RimDir = float2(-0.7071068, 0.7071068);   // warm light from the upper left (texture y points up)
            static const float ShadowAlpha = 0.35;

            float Wave(float t, float period) { return 0.5 - 0.5 * cos(6.2831853 * t / max(0.01, period)); }

            v2f vert(appdata_t v)
            {
                v2f OUT;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);

                float rimOnly = step(v.extra.y, 0.0);      // CR-359: a negative rect height = rim light only
                float motion = (1.0 - saturate(_MOD_ReduceMotion)) * (1.0 - rimOnly);
                float t = (_MOD_TestTimeEnabled > 0.5 ? _MOD_TestTime : _Time.y) + v.extra.x;
                float h = saturate(v.local.y);
                float rectH = max(1.0, abs(v.extra.y));

                // breathing: the head moves most (weight h*h), the feet stay; a 1.2 percent rise and a 3 px bob
                float w = h * h;
                float breath = Wave(t, BreathPeriod);
                float4 p = v.vertex;
                // MT-64: the breathing and the cape sway are a CPU mesh warp now (FigureMotionRig, an 8 x 8 grid): a vertex shader can only shear a four-vertex quad

                // cape sway: only the top 30 percent, growing toward the top edge
                float cape = smoothstep(CapeStart, 1.0, h);

                OUT.worldPosition = p;
                OUT.vertex = UnityObjectToClipPos(OUT.worldPosition);
                OUT.texcoord = TRANSFORM_TEX(v.texcoord, _MainTex);
                OUT.local = v.local;
                OUT.pulse = 0.55 + 0.45 * Wave(t, 1.8) ;
                OUT.rimOnly = rimOnly;
                OUT.color = v.color * _Color;
                return OUT;
            }

            float AlphaAt(float2 uv) { return tex2D(_MainTex, uv).a; }

            fixed4 frag(v2f IN) : SV_Target
            {
                float motion = (1.0 - saturate(_MOD_ReduceMotion)) * (1.0 - IN.rimOnly);
                half4 tex = (tex2D(_MainTex, IN.texcoord) + _TextureSampleAdd);
                half4 col = tex * IN.color;
                float a = col.a;

                // emissive pulse: the brightest pixels (gems, eyes, trim) breathe; a mask, not a second texture
                float lum = dot(tex.rgb, float3(0.299, 0.587, 0.114));
                float mask = smoothstep(0.72, 0.95, lum) * a;
                col.rgb += mask * IN.pulse * 0.22 * motion;

                // rim light: warm, from the upper left, 18 percent, taken from the alpha edge
                float2 px = _MainTex_TexelSize.xy * 1.5;
                float2 grad = float2(AlphaAt(IN.texcoord + float2(px.x, 0)) - AlphaAt(IN.texcoord - float2(px.x, 0)),
                                     AlphaAt(IN.texcoord + float2(0, px.y)) - AlphaAt(IN.texcoord - float2(0, px.y)));
                float2 outward = -grad;
                float rim = saturate(dot(normalize(outward + 1e-5), RimDir)) * saturate(length(grad) * 2.0) * a;
                col.rgb += rim * RimStrength * half3(1.0, 0.82, 0.55) * 2.0;

                // soft grounded shadow: an ellipse under the feet inside the quad, only where the figure is not
                float2 e = (IN.local - float2(0.5, 0.035)) / float2(0.34, 0.032);
                float shadow = saturate(1.0 - dot(e, e)) * ShadowAlpha * (1.0 - IN.rimOnly);
                float outA = saturate(a + shadow * (1.0 - a));
                col.rgb = col.rgb * a / max(outA, 0.0001);      // the shadow is black: it adds alpha, not colour
                col.a = outA;

                #ifdef UNITY_UI_CLIP_RECT
                col.a *= UnityGet2DClipping(IN.worldPosition.xy, _ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                clip(col.a - 0.001);
                #endif
                return col;
            }
            ENDCG
        }
    }
    Fallback "UI/Default"
}
