// CR-426: the 3D Home horizon mountains: a far REAL 3D layer (an open cylinder standing in the world, not following the camera), so a camera move shows true parallax against the nearer ground. The strip's alpha fades
// its top and bottom into the sky and the haze; the colour is pulled toward the fog colour so the ground, the haze and the range read as one atmosphere. Unlit, depth-tested against the ground.
Shader "MyriadOfDragons/DioramaMountains"
{
    Properties
    {
        _MainTex ("Mountain strip (RGBA)", 2D) = "white" {}
        _Haze ("Haze colour", Color) = (0.16, 0.2, 0.27, 1)
        _HazeAmount ("Haze amount", Range(0,1)) = 0.35
        _Tiles ("Repeats around", Float) = 7
    }
    SubShader
    {
        Tags { "Queue" = "Geometry+10" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex; fixed4 _Haze; float _HazeAmount, _Tiles;
            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert (appdata v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = float2(v.uv.x * _Tiles, v.uv.y); return o; }
            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv);
                c.rgb = lerp(c.rgb, _Haze.rgb, _HazeAmount);
                return c;
            }
            ENDCG
        }
    }
}
