Shader "Hidden/MyriadOfDragons/PilotGrade"
{
    // CR-386: the mood grade of the 3D pilot (built-in render pipeline image effect): desaturate, cool shadows, warm highlights, a little contrast, a soft vignette.
    Properties
    {
        _MainTex ("Source", 2D) = "white" {}
        _Saturation ("Saturation", Range(0, 1.5)) = 0.76
        _Contrast ("Contrast", Range(0.5, 1.5)) = 1.1
        _ShadowTint ("Shadow tint", Color) = (0.86, 0.95, 1.1, 1)
        _HighlightTint ("Highlight tint", Color) = (1.08, 1.0, 0.88, 1)
        _Vignette ("Vignette strength", Range(0, 1)) = 0.5
        _VignetteSoftness ("Vignette softness", Range(0.2, 1.5)) = 0.9
    }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float _Saturation, _Contrast, _Vignette, _VignetteSoftness;
            fixed4 _ShadowTint, _HighlightTint;

            fixed4 frag (v2f_img i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv);
                float lum = dot(c.rgb, float3(0.299, 0.587, 0.114));
                c.rgb = lerp(float3(lum, lum, lum), c.rgb, _Saturation);
                c.rgb = (c.rgb - 0.5) * _Contrast + 0.5;
                float t = saturate(lum * 1.4);
                c.rgb *= lerp(_ShadowTint.rgb, _HighlightTint.rgb, t);
                float2 d = i.uv - 0.5;
                float v = smoothstep(0.85, 0.85 - _VignetteSoftness * 0.7, length(d * float2(1.15, 1.0)) * 1.25);
                c.rgb *= lerp(1.0, v, _Vignette);
                c.rgb = max(c.rgb, 0.0);
                return c;
            }
            ENDCG
        }
    }
    Fallback Off
}
