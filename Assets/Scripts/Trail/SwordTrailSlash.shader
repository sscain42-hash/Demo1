// Sword slash trail: viền trắng HDR nhỏ dần theo chiều dài trail + thân trail
// méo hình (screen-space distortion) lấy màu từ _CameraOpaqueTexture.
//
// UV do ProceduralSwordTrail sinh ra:
//   uv.x = 0 ở đuôi trail (cũ nhất) -> 1 ở mép dẫn (mới nhất, sát lưỡi kiếm)
//   uv.y = 0 ở base -> 1 ở tip
//   COLOR.a = alpha theo tuổi sample (fade) do component ghi.
//
// Lưu ý: distortion cần bật "Opaque Texture" trong URP Asset (PC_RPAsset đã bật).
// Nếu tắt, set _UseSceneColor = 0 để thân trail dùng tint phẳng thay vì đen.
Shader "Demo1/VFX/Sword Trail Slash (URP)"
{
    Properties
    {
        [Header(Body Refraction)]
        [HDR] _BodyTint ("Body Tint (HDR)", Color) = (0.78, 0.92, 1.0, 1)
        _BodyOpacity ("Body Opacity", Range(0, 1)) = 0.85
        _BodyIntensity ("Body Intensity", Range(0, 6)) = 1
        _BodyCenterPower ("Body Falloff To Edges", Range(0.2, 6)) = 1
        [Toggle] _UseSceneColor ("Use Scene Color (needs Opaque Texture)", Float) = 1
        _DistortionStrength ("Distortion Strength", Range(0, 0.08)) = 0.02
        _DistortionTiling ("Distortion Tiling (X along, Y across)", Vector) = (0.45, 3, 0, 0)
        _DistortionScroll ("Distortion Scroll", Range(-6, 6)) = 1.2
        [Toggle] _UseProcNoise ("Use Procedural Noise", Float) = 1
        _NoiseAmount ("Noise Amount", Range(0, 2)) = 0.7
        _NoiseScale ("Procedural Noise Scale", Range(0, 60)) = 12
        _NoiseSpeed ("Procedural Noise Speed", Range(0, 6)) = 2
        _DistortionTex ("Distortion Noise (RG)", 2D) = "gray" {}

        [Header(White Rim Taper)]
        [HDR] _RimColor ("Rim Color (HDR)", Color) = (2.5, 2.7, 3.1, 1)
        _RimIntensity ("Rim Intensity", Range(0, 10)) = 1.6
        _RimWidth ("Rim Width (Leading Edge)", Range(0.005, 0.5)) = 0.18
        _RimWidthEnd ("Rim Width (Trail Tail)", Range(0, 0.5)) = 0.01
        _RimTaper ("Rim Taper Curve", Range(0.2, 4)) = 1.1
        _RimSharpness ("Rim Sharpness", Range(0.5, 8)) = 2.2
        _RimTailFade ("Rim Opacity At Tail", Range(0, 1)) = 0.15

        [Header(Dissolve)]
        _DissolveTex ("Dissolve Noise", 2D) = "white" {}
        _Dissolve ("Max Dissolve (script)", Range(0, 1)) = 0
        _EdgeWidth ("Dissolve Edge Width", Range(0.001, 0.5)) = 0.1
        [HDR] _EdgeColor ("Dissolve Edge Color", Color) = (1, 1, 1, 1)

        [Header(Rendering)]
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 0
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src Blend", Float) = 5   // SrcAlpha
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend", Float) = 10  // OneMinusSrcAlpha
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }

            Blend [_SrcBlend] [_DstBlend]
            ZWrite Off
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            TEXTURE2D(_DistortionTex);  SAMPLER(sampler_DistortionTex);
            TEXTURE2D(_DissolveTex);    SAMPLER(sampler_DissolveTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _DistortionTex_ST;
                float4 _DissolveTex_ST;
                float4 _DistortionTiling;
                half4  _BodyTint;
                half4  _RimColor;
                half4  _EdgeColor;
                half   _BodyOpacity;
                half   _BodyIntensity;
                half   _BodyCenterPower;
                float  _UseSceneColor;
                half   _DistortionStrength;
                half   _DistortionScroll;
                float  _UseProcNoise;
                half   _NoiseAmount;
                half   _NoiseScale;
                half   _NoiseSpeed;
                half   _RimIntensity;
                half   _RimWidth;
                half   _RimWidthEnd;
                half   _RimTaper;
                half   _RimSharpness;
                half   _RimTailFade;
                half   _Dissolve;
                half   _EdgeWidth;
                float  _Cull;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;   // x = 0 tail -> 1 leading edge, y = 0 base -> 1 tip
                half4  color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float4 screenPos  : TEXCOORD1;
                half4  color      : COLOR;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInput = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionCS = posInput.positionCS;
                OUT.screenPos = ComputeScreenPos(posInput.positionCS);
                OUT.uv = IN.uv;
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN, bool isFront : SV_IsFrontFace) : SV_Target
            {
                float2 uv = IN.uv;
                half4 vcol = IN.color;

                // ---------------- Dissolve (giữ tương thích preset cũ) ----------------
                half noise = SAMPLE_TEXTURE2D(_DissolveTex, sampler_DissolveTex,
                                              TRANSFORM_TEX(uv, _DissolveTex)).r;
                half threshold = saturate(_Dissolve * uv.x);
                clip(noise - threshold);
                half dissolveEdge = threshold > 0.0001h
                    ? 1.0h - saturate((noise - threshold) / max(_EdgeWidth, 0.0001h))
                    : 0.0h;

                // ---------------- White rim, shrinks along trail length ----------------
                float d = abs(uv.y * 2.0 - 1.0);                  // 0 = center line, 1 = ribbon edge
                float lengthT = saturate(uv.x);                   // 0 = tail, 1 = leading edge (at blade)
                float taper = pow(lengthT, _RimTaper);

                float rimWidth = lerp(_RimWidthEnd, _RimWidth, taper);
                float band = saturate((d - (1.0 - rimWidth)) / max(rimWidth, 1e-4));
                half rim = pow(saturate(band), _RimSharpness);
                rim *= lerp(_RimTailFade, 1.0, taper) * vcol.a;

                // ---------------- Body (inside the rim) ----------------
                half bodyMask = saturate(1.0h - rim) * pow(saturate(1.0 - d), _BodyCenterPower);
                bodyMask *= vcol.a;

                // ---------------- Screen-space distortion ----------------
                float2 noiseOffset;
                if (_UseProcNoise > 0.5)
                {
                    float2 nUV = float2(uv.x * _DistortionTiling.x, uv.y * _DistortionTiling.y)
                               + float2(_Time.y * _DistortionScroll, 0.0);
                    noiseOffset = float2(
                        sin(nUV.x * _NoiseScale + sin(nUV.y * 2.1)),
                        cos(nUV.y * _NoiseScale * 0.73 + cos(nUV.x * 1.7))
                    ) * (_NoiseAmount * 0.5);
                }
                else
                {
                    float2 tUV = uv * _DistortionTiling.xy + float2(_Time.y * _DistortionScroll, 0.0);
                    noiseOffset = (SAMPLE_TEXTURE2D(_DistortionTex, sampler_DistortionTex, tUV).rg
                                   * 2.0 - 1.0) * _NoiseAmount;
                }

                float2 screenUV = IN.screenPos.xy / max(IN.screenPos.w, 1e-4);
                float2 offset = noiseOffset * _DistortionStrength * bodyMask;
                if (!isFront) offset = -offset;

                // Bỏ distortion sát biên màn hình để tránh vệt streak
                float2 edgeFade = smoothstep(0.0, 0.04, screenUV) * smoothstep(0.0, 0.04, 1.0 - screenUV);
                offset *= edgeFade.x * edgeFade.y;

                float2 sampleUV = clamp(screenUV + offset, 0.001, 0.999);
                half3 sceneColor = SampleSceneColor(sampleUV);
                // Không có Opaque Texture (vd: Mobile RP) thì dùng tint phẳng thay vì đen
                sceneColor = lerp(half3(1, 1, 1), sceneColor, saturate(_UseSceneColor));

                // ---------------- Composite ----------------
                half3 bodyRGB = sceneColor * _BodyTint.rgb * _BodyIntensity;
                half  bodyA   = saturate(_BodyOpacity) * bodyMask;

                half3 rimRGB = _RimColor.rgb * _RimIntensity;
                half  rimA   = saturate(rim * _RimColor.a);

                half3 rgb = lerp(bodyRGB, rimRGB, rimA);
                half  outA = saturate(bodyA + rimA);

                rgb += _EdgeColor.rgb * dissolveEdge * outA;

                return half4(rgb, outA);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
