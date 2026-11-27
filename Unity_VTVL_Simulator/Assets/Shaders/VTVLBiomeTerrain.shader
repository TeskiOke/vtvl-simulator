Shader "VTVL/BiomeTerrainStandard"
{
    Properties
    {
        _Color ("Global Tint", Color) = (1,1,1,1)
        _MainTex ("Detail Albedo (RGB)", 2D) = "white" {}
        _BumpMap ("Detail Normal", 2D) = "bump" {}
        _BumpScale ("Bump Scale", Float) = 0.85
        _Glossiness ("Smoothness", Range(0,1)) = 0.14
        _Metallic ("Metallic", Range(0,1)) = 0.04
        _DetailStrength ("Detail Blend", Range(0,1)) = 0.35
        _CenterXZ ("Center XZ", Vector) = (0,0,0,0)
        _FadeStart ("Fade Start", Float) = 155000.0
        _FadeEnd ("Fade End", Float) = 208000.0
        _HorizonColor ("Horizon Color", Color) = (0.36, 0.45, 0.56, 1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 200

        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.0

        sampler2D _MainTex;
        sampler2D _BumpMap;
        fixed4 _Color;
        half _BumpScale;
        half _Glossiness;
        half _Metallic;
        half _DetailStrength;
        float4 _CenterXZ;
        float _FadeStart;
        float _FadeEnd;
        fixed4 _HorizonColor;

        struct Input
        {
            float2 uv_MainTex;
            float2 uv_BumpMap;
            float4 color : COLOR;
            float3 worldPos;
            float3 worldNormal;
            INTERNAL_DATA
        };

        float hash21(float2 p)
        {
            p = frac(p * float2(123.34, 456.21));
            p += dot(p, p + 45.32);
            return frac(p.x * p.y);
        }

        float vnoise(float2 p)
        {
            float2 i = floor(p);
            float2 f = frac(p);
            f = f * f * (3.0 - 2.0 * f);
            float a = hash21(i);
            float b = hash21(i + float2(1.0, 0.0));
            float c = hash21(i + float2(0.0, 1.0));
            float d = hash21(i + float2(1.0, 1.0));
            return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
        }

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            fixed4 det = tex2D(_MainTex, IN.uv_MainTex);
            fixed3 biomeCol = IN.color.rgb * _Color.rgb;

            // Микро-шум по мировым координатам XZ устраняет ступенчатость вершинного окрашивания
            float nMacro = vnoise(IN.worldPos.xz * 0.00025);
            float nMid = vnoise(IN.worldPos.xz * 0.0022);
            float noiseMod = lerp(0.92, 1.08, nMacro * 0.65 + nMid * 0.35);
            biomeCol *= noiseMod;

            fixed3 blended = lerp(biomeCol, biomeCol * det.rgb * 1.45, _DetailStrength);

            // Плавное растворение периметра макро-рельефа в сферическом горизонте Земли
            float distCenter = length(IN.worldPos.xz - _CenterXZ.xy);
            float edgeFade = smoothstep(_FadeStart, _FadeEnd, distCenter);
            blended = lerp(blended, _HorizonColor.rgb, edgeFade);

            o.Albedo = saturate(blended);
            o.Normal = UnpackScaleNormal(tex2D(_BumpMap, IN.uv_BumpMap), _BumpScale);
            o.Metallic = _Metallic;
            o.Smoothness = _Glossiness;
            o.Alpha = 1.0;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
