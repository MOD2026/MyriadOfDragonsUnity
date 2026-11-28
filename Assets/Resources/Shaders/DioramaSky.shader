// CR-426: the 3D Home sky dome. An inside-out sphere centred on the camera (so it is at infinity: it never slides when the camera moves) that maps the SkyDusk panorama by view direction:
// the picture's horizon sits at 22 percent of its height and the picture spans about 58 degrees of elevation; above and below it the top and bottom rows are held. Unlit, no fog, drawn first.
Shader "MyriadOfDragons/DioramaSky"
{
    Properties
    {
        _MainTex ("Sky panorama", 2D) = "white" {}
        _Tint ("Tint", Color) = (1,1,1,1)
        _Turn ("Turn (turns)", Float) = 0
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "IgnoreProjector" = "True" }
        Cull Front
        ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex; float4 _MainTex_ST; fixed4 _Tint; float _Turn;
            struct appdata { float4 vertex : POSITION; };
            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };
            v2f vert (appdata v)
            {
                v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.dir = v.vertex.xyz; return o;
            }
            fixed4 frag (v2f i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float u = atan2(d.x, d.z) / 6.2831853 + 0.5 + _Turn;
                float elev = degrees(asin(clamp(d.y, -1.0, 1.0)));
                float v = saturate(0.22 + elev / 57.7);
                fixed4 c = tex2D(_MainTex, float2(u, v)) * _Tint;
                c.a = 1;
                return c;
            }
            ENDCG
        }
    }
}
