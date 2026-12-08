Shader "Demo1/VFX/Sword Trail (URP)"
{
    Properties
    {
        [HDR] _BaseColor ("Color", Color) = (0.3, 0.7, 1, 1)
        _BaseMap ("Trail Texture (A = streaks)", 2D) = "white" {}
        _Intensity ("Intensity (HDR, cần Bloom)", Range(0, 10)) = 2
        _WidthPower ("Width Fade Power (0 = off)", Range(0, 8)) = 1
        _ScrollSpeed ("Texture Scroll Speed", Range(-5, 5)) = 0

        [Header(Dissolve)]
        _DissolveTex ("Dissolve Noise", 2D) = "white" {}
        _Dissolve ("Max Dissolve (script ghi đè)", Range(0, 1)) = 0
        _EdgeWidth ("Edge Width", Range(0.001, 0.5)) = 0.1
        [HDR] _EdgeColor ("Edge Color", Color) = (1, 1, 1, 1)

        [Header(Blending)]
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src Blend", Float) = 5   // SrcAlpha
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend", Float) = 1   // One = additive, 10 = alpha blend
    }

    // ===================== URP (Unity 6) =====================
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }

        Pass
        {
            Name "Unlit"
            Tags { "LightMode"="UniversalForward" }

            Blend [_SrcBlend] [_DstBlend]
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);      SAMPLER(sampler_BaseMap);
            TEXTURE2D(_DissolveTex);  SAMPLER(sampler_DissolveTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _DissolveTex_ST;
                half4  _BaseColor;
                half4  _EdgeColor;
                half   _Intensity;
                half   _WidthPower;
                half   _ScrollSpeed;
                half   _Dissolve;
                half   _EdgeWidth;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;   // x = tuổi (0 mới -> 1 cũ), y = ngang (0 = A, 1 = B)
                half4  color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 uvTex = TRANSFORM_TEX(IN.uv, _BaseMap);
                uvTex.x += _Time.y * _ScrollSpeed;
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uvTex);
                half noise = SAMPLE_TEXTURE2D(_DissolveTex, sampler_DissolveTex, TRANSFORM_TEX(IN.uv, _DissolveTex)).r;

                // dissolve tăng dần theo tuổi của section
                half threshold = saturate(_Dissolve * IN.uv.x);
                clip(noise - threshold);
                half edge = threshold > 0.0001h ? 1.0h - saturate((noise - threshold) / max(_EdgeWidth, 0.0001h)) : 0.0h;

                half4 col = tex * _BaseColor * IN.color;
                col.rgb *= _Intensity;
                if (_WidthPower > 0.001h) col.a *= pow(saturate(IN.uv.y), _WidthPower);
                col.rgb += _EdgeColor.rgb * edge * col.a;
                return col;
            }
            ENDHLSL
        }
    }

    // ===================== Built-in RP (dự phòng) =====================
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "IgnoreProjector"="True" }

        Pass
        {
            Blend [_SrcBlend] [_DstBlend]
            ZWrite Off
            Cull Off

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _BaseMap;      float4 _BaseMap_ST;
            sampler2D _DissolveTex;  float4 _DissolveTex_ST;
            fixed4 _BaseColor;
            fixed4 _EdgeColor;
            half _Intensity, _WidthPower, _ScrollSpeed, _Dissolve, _EdgeWidth;

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct v2f     { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 uvTex = TRANSFORM_TEX(i.uv, _BaseMap);
                uvTex.x += _Time.y * _ScrollSpeed;
                fixed4 tex = tex2D(_BaseMap, uvTex);
                fixed noise = tex2D(_DissolveTex, TRANSFORM_TEX(i.uv, _DissolveTex)).r;

                half threshold = saturate(_Dissolve * i.uv.x);
                clip(noise - threshold);
                half edge = threshold > 0.0001 ? 1.0 - saturate((noise - threshold) / max(_EdgeWidth, 0.0001)) : 0.0;

                fixed4 col = tex * _BaseColor * i.color;
                col.rgb *= _Intensity;
                if (_WidthPower > 0.001) col.a *= pow(saturate(i.uv.y), _WidthPower);
                col.rgb += _EdgeColor.rgb * edge * col.a;
                return col;
            }
            ENDCG
        }
    }
    FallBack Off
}
