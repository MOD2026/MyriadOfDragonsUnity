Shader "MyriadOfDragons/PilotLitSprite"
{
    // CR-396: a painted building drawn on a camera-facing quad and lit in real time. The painted shading is the base (never flat);
    // a normal map made from the picture's own luminance lets the sun and the torch lights slide over stones and roofs.
    Properties
    {
        _MainTex ("Painted albedo (alpha = silhouette)", 2D) = "white" {}
        _NormalTex ("Normal map made from the luminance (rgb = xyz * 0.5 + 0.5)", 2D) = "bump" {}
        _NormalScale ("Normal strength (0 = flat painted look)", Range(0, 4)) = 1.5
        _Cutoff ("Alpha cutoff", Range(0, 1)) = 0.4
        _Base ("Painted base light (the picture's own shading)", Range(0, 1)) = 0.5
        _Smooth ("Smoothness", Range(0, 1)) = 0.05
        _WindowGlow ("Window glow (set by the pilot from the dusk slider)", Range(0, 2)) = 0
        _WindowColor ("Window colour", Color) = (1.0, 0.7, 0.32, 1)
        _Tint ("Building tint", Color) = (1, 1, 1, 1)
    }
    SubShader
    {
        Tags { "Queue" = "AlphaTest" "RenderType" = "TransparentCutout" }
        Cull Off
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows alphatest:_Cutoff
        #pragma target 3.0

        sampler2D _MainTex, _NormalTex;
        float _NormalScale, _Base, _Smooth, _WindowGlow;
        fixed4 _WindowColor, _Tint;

        struct Input { float2 uv_MainTex; };

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            fixed4 c = tex2D(_MainTex, IN.uv_MainTex);
            float3 n = tex2D(_NormalTex, IN.uv_MainTex).rgb * 2.0 - 1.0;
            n.xy *= _NormalScale;
            o.Normal = normalize(float3(n.xy, max(n.z, 0.05)));
            o.Albedo = c.rgb * _Tint.rgb;
            o.Alpha = c.a * _Tint.a;
            o.Metallic = 0;
            o.Smoothness = _Smooth;
            float warm = smoothstep(0.50, 0.78, c.r) * smoothstep(0.30, 0.56, c.g) * (1.0 - smoothstep(0.16, 0.40, c.b));
            o.Emission = c.rgb * _Base + _WindowColor.rgb * warm * _WindowGlow;
        }
        ENDCG
    }
    FallBack "Transparent/Cutout/Diffuse"
}
