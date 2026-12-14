Shader "TetIsHome/House Cleaning Grime"
{
    Properties
    {
        _BaseMap("Existing dirt detail", 2D) = "white" {}
        _BaseColor("Grime tint", Color) = (0.36, 0.28, 0.16, 0.78)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Name "Grime"
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _BaseColor;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }
            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x),
                    lerp(Hash(i + float2(0, 1)), Hash(i + 1), f.x), f.y);
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float2 p = input.uv * 2.0 - 1.0;
                float edge = 0.63 + Noise(p * 7.0 + 3.0) * 0.18 + Noise(p * 17.0) * 0.05;
                float coverage = 1.0 - smoothstep(edge - 0.035, edge + 0.025, length(p));
                half3 detail = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, TRANSFORM_TEX(input.uv, _BaseMap)).rgb;
                float grain = lerp(0.52, 1.0, Noise(p * 34.0));
                half3 color = _BaseColor.rgb * lerp(0.72, 1.0, saturate(dot(detail, half3(0.3, 0.59, 0.11)) * 2.0));
                return half4(color, coverage * grain * _BaseColor.a);
            }
            ENDHLSL
        }
    }
}
