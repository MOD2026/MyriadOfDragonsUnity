Shader "MyriadOfDragons/LadyColourFaithful"
{
    Properties { _MainTex ("Lady texture", 2D) = "white" {} _Color ("Tint", Color) = (1,1,1,1) _Ambient ("Ambient", Range(0,1)) = 0.38 _KeyIntensity ("Key intensity", Range(0,1)) = 0.28 }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex; float4 _MainTex_ST; fixed4 _Color; float _Ambient; float _KeyIntensity;
            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 normal : TEXCOORD1; };
            v2f vert(appdata v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = TRANSFORM_TEX(v.uv, _MainTex); o.normal = UnityObjectToWorldNormal(v.normal); return o; }
            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 tex = tex2D(_MainTex, i.uv) * _Color;
                float softKey = saturate(dot(normalize(i.normal), normalize(_WorldSpaceLightPos0.xyz)));
                return fixed4(tex.rgb * saturate(_Ambient + _KeyIntensity * softKey), tex.a);
            }
            ENDCG
        }
    }
}
