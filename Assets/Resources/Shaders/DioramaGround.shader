// CR-426: the 3D Home ground. ONE continuous surface in WORLD space (no painted backdrop, no CPU splat): three seamless textures (grass, dry earth, rocky) are each sampled twice at different scales and rotations and
// mixed by a low-frequency noise so no repeat pattern reads; a second noise, the height, the slope and the distance from the build area pick grass / dry earth / rock; CloudShadow drifts over it as soft moving shade.
// Built-in pipeline surface shader: real-time shadows in and out, Unity fog.
Shader "MyriadOfDragons/DioramaGround"
{
    Properties
    {
        _Grass ("Grass", 2D) = "white" {}
        _Dry ("Dry earth", 2D) = "white" {}
        _Rock ("Rocky", 2D) = "white" {}
        _Cloud ("Cloud shadow", 2D) = "white" {}
        _Scale ("World units per texture repeat", Float) = 7
        _Tint ("Tint", Color) = (0.82, 0.8, 0.78, 1)
        _CloudStrength ("Cloud shadow strength", Range(0,1)) = 0.35
        _CloudScale ("Cloud repeat (world units)", Float) = 90
        _CloudSpeed ("Cloud drift", Vector) = (0.012, 0.007, 0, 0)
        _Centre ("Build area centre (x, z)", Vector) = (0, -4, 0, 0)
        _Smooth ("Smoothness", Range(0,1)) = 0.04
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows vertex:vert addshadow finalcolor:fogColour nofog
        #pragma target 3.0

        sampler2D _Grass, _Dry, _Rock, _Cloud;
        float _Scale, _CloudStrength, _CloudScale, _Smooth;
        fixed4 _Tint; float4 _CloudSpeed, _Centre;

        struct Input { float3 worldPos; float3 wNormal; float fogZ; };

        void vert (inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.wNormal = UnityObjectToWorldNormal(v.normal);
            o.fogZ = UnityObjectToClipPos(v.vertex).z;
        }

        // CR-441: the haze is computed here from the scene's fog settings (exp2 as the Home sets it), not from a fog keyword: a player build strips the fog variants no scene asks for, which left the far ground at full brightness up to a hard horizon.
        void fogColour(Input IN, SurfaceOutputStandard o, inout fixed4 color)
        {
            float f = saturate(exp2(-unity_FogParams.x * unity_FogParams.x * IN.fogZ * IN.fogZ));
            #if defined(UNITY_PASS_FORWARDADD)
            color.rgb = color.rgb * f;
            #else
            color.rgb = lerp(unity_FogColor.rgb, color.rgb, f);
            #endif
        }

        float hash21(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
        float vnoise(float2 p)
        {
            float2 i = floor(p), f = frac(p); f = f * f * (3.0 - 2.0 * f);
            return lerp(lerp(hash21(i), hash21(i + float2(1, 0)), f.x), lerp(hash21(i + float2(0, 1)), hash21(i + float2(1, 1)), f.x), f.y);
        }
        float fbm(float2 p) { return vnoise(p) * 0.6 + vnoise(p * 2.07 + 17.3) * 0.3 + vnoise(p * 4.1 + 5.9) * 0.1; }

        // two samples of one texture at different scale and rotation, blended by a low-frequency mask: no visible repeat
        fixed3 Two(sampler2D t, float2 xz, float mask)
        {
            float2 a = xz / _Scale;
            float2 b = float2(xz.x * 0.8 - xz.y * 0.6, xz.x * 0.6 + xz.y * 0.8) / (_Scale * 2.7) + 0.37;
            return lerp(tex2D(t, a).rgb, tex2D(t, b).rgb, mask);
        }

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            float2 xz = IN.worldPos.xz;
            float mask = smoothstep(0.25, 0.75, fbm(xz * 0.045 + 3.1));
            fixed3 grass = Two(_Grass, xz, mask), dry = Two(_Dry, xz, mask), rock = Two(_Rock, xz, mask);
            float n = fbm(xz * 0.09 + 11.7);
            float r = length(xz - _Centre.xy);
            float slope = 1.0 - saturate(IN.wNormal.y);
            float wRock = smoothstep(0.10, 0.34, slope + (n - 0.5) * 0.22) + smoothstep(2.0, 3.6, IN.worldPos.y + (n - 0.5) * 1.5);
            wRock = saturate(wRock);
            float wDry = smoothstep(26.0, 11.0, r + (n - 0.5) * 12.0) * (1.0 - wRock);
            float wGrass = saturate(1.0 - wRock - wDry);
            fixed3 c = grass * wGrass + dry * wDry + rock * wRock;
            // soft cloud shade drifting over the ground
            float2 cuv = xz / _CloudScale + _Time.y * _CloudSpeed.xy;
            float cloud = tex2D(_Cloud, cuv).r;
            c *= lerp(1.0, saturate(cloud * 1.35), _CloudStrength);
            // large-scale patches of lighter and darker, warmer and cooler ground so the far field is not one flat colour
            float macro = fbm(xz * 0.012 + 40.7), macro2 = fbm(xz * 0.031 + 7.3);
            c *= lerp(0.70, 1.26, macro) * lerp(float3(0.90, 1.0, 1.08), float3(1.10, 1.0, 0.90), macro2);      // CR-472: stronger large-scale variation
            c *= 0.90 + 0.20 * vnoise(xz * 1.9 + 3.7);      // CR-472: fine speckle so the ground has detail up close
            o.Albedo = c * _Tint.rgb;
            o.Metallic = 0;
            o.Smoothness = _Smooth;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
