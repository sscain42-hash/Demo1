Shader "Custom/URP/SlashDirectionalStreakRefraction"
{
    Properties
    {
        [Header(Directional Streak UV)]
        _StreakNoiseMap ("Streak Noise Map", 2D) = "gray" {}
        // X nhỏ = kéo dài vệt theo chiều quét; Y lớn = chia nhiều tia/sọc mảnh
        _StreakTiling ("Streak Tiling (X along, Y across)", Vector) = (0.3, 14.0, 0, 0)
        _StreakScroll ("Streak Scroll Speed (X along, Y across)", Vector) = (-3.5, 0.0, 0, 0)
        _StreakThreshold ("Streak Sharpness Threshold", Range(0.0, 0.9)) = 0.45

        [Header(Refraction Along Slash)]
        _RefractionStrength ("Refraction Strength", Range(0.0, 0.2)) = 0.05
        // X = độ lệch theo hướng quét kiếm, Y = độ lệch ngang mép kiếm
        _RefractionAxisBias ("Refraction Axis Bias (XY)", Vector) = (1.0, 0.25, 0, 0)

        [Header(Leading Edge And Tint)]
        [HDR] _EdgeColor ("Leading Edge HDR Color", Color) = (1.6, 2.2, 3.2, 1.0)
        _EdgeWidth ("Leading Edge Width", Range(0.01, 0.35)) = 0.05
        _EdgeIntensity ("Leading Edge Intensity", Range(0.0, 10.0)) = 3.5
        _TintColor ("Trail Tint", Color) = (0.7, 0.85, 1.0, 0.2)
        _MasterAlpha ("Master Alpha", Range(0.0, 1.0)) = 1.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+100"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "SlashDirectionalStreakPass"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half2  uv         : TEXCOORD0;
                half4  color      : COLOR;
                float4 screenPos  : TEXCOORD1;
            };

            TEXTURE2D(_StreakNoiseMap);
            SAMPLER(sampler_StreakNoiseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _StreakNoiseMap_ST;
                half2  _StreakTiling;
                half2  _StreakScroll;
                half   _StreakThreshold;
                half   _RefractionStrength;
                half2  _RefractionAxisBias;
                half4  _EdgeColor;
                half   _EdgeWidth;
                half   _EdgeIntensity;
                half4  _TintColor;
                half   _MasterAlpha;
            CBUFFER_END

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = posInputs.positionCS;
                output.uv = TRANSFORM_TEX(input.uv, _StreakNoiseMap);
                output.color = input.color;
                output.screenPos = ComputeScreenPos(posInputs.positionCS);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                // Quy ước mesh trail: uv.x chạy dọc theo cung chém, uv.y chạy từ mép trong (0) ra mép ngoài (1)
                half alongSlash = saturate(input.uv.x);
                half acrossWidth = saturate(input.uv.y);

                // Kéo dài UV theo trục chém để tạo các vệt dài thay vì nhiễu hạt tròn
                half2 streakUV = half2(
                    alongSlash * _StreakTiling.x + _Time.y * _StreakScroll.x,
                    acrossWidth * _StreakTiling.y + _Time.y * _StreakScroll.y
                );

                half rawStreak = SAMPLE_TEXTURE2D(_StreakNoiseMap, sampler_StreakNoiseMap, streakUV).r;
                half streakMask = smoothstep(_StreakThreshold, 1.0h, rawStreak);

                // Tắt dần về phía đuôi đường chém để vệt có hướng rõ ràng
                half tipFade = alongSlash * alongSlash;
                half widthFeather = saturate(acrossWidth * (1.0h - acrossWidth) * 4.0h);

                // Biến dạng khúc xạ có định hướng theo vệt sọc
                half signedStreak = (streakMask * 2.0h - 1.0h) * tipFade;
                float2 screenUV = input.screenPos.xy / max(input.screenPos.w, 1e-5);
                float2 screenOffset = (float2)_RefractionAxisBias * ((float)signedStreak * (float)_RefractionStrength);
                half3 sceneCol = SampleSceneColor(saturate(screenUV + screenOffset));

                // Viền sáng sắc nét chạy dọc mép ngoài của vệt chém
                half edgeMask = smoothstep(1.0h - _EdgeWidth, 1.0h, acrossWidth) * tipFade;

                half3 colorOut = lerp(sceneCol, sceneCol * _TintColor.rgb, _TintColor.a * tipFade);
                colorOut += _EdgeColor.rgb * (edgeMask * _EdgeIntensity + streakMask * tipFade * widthFeather * 0.6h);

                half alphaOut = saturate((edgeMask + streakMask * tipFade * 0.55h + _TintColor.a * tipFade * 0.25h) * widthFeather * input.color.a * _MasterAlpha);

                return half4(colorOut, alphaOut);
            }
            ENDHLSL
        }
    }
}