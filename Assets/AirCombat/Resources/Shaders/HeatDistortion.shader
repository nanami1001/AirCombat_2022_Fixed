Shader "AirCombat/Heat Distortion"
{
    Properties
    {
        _BumpMap ("Heat Normal", 2D) = "bump" {}
        _Strength ("Distortion Strength", Range(0, 0.08)) = 0.018
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        GrabPass { "_HeatBackground" }
        Pass
        {
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _HeatBackground;
            sampler2D _BumpMap;
            float4 _BumpMap_ST;
            float _Strength;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                float4 grabPos : TEXCOORD0;
                float2 uv : TEXCOORD1;
                fixed4 color : COLOR;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.grabPos = ComputeGrabScreenPos(o.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _BumpMap);
                o.color = v.color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 normal = UnpackNormal(tex2D(_BumpMap, i.uv + _Time.y * 0.2)).xy;
                float2 offset = normal * _Strength * i.color.a;
                fixed4 background = tex2Dproj(_HeatBackground,
                    UNITY_PROJ_COORD(i.grabPos + float4(offset * i.grabPos.w, 0, 0)));
                background.a = i.color.a;
                return background;
            }
            ENDCG
        }
    }
}
