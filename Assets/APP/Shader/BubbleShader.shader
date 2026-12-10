Shader "Custom/SoapBubble"
{
    Properties
    {
        _BaseColor ("Base Tint", Color) = (0.8, 0.95, 1, 0.25)
        _FresnelPower ("Fresnel Power", Range(0.5, 8.0)) = 3.0
        _EdgeAlpha ("Edge Opacity", Range(0.0, 1.0)) = 0.85
        
        [Header(Iridescence)]
        _RainbowStrength ("Rainbow Strength", Range(0.0, 1.5)) = 0.7
        _RainbowSpeed ("Rainbow Speed", Float) = 1.5
        
        [Header(Gloss Highlight)]
        _LightDir ("Fake Light Direction", Vector) = (0.5, 0.8, -0.5, 0)
        _GlossSize ("Gloss Sharpness", Range(10, 200)) = 80
        _GlossIntensity ("Gloss Intensity", Range(0, 3)) = 1.5

        [Header(Wobble)]
        _WobbleSpeed ("Wobble Speed", Float) = 4.0
        _WobbleAmount ("Wobble Amount", Range(0.0, 0.15)) = 0.03
    }

    SubShader
    {
        Tags 
        { 
            "RenderType" = "Transparent" 
            "Queue" = "Transparent" 
            "RenderPipeline" = "UniversalPipeline" 
        }

        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Back

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 color      : COLOR; // Untuk Particle System Color over Lifetime
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 normalWS    : TEXCOORD0;
                float3 viewDirWS   : TEXCOORD1;
                float3 posOS       : TEXCOORD2;
                float4 color       : COLOR;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _FresnelPower;
                half _EdgeAlpha;
                half _RainbowStrength;
                half _RainbowSpeed;
                float4 _LightDir;
                half _GlossSize;
                half _GlossIntensity;
                half _WobbleSpeed;
                half _WobbleAmount;
            CBUFFER_END

            // Fungsi pembantu untuk warna pelangi halus
            half3 Iridescence(half t)
            {
                return 0.5 + 0.5 * cos(6.28318 * (t + half3(0.0, 0.33, 0.67)));
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;

                // Efek goyangan kenyal pada sphere
                float wobble = sin(_Time.y * _WobbleSpeed + IN.positionOS.x * 6.0 + IN.positionOS.y * 6.0) * _WobbleAmount;
                float3 displacedPos = IN.positionOS.xyz + IN.normalOS * wobble;

                VertexPositionInputs posInputs = GetVertexPositionInputs(displacedPos);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS);

                OUT.positionHCS = posInputs.positionCS;
                OUT.normalWS = normInputs.normalWS;
                OUT.viewDirWS = GetWorldSpaceViewDir(posInputs.positionWS);
                OUT.posOS = IN.positionOS.xyz;
                OUT.color = IN.color;

                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half3 N = normalize(IN.normalWS);
                half3 V = normalize(IN.viewDirWS);

                // 1. Fresnel (tengah transparan, pinggir tebal)
                half fresnel = pow(1.0 - saturate(dot(N, V)), _FresnelPower);

                // 2. Warna pelangi berdasarkan sudut pandang & waktu
                half shift = fresnel * 1.5 + IN.posOS.y * 0.5 + _Time.y * _RainbowSpeed * 0.1;
                half3 rainbow = Iridescence(shift) * _RainbowStrength;

                // 3. Kilauan putih (Fake Specular)
                half3 L = normalize(_LightDir.xyz);
                half3 H = normalize(L + V);
                half spec = pow(saturate(dot(N, H)), _GlossSize) * _GlossIntensity;

                // Gabungkan warna dan alpha
                half3 finalRGB = (_BaseColor.rgb + rainbow * fresnel) * IN.color.rgb + spec;
                half finalAlpha = saturate(_BaseColor.a + fresnel * _EdgeAlpha + spec) * IN.color.a;

                return half4(finalRGB, finalAlpha);
            }
            ENDHLSL
        }
    }
}