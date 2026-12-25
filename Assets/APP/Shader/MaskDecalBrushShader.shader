Shader "Custom/MaskDecalBrushShader"
{
    Properties
    {
        [Header(Brush Texture Properties)]
        [NoScaleOffset] _BrushTexture("Brush Texture", 2D) = "white" {}
        _BrushScale("Brush Scale", Range(0, 1)) = 0.5
        
        _BrushDepth("Brush Depth", Range(0.01, 1)) = 0.05
        
        _BrushStrength("Brush Strength", Range(0, 1)) = 0.5

        [Header(Painting Properties)]
        _BrushPosition("Brush Position (World)", Vector) = (0, 0, 0, 0)
        _PaintingColor("Painting Color", Color) = (1, 1, 1, 1)
        
        _PaintDirection("Paint Direction (Normal)", Vector) = (0, 1, 0, 0) 
        _ToolDirection("Tool Direction", Vector) = (0, 0, 1, 0)

        _AngleTolerance("Angle Tolerance", Range(-1, 1)) = 0.12

        [Header(Mask Properties)]
        _MaskTexture("Mask Texture", 2D) = "white" {}
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Cull Off
            ZTest Always
            ZWrite Off
            Blend One One

            HLSLPROGRAM

            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 worldPos : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
            };

            TEXTURE2D(_BrushTexture);
            SAMPLER(sampler_BrushTexture);

            TEXTURE2D(_MaskTexture);
            SAMPLER(sampler_MaskTexture);

            CBUFFER_START(UnityPerMaterial)
                float _BrushScale;
                float _BrushDepth;
                float _BrushStrength;
                float3 _BrushPosition; 
                float4 _PaintingColor;
                float3 _PaintDirection; 
                float4 _ToolDirection;
                float _AngleTolerance;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;

                OUT.worldPos = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                
                float2 uvClipSpace = IN.uv * 2.0 - 1.0;
                #if UNITY_UV_STARTS_AT_TOP
                uvClipSpace.y = -uvClipSpace.y;
                #endif
                
                OUT.positionHCS = float4(uvClipSpace, 0.0, 1.0);
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 GetBrushUV(float3 worldPos)
            {
                float3 offset = worldPos - _BrushPosition;

                float3 paintDir = length(_PaintDirection) > 0.0001 ? normalize(_PaintDirection) : float3(0.0, 1.0, 0.0);
                float3 toolDir = length(_ToolDirection.xyz) > 0.0001 ? normalize(_ToolDirection.xyz) : float3(0.0, 1.0, 0.0);
                float3 rawCross = cross(paintDir, toolDir);
                if (dot(rawCross, rawCross) < 1e-5)
                {
                    float3 fallbackAxis = abs(paintDir.y) < 0.9 ? float3(0.0, 1.0, 0.0) : float3(1.0, 0.0, 0.0);
                    rawCross = cross(paintDir, fallbackAxis);
                }
                float3 tangent = normalize(rawCross);
                float3 bitangent = cross(paintDir, tangent);

                float2 planarUV;
                planarUV.x = dot(offset, tangent);
                planarUV.y = dot(offset, bitangent);

                planarUV /= max(_BrushScale, 0.0001);
                float2 brushUV = planarUV + 0.5;

                float isInsideBrushX = step(0.0, brushUV.x) * step(brushUV.x, 1.0);
                float isInsideBrushY = step(0.0, brushUV.y) * step(brushUV.y, 1.0);
                float isInside = isInsideBrushX * isInsideBrushY;

                float depth = abs(dot(offset, paintDir));
                float depthFade = 1.0 - smoothstep(_BrushDepth * 0.6, _BrushDepth, depth);

                half brushAlpha = SAMPLE_TEXTURE2D_LOD(_BrushTexture, sampler_BrushTexture, saturate(brushUV), 0).r;

                brushAlpha *= isInside * depthFade * _BrushStrength;

                return _PaintingColor * brushAlpha;
            }
            
            half4 frag(Varyings IN) : SV_Target
            {
                half maskValue = SAMPLE_TEXTURE2D_LOD(_MaskTexture, sampler_MaskTexture, IN.uv, 0).g;
                
                float canPaint = step(0.05, maskValue); 
                
                half4 brush = GetBrushUV(IN.worldPos);
                float3 normalWS = dot(IN.normalWS, IN.normalWS) > 1e-6 ? normalize(IN.normalWS) : float3(0.0, 1.0, 0.0);
                float3 paintDir = length(_PaintDirection) > 0.0001 ? normalize(_PaintDirection) : float3(0.0, 1.0, 0.0);
                float d = dot(normalWS, paintDir);
                // Keep 90-degree / perpendicular faces (d <= 0.02) at 0 so brushing steep edges never projects down flat faces.
                float facingStrength = smoothstep(_AngleTolerance - 0.10, _AngleTolerance + 0.12, d);

                // Keep visual clean mask (.r) ungated at the 0.05 contour so bilinear filtering
                // never blends unpaintable black background into active mask edges during hints,
                // while keeping progress (.g, read by ProgressCalculator.compute) gated by canPaint.
                half4 painted = brush * facingStrength;
                return half4(painted.r, painted.g * canPaint, painted.b * canPaint, painted.a * canPaint);
            }
            
            ENDHLSL
        }
    }
}