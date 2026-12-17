// 24cu0312 久場洸太
Shader "Audience/Rear Billboard"
{
    Properties
    {
        _MainTex ("Audience Image", 2D) = "white" {}
        _Cutoff ("Alpha Cutoff", Range(0, 1)) = 0.5
        _CardSize ("Card Size", Vector) = (0.85, 1.75, 0, 0)
        _PatternCount ("Pattern Count", Float) = 1
        _UseCaptureKey ("Use Capture Key", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
        Cull Off
        ZWrite On
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float _Cutoff;
                float4 _CardSize;
                float _PatternCount;
                float _UseCaptureKey;
            CBUFFER_END

            struct Attributes
            {
                float4 position : POSITION;
                float2 uv : TEXCOORD0;
                float2 pattern : TEXCOORD1;
            };
            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
            };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 center = TransformObjectToWorld(input.position.xyz);
                float3 direction = GetWorldSpaceViewDir(center);
                float2 horizontal = direction.xz;
                float lengthSquared = dot(horizontal, horizontal);
                float2 right = lengthSquared > 0.0001
                    ? float2(horizontal.y, -horizontal.x) * rsqrt(lengthSquared)
                    : float2(1, 0);
                float2 offset = (input.uv - 0.5) * _CardSize.xy;
                float3 position = center + float3(right.x * offset.x, offset.y, right.y * offset.x);
                output.position = TransformWorldToHClip(position);
                output.uv = float2((input.uv.x + input.pattern.x) / _PatternCount, input.uv.y);
                return output;
            }
            // 黒背景と、撮影したペンライトの薄い発光を区別する輝度の下限。
            static const half ECaptureBackgroundThreshold = 0.006h;

            half4 Frag(Varyings input) : SV_Target
            {
                half4 color = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                // 撮影映像の背景はRGBで判定し、RenderTextureのアルファに依存しない。
                if (_UseCaptureKey > 0.5)
                {
                    // ピンクや青の発光も、最も明るい色成分で背景から分離する。
                    half peakChannel = max(color.r, max(color.g, color.b));
                    clip(peakChannel - ECaptureBackgroundThreshold);
                }
                else
                {
                    clip(color.a - _Cutoff);
                }
                return half4(color.rgb, 1.0);
            }
            ENDHLSL
        }
    }
}
