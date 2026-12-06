Shader "Custom/MeadowGrass"
{
    Properties
    {
        _BaseMap ("Base Map", 2D) = "white" {}
        _BaseColor ("Base Color", Color) = (1,1,1,1)
        _Cutoff ("Cutoff", Range(0,1)) = 0.4
        _WindDir ("Wind Direction", Vector) = (0.8,0,0.6,0)
        _WindStrength ("Wind Strength", Float) = 0.14
        _WindSpeed ("Wind Speed", Float) = 1.8
        _WindScale ("Wind Scale", Float) = 0.6
        _GustStrength ("Gust Strength", Float) = 0.5
        _GustSpeed ("Gust Speed", Float) = 0.9
        _GustScale ("Gust Scale", Float) = 0.12
        _CalmFraction ("Calm Fraction", Range(0,1)) = 0.35
        _TintStrength ("Tint Strength", Float) = 0.2
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="AlphaTest" "RenderType"="TransparentCutout" }
        LOD 100

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _SHADOWS_SOFT
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/GlobalIllumination.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _BaseColor;
                float _Cutoff;
                float4 _WindDir;
                float _WindStrength;
                float _WindSpeed;
                float _WindScale;
                float _GustStrength;
                float _GustSpeed;
                float _GustScale;
                float _CalmFraction;
                float _TintStrength;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                float4 color : TEXCOORD3;
                float fogCoord : TEXCOORD4;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float h = input.uv.y;
                float mobility = input.color.a; // per-tuft wind response baked in vertex color alpha

                float2 wdir = normalize(_WindDir.xz + float2(1e-4, 0));
                float2 perp = float2(-wdir.y, wdir.x);
                float along = dot(positionWS.xz, wdir);
                float phase = along * _WindScale + _Time.y * _WindSpeed;

                // --- multi-layer sine sway (organic, less stiff) ---
                float s1 = sin(phase);
                float s2 = sin(phase * 2.63 + 1.31);
                float s3 = sin(phase * 0.47 - _Time.y * 0.6 + positionWS.x * 0.05 + positionWS.z * 0.04);
                float s4 = sin(_Time.y * 0.9 + along * 0.22);
                float sway = s1 * 0.40 + s2 * 0.28 + s3 * 0.20 + s4 * 0.12; // -1..1

                // --- drifting gust mask: only patches of the field get gusts ---
                float2 gxz = positionWS.xz;
                float m1 = sin(gxz.x * 0.11 + _Time.y * 0.30) * sin(gxz.y * 0.14 - _Time.y * 0.21);
                float m2 = sin(gxz.x * 0.037 - _Time.y * 0.13 + 2.1) * sin((gxz.x + gxz.y) * 0.052 + _Time.y * 0.09);
                float mask = smoothstep(-0.2, 0.6, m1 * 0.65 + m2 * 0.35);

                // --- travelling gust wave along wind dir ---
                float gp = along * _GustScale - _Time.y * _GustSpeed;
                float gust = pow(saturate(sin(gp) * 0.5 + 0.5), 3.0);

                // --- small fast flutter ---
                float flut = sin(_Time.y * 3.7 + phase * 2.3 + positionWS.x * 0.8 + positionWS.z * 0.6);

                // bend direction slowly wanders (perpendicular wobble)
                float2 bendDir = normalize(wdir + perp * sin(_Time.y * 0.8 + along * 0.35) * 0.35);

                // response: gusts & flutter only inside moving patches; every tuft scaled by its mobility
                float patch = lerp(_CalmFraction, 1.0, mask);
                float response = mobility * patch;
                float bend = (sway * 0.55 + gust * mask * 1.8 + flut * 0.25 * mask) * _WindStrength * response;
                float hb = h * h * 0.6 + h * 0.4; // tips bend more
                float3 offset = float3(bendDir.x, 0, bendDir.y) * bend * hb;
                offset.x += flut * _WindStrength * 0.15 * response * hb;
                offset.z += cos(_Time.y * 1.7 + along * 0.9) * _WindStrength * 0.2 * response * hb;
                positionWS += offset;

                output.positionWS = positionWS;
                output.positionCS = TransformWorldToHClip(positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.color = input.color;
                output.fogCoord = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                half4 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                clip(albedo.a - _Cutoff);

                float3 N = normalize(input.normalWS);
                Light mainLight = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                float ndl = dot(N, mainLight.direction);
                float dif = saturate(ndl * 0.5 + 0.5);
                float3 ambient = SampleSH(N);

                float3 tint = lerp(float3(1,1,1), input.color.rgb, _TintStrength);
                float3 col = albedo.rgb * _BaseColor.rgb * tint * (mainLight.color * dif * mainLight.shadowAttenuation + ambient);
                col = MixFog(col, input.fogCoord);
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
