Shader "AirCombat/Procedural Yamato Laser"
{
    Properties
    {
        [HDR] _BeamColor ("Beam Color", Color) = (0.1, 0.65, 1, 1)
        [HDR] _CoreColor ("Core Color", Color) = (1, 1, 1, 1)
        _Intensity ("Intensity", Float) = 1
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend One One
        ZWrite Off
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            float4 _BeamColor;
            float4 _CoreColor;
            float _Intensity;

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.uv = v.uv;
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                float across = abs(i.uv.y * 2.0 - 1.0);
                float core = 1.0 - smoothstep(0.015, 0.17, across);
                float corona = exp2(-across * 7.5) * (1.0 - smoothstep(0.42, 1.0, across));
                float pulse = 0.78 + 0.22 * sin(_Time.y * 26.0 + i.uv.x * 64.0);
                float striation = 0.86 + 0.14 * sin(i.uv.x * 310.0 + sin(_Time.y * 17.0));
                float3 energy = (_BeamColor.rgb * corona + _CoreColor.rgb * core) *
                    (_Intensity * pulse * striation * i.color.rgb);
                float alpha = saturate((corona + core) * _BeamColor.a * i.color.a);
                return float4(energy, alpha);
            }
            ENDCG
        }
    }
    Fallback Off
}
