// Bau troi dem giao thua cho map ket thuc (07_Ending): chuyen mau chan troi -> dinh troi, sao lap lanh,
// trang + quang sang, may troi cham, quang sang am o chan troi (den long / phao hoa).
// Ve hoan toan bang code, khong can anh skybox. Khong co thuoc tinh _Exposure nen DayNightLighting de yen.
// EndingSky.cs doi thong so theo tung ket thuc (A / B / C) luc chieu.
Shader "TetIsHome/NightSky"
{
    Properties
    {
        _ZenithColor ("Dinh troi", Color) = (0.012, 0.035, 0.13, 1)
        _HorizonColor ("Chan troi", Color) = (0.06, 0.13, 0.32, 1)
        _GroundColor ("Duoi chan troi", Color) = (0.01, 0.012, 0.02, 1)
        _GlowColor ("Quang sang chan troi", Color) = (0.6, 0.4, 0.3, 1)
        _GlowStrength ("Do sang quang chan troi", Range(0, 2)) = 0.05
        _StarDensity ("Mat do sao", Range(0, 1)) = 0.35
        _StarBrightness ("Do sang sao", Range(0, 4)) = 1.2
        _TwinkleSpeed ("Toc do lap lanh", Range(0, 10)) = 2.5
        _MoonDir ("Huong trang", Vector) = (0.4, 0.35, 0.85, 0)
        _MoonColor ("Mau trang", Color) = (1, 0.96, 0.85, 1)
        _MoonSize ("Kich thuoc trang (radian)", Range(0.005, 0.1)) = 0.03
        _MoonBrightness ("Do sang trang", Range(0, 4)) = 1.6
        _CloudColor ("Mau may", Color) = (0.06, 0.10, 0.20, 1)
        _CloudCover ("Do phu may", Range(0, 1)) = 0.3
        _CloudScale ("Co may", Range(0.1, 4)) = 1.2
        _CloudSpeed ("Toc do may", Range(0, 0.2)) = 0.015
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ZenithColor;
                half4 _HorizonColor;
                half4 _GroundColor;
                half4 _GlowColor;
                half _GlowStrength;
                half _StarDensity;
                half _StarBrightness;
                half _TwinkleSpeed;
                float4 _MoonDir;
                half4 _MoonColor;
                half _MoonSize;
                half _MoonBrightness;
                half4 _CloudColor;
                half _CloudCover;
                half _CloudScale;
                half _CloudSpeed;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 dir : TEXCOORD0;
            };

            Varyings vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.dir = input.positionOS.xyz;
                return o;
            }

            float Hash12(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            float Hash13(float3 p3)
            {
                p3 = frac(p3 * 0.1031);
                p3 += dot(p3, p3.zyx + 31.32);
                return frac((p3.x + p3.y) * p3.z);
            }

            float3 Hash33(float3 p3)
            {
                p3 = frac(p3 * float3(0.1031, 0.1030, 0.0973));
                p3 += dot(p3, p3.yxz + 33.33);
                return frac((p3.xxy + p3.yxx) * p3.zyx);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = Hash12(i);
                float b = Hash12(i + float2(1, 0));
                float c = Hash12(i + float2(0, 1));
                float d = Hash12(i + float2(1, 1));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            float Fbm(float2 p)
            {
                float sum = 0.0;
                float amp = 0.5;
                for (int k = 0; k < 5; k++)
                {
                    sum += ValueNoise(p) * amp;
                    p = p * 2.03 + float2(17.1, 9.7);
                    amp *= 0.5;
                }
                return sum;
            }

            // Mot lop sao: chia huong nhin thanh o luoi 3D, moi o co toi da mot ngoi sao o vi tri ngau nhien
            float StarLayer(float3 d, float scale, float density, float radius)
            {
                float3 p = d * scale;
                float3 cell = floor(p);
                float h = Hash13(cell);
                if (h < 1.0 - density)
                    return 0.0;
                float3 pos = Hash33(cell) * 0.6 + 0.2;
                float dist = length(frac(p) - pos);
                float core = smoothstep(radius, 0.0, dist);
                float bright = 0.35 + 0.65 * frac(h * 13.7);
                float twinkle = 0.65 + 0.35 * sin(_Time.y * _TwinkleSpeed * (0.6 + frac(h * 7.3) * 1.6) + h * 60.0);
                return core * bright * twinkle;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 d = normalize(input.dir);
                float up = d.y;

                // Nen: chan troi -> dinh troi; duoi chan troi toi dan
                float t = saturate(up);
                float3 col = lerp(_HorizonColor.rgb, _ZenithColor.rgb, pow(t, 0.45));
                col = lerp(col, _GroundColor.rgb, saturate(-up * 4.0));

                // Quang sang am o chan troi (den long, phao hoa cua lang)
                col += _GlowColor.rgb * _GlowStrength * exp(-abs(up) * 9.0);

                // Sao: hai lop (nho day + to thua), mo dan ve chan troi
                float horizonFade = smoothstep(0.02, 0.3, up);
                float stars = StarLayer(d, 120.0, _StarDensity, 0.16) + 1.6 * StarLayer(d, 45.0, _StarDensity * 0.35, 0.07);
                float3 starCol = stars * _StarBrightness * horizonFade * float3(0.9, 0.95, 1.0);

                // Trang: dia sang co van mo + quang
                float3 md = normalize(_MoonDir.xyz);
                float c = dot(d, md);
                float disc = smoothstep(cos(_MoonSize), cos(_MoonSize * 0.8), c);
                float3 local = d - md * c;
                float mottle = 0.82 + 0.18 * ValueNoise(local.xz * 160.0 + local.y * 90.0);
                float halo = pow(saturate(c), 900.0) * 0.5 + pow(saturate(c), 70.0) * 0.12;
                float aboveHorizon = smoothstep(-0.02, 0.02, md.y);
                float3 moonCol = _MoonColor.rgb * _MoonBrightness * (disc * mottle + halo) * aboveHorizon;

                // May: chieu len mat phang tren cao, troi cham; vien may duoc trang chieu sang
                float3 sky = col + starCol * (1.0 - disc) + moonCol;
                if (up > 0.0)
                {
                    float2 uv = d.xz / (up + 0.18) * _CloudScale + _Time.y * _CloudSpeed * float2(1.0, 0.35);
                    float n = Fbm(uv);
                    float cover = smoothstep(1.0 - _CloudCover, 1.0 - _CloudCover + 0.35, n) * smoothstep(0.0, 0.18, up);
                    float3 cloud = _CloudColor.rgb + _MoonColor.rgb * halo * 1.5 + _GlowColor.rgb * _GlowStrength * 0.25 * exp(-up * 5.0);
                    sky = lerp(sky, cloud, cover * 0.92);
                }

                return half4(sky, 1.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
