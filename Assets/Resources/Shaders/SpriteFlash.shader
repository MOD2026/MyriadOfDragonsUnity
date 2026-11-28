// CR-446: the battle hit flash and death dissolve on the CHARACTER'S OWN SHAPE. A UI sprite shader (the same stencil / clip support as UI/Default, so masks still work) that blends the sprite colour toward _FlashColor by _FlashAmount and leaves the sprite's
// alpha alone: a transparent corner stays transparent, so the silhouette flashes, never a rectangle. _Dissolve (0..1) cuts the sprite away with a procedural noise (no new art) with a _FlashColor edge of _DissolveEdge width.
// Lives under Resources/Shaders so every build contains it (a shader found only by Shader.Find is stripped otherwise).
Shader "MyriadOfDragons/SpriteFlash"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _FlashColor ("Flash colour", Color) = (1,1,1,1)
        _FlashAmount ("Flash amount", Range(0,1)) = 0
        _Dissolve ("Dissolve", Range(0,1)) = 0
        _DissolveEdge ("Dissolve edge", Range(0,0.2)) = 0.04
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
        Tags { "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderType" = "Transparent" "PreviewType" = "Plane" "CanUseSpriteAtlas" = "True" }
        Stencil { Ref [_Stencil] Comp [_StencilComp] Pass [_StencilOp] ReadMask [_StencilReadMask] WriteMask [_StencilWriteMask] }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            struct appdata_t { float4 vertex : POSITION; float4 color : COLOR; float2 texcoord : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 vertex : SV_POSITION; fixed4 color : COLOR; float2 texcoord : TEXCOORD0; float4 worldPosition : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };

            sampler2D _MainTex; fixed4 _Color; fixed4 _FlashColor; float _FlashAmount, _Dissolve, _DissolveEdge; float4 _ClipRect; float4 _MainTex_ST;

            v2f vert (appdata_t v)
            {
                v2f o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_OUTPUT(v2f, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.worldPosition = v.vertex; o.vertex = UnityObjectToClipPos(o.worldPosition);
                o.texcoord = TRANSFORM_TEX(v.texcoord, _MainTex); o.color = v.color * _Color;
                return o;
            }

            float hash21 (float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float noise (float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3.0 - 2.0 * f); return lerp(lerp(hash21(i), hash21(i + float2(1, 0)), f.x), lerp(hash21(i + float2(0, 1)), hash21(i + float2(1, 1)), f.x), f.y); }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.texcoord) * i.color;
                float a = c.a;                                           // the sprite's own alpha is the mask
                c.rgb = lerp(c.rgb, _FlashColor.rgb, saturate(_FlashAmount));
                if (_Dissolve > 0.001)
                {
                    float n = noise(i.texcoord * 24.0) * 0.7 + noise(i.texcoord * 61.0) * 0.3;
                    if (n < _Dissolve) a = 0;
                    else if (n < _Dissolve + _DissolveEdge) c.rgb = lerp(c.rgb, _FlashColor.rgb, 0.9);
                }
                c.a = a;                                                 // never a box: alpha stays the sprite's
                #ifdef UNITY_UI_CLIP_RECT
                c.a *= UnityGet2DClipping(i.worldPosition.xy, _ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                clip(c.a - 0.001);
                #endif
                return c;
            }
            ENDCG
        }
    }
}
