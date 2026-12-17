Shader "Custom/URP_TimeRainbowEmission"
{
    Properties
    {
        _ColorSpeed ("Color Speed", Range(0.1, 10)) = 1

        _EmissionPower ("Emission Power", Range(0, 10)) = 3
        _EmissionSpeed ("Emission Speed", Range(0.1, 10)) = 1
        _EmissionMin ("Emission Minimum", Range(0, 1)) = 0.1
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
        }

        Pass
        {
            Name "ForwardUnlit"

            Tags
            {
                "LightMode" = "UniversalForward"
            }

            HLSLPROGRAM

            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _ColorSpeed;
                float _EmissionPower;
                float _EmissionSpeed;
                float _EmissionMin;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;

                OUT.positionHCS =
                    TransformObjectToHClip(IN.positionOS.xyz);

                return OUT;
            }

            // =================================
            // 七色のグラデーション
            // =================================

            float3 GetRainbowColor(float time)
            {
                // 7色を順番にループ
                float phase = fmod(time, 7.0);

                float index = floor(phase);
                float t = frac(phase);

                float3 color;

                // 赤 → 橙
                if (index < 1.0)
                {
                    color = lerp(
                        float3(1, 0, 0),
                        float3(1, 0.5, 0),
                        t
                    );
                }
                // 橙 → 黄
                else if (index < 2.0)
                {
                    color = lerp(
                        float3(1, 0.5, 0),
                        float3(1, 1, 0),
                        t
                    );
                }
                // 黄 → 緑
                else if (index < 3.0)
                {
                    color = lerp(
                        float3(1, 1, 0),
                        float3(0, 1, 0),
                        t
                    );
                }
                // 緑 → 青
                else if (index < 4.0)
                {
                    color = lerp(
                        float3(0, 1, 0),
                        float3(0, 0, 1),
                        t
                    );
                }
                // 青 → 藍
                else if (index < 5.0)
                {
                    color = lerp(
                        float3(0, 0, 1),
                        float3(0.29, 0, 0.51),
                        t
                    );
                }
                // 藍 → 紫
                else if (index < 6.0)
                {
                    color = lerp(
                        float3(0.29, 0, 0.51),
                        float3(0.58, 0, 0.83),
                        t
                    );
                }
                // 紫 → 赤
                else
                {
                    color = lerp(
                        float3(0.58, 0, 0.83),
                        float3(1, 0, 0),
                        t
                    );
                }

                return color;
            }

            // =================================
            // Fragment
            // =================================

            half4 frag(Varyings IN) : SV_Target
            {
                // 七色の変化
                float time = _Time.y * _ColorSpeed;

                float3 color = GetRainbowColor(time);

                // 発光度のPulse
                float pulse = 0.5 + 0.5 *
                    sin(_Time.y * _EmissionSpeed * 6.2831853);

                float emission = lerp(
                    _EmissionMin,
                    1.0,
                    pulse
                ) * _EmissionPower;

                // 最終カラー
                return half4(color * emission, 1.0);
            }

            ENDHLSL
        }
    }
}