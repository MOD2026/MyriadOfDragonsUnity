// MT-60 (CR-351) / MT-64: BuildingAmbience - one UI shader for the small effect quads BuildingAmbienceRig places over a building (built-in pipeline; GLES3 / Vulkan safe: shader model 3.0, no grab pass, no loops).
// The KIND of a quad (r = mode / 3: 0 torch, 1 window, 2 smoke, 3 banner) and its INTENSITY (a) are in the vertex colour, which always reaches the shader; the animation (flicker, glow pulse, smoke rise, banner sway) is driven on the CPU by BuildingAmbienceRig.Tick
// from BuildingAmbienceMath, with Reduced Motion read from MotionPolicy: so nothing here depends on uv channels, on shader globals or on the engine time variable. The shader only draws the shape of each kind.
// Premultiplied alpha (Blend One OneMinusSrcAlpha): glows add light with alpha 0, smoke is a soft grey blob, a banner is the building's own pixels.
Shader "MyriadOfDragons/UI/BuildingAmbience"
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
        Blend One OneMinusSrcAlpha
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

            struct appdata_t
            {
                float4 vertex   : POSITION;
                float4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex   : SV_POSITION;
                fixed4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
                float4 worldPosition : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            fixed4 _TextureSampleAdd;
            float4 _ClipRect;
            float4 _MainTex_ST;

            v2f vert(appdata_t v)
            {
                v2f OUT;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.worldPosition = v.vertex;
                OUT.vertex = UnityObjectToClipPos(OUT.worldPosition);
                OUT.texcoord = TRANSFORM_TEX(v.texcoord, _MainTex);
                OUT.color = v.color;
                return OUT;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                float2 uv = IN.texcoord;
                float mode = floor(IN.color.r * 3.0 + 0.5);
                float k = IN.color.a;      // the intensity from the CPU clock
                half4 col = half4(0, 0, 0, 0);

                if (mode < 0.5)          // torch: a warm radial glow
                {
                    float core = saturate(1.0 - distance(uv, float2(0.5, 0.5)) * 2.0);
                    col.rgb = half3(1.0, 0.62, 0.26) * core * core * k;
                }
                else if (mode < 1.5)     // window: a soft warm rectangle
                {
                    float2 e = smoothstep(0.0, 0.3, uv) * smoothstep(0.0, 0.3, 1.0 - uv);
                    col.rgb = half3(1.0, 0.8, 0.45) * e.x * e.y * k * 0.8;
                }
                else if (mode < 2.5)     // smoke: a soft grey blob (the CPU moves it and fades it)
                {
                    float a = saturate(1.0 - distance(uv, float2(0.5, 0.45)) / 0.45);
                    a = a * a * k;
                    col = half4(0.36, 0.34, 0.33, 1.0) * a;
                }
                else                      // banner: the building's own pixels (the CPU sways the mesh)
                {
                    half4 tex = tex2D(_MainTex, uv) + _TextureSampleAdd;
                    col = tex;
                    col.rgb *= col.a;
                }

                #ifdef UNITY_UI_CLIP_RECT
                col *= UnityGet2DClipping(IN.worldPosition.xy, _ClipRect);
                #endif
                return col;
            }
            ENDCG
        }
    }
    Fallback "UI/Default"
}
