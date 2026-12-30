Shader "GameTycoon/Prompt12Terrain"
{
    Properties
    {
        _GrassMap ("Grass Albedo", 2D) = "white" {}
        _GrassNormal ("Grass Normal", 2D) = "bump" {}
        _DirtMap ("Dirt Albedo", 2D) = "white" {}
        _DirtNormal ("Dirt Normal", 2D) = "bump" {}
        _BeachMap ("Beach Sand Albedo", 2D) = "white" {}
        _BeachNormal ("Beach Sand Normal", 2D) = "bump" {}
        _DesertMap ("Desert Sand Albedo", 2D) = "white" {}
        _DesertNormal ("Desert Sand Normal", 2D) = "bump" {}
        _GravelMap ("Gravel Albedo", 2D) = "white" {}
        _GravelNormal ("Gravel Normal", 2D) = "bump" {}
        _CliffMap ("Cliff Rock Albedo", 2D) = "white" {}
        _CliffNormal ("Cliff Rock Normal", 2D) = "bump" {}
        _Tint ("Tint", Color) = (1,1,1,1)
        _Smoothness ("Smoothness", Range(0,1)) = 0.08
        _NormalScale ("Normal Scale", Range(0,2)) = 0.75
        _Tile ("Detail Tile (world units)", Float) = 26
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        LOD 300
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_GrassMap); SAMPLER(sampler_GrassMap);
            TEXTURE2D(_GrassNormal); SAMPLER(sampler_GrassNormal);
            TEXTURE2D(_DirtMap); SAMPLER(sampler_DirtMap);
            TEXTURE2D(_DirtNormal); SAMPLER(sampler_DirtNormal);
            TEXTURE2D(_BeachMap); SAMPLER(sampler_BeachMap);
            TEXTURE2D(_BeachNormal); SAMPLER(sampler_BeachNormal);
            TEXTURE2D(_DesertMap); SAMPLER(sampler_DesertMap);
            TEXTURE2D(_DesertNormal); SAMPLER(sampler_DesertNormal);
            TEXTURE2D(_GravelMap); SAMPLER(sampler_GravelMap);
            TEXTURE2D(_GravelNormal); SAMPLER(sampler_GravelNormal);
            TEXTURE2D(_CliffMap); SAMPLER(sampler_CliffMap);
            TEXTURE2D(_CliffNormal); SAMPLER(sampler_CliffNormal);

            CBUFFER_START(UnityPerMaterial)
                float4 _Tint;
                float _Smoothness;
                float _NormalScale;
                float _Tile;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float2 uv : TEXCOORD0;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float4 tangentWS : TEXCOORD2;
                half fogFactor : TEXCOORD3;
            };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs pos = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs nrm = GetVertexNormalInputs(IN.normalOS, IN.tangentOS);
                OUT.positionCS = pos.positionCS;
                OUT.positionWS = pos.positionWS;
                OUT.normalWS = nrm.normalWS;
                OUT.tangentWS = float4(nrm.tangentWS, IN.tangentOS.w * GetOddNegativeScale());
                OUT.fogFactor = ComputeFogFactor(pos.positionCS.z);
                return OUT;
            }

            float Hash(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), u.x),
                            lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), u.x), u.y);
            }
            float Fbm(float2 p)
            {
                return Noise(p) * 0.55 + Noise(p * 2.13 + 17.3) * 0.30
                     + Noise(p * 4.71 + 41.7) * 0.15;
            }

            // Bobot bioma sama seperti BiomeMexico (pusat 10 region).
            float4 BiomeWeights(float2 xz)
            {
                float4 w = 0;
                // desert x3 (utara), coast, fertile x2, sierra, coast x2, sierra
                float2 c[10] = { float2(-390,393), float2(0,393), float2(390,393),
                                 float2(-450,0), float2(-150,0), float2(150,0),
                                 float2(450,0), float2(-390,-393), float2(0,-393),
                                 float2(390,-393) };
                int b[10] = { 2,2,2,3,0,0,1,3,3,1 };
                [unroll] for (int i = 0; i < 10; i++)
                {
                    float2 d = xz - c[i];
                    float v = 1.0 / pow(1.0 + dot(d, d) / (235.0 * 235.0), 2.0);
                    if (b[i] == 0) w.x += v;
                    else if (b[i] == 1) w.y += v;
                    else if (b[i] == 2) w.z += v;
                    else w.w += v;
                }
                return w / max(0.0001, w.x + w.y + w.z + w.w);
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                float2 xz = IN.positionWS.xz;
                float h = IN.positionWS.y;
                float slope = 1.0 - saturate(normalize(IN.normalWS).y);

                // Domain warp agar batas lapisan organik, bukan kotak.
                float2 warp = float2(Fbm(xz * 0.006 + 3.1),
                                     Fbm(xz * 0.006 + 9.4)) - 0.5;
                float2 wxz = xz + warp * 90.0;
                float4 bio = BiomeWeights(wxz); // x subur y sierra z gurun w pesisir

                float nBig = Fbm(xz * 0.008);
                float nMid = Fbm(xz * 0.03 + 5.0);
                float nFine = Noise(xz * 0.11);

                // Jarak pantai + sungai (rumus sama dengan C#).
                float coastX = -552.0 + 26.0 * sin(xz.y * 0.0075)
                             + 16.0 * sin(xz.y * 0.019 + 1.7);
                float dCoast = xz.x - coastX;
                float riverN = 210.0 + sin(xz.x * 0.0067) * 15.0;
                float riverS = -210.0 + sin(xz.x * 0.006 + 2.0) * 15.0;
                float dRiver = min(abs(xz.y - riverN), abs(xz.y - riverS));

                // --- splat 6 layer: grass dirt beach desert gravel cliff
                float wGrass  = bio.x * 1.45 + bio.w * 0.90 + bio.y * 0.45;
                float wDirt   = bio.x * smoothstep(0.50, 0.78, nBig) * 0.85
                              + bio.y * 0.55 + bio.z * 0.18;
                float wBeach  = bio.w * smoothstep(70.0, 6.0, dCoast) * 1.6
                              + smoothstep(26.0, 10.0, dRiver) * 0.85
                              + smoothstep(1.2, -1.5, h) * 0.7;
                float wDesert = bio.z * 1.25 + bio.y * 0.12;
                float wGravel = smoothstep(0.62, 0.85, nMid) * 0.55
                              + bio.y * smoothstep(0.45, 0.8, nBig) * 0.6
                              + bio.z * smoothstep(0.6, 0.9, nFine) * 0.35;
                float wCliff  = smoothstep(0.10, 0.34, slope) * 2.2
                              + smoothstep(9.0, 20.0, h) * bio.y * 0.8;

                // Tepi sungai subur menghijau, dasar sungai lumpur.
                wGrass += smoothstep(42.0, 18.0, dRiver) * (bio.x + bio.w) * 0.5;
                wDirt  += smoothstep(14.0, 6.0, dRiver) * 0.8;

                float wSum = wGrass + wDirt + wBeach + wDesert + wGravel + wCliff;
                wGrass /= wSum; wDirt /= wSum; wBeach /= wSum;
                wDesert /= wSum; wGravel /= wSum; wCliff /= wSum;

                // UV dunia dua skala anti-pengulangan kasat mata.
                float2 uvA = xz / _Tile;
                float2 uvB = xz / (_Tile * 3.7) + 0.37;
                #define LAYER(MAP, NRM, W, TINT) \
                    if (W > 0.003) { \
                        half3 cA = SAMPLE_TEXTURE2D(MAP, sampler##MAP, uvA).rgb; \
                        half3 cB = SAMPLE_TEXTURE2D(MAP, sampler##MAP, uvB).rgb; \
                        albedo += lerp(cA, cB, 0.35) * (TINT) * W; \
                        normalTS += UnpackNormal(SAMPLE_TEXTURE2D(NRM, sampler##NRM, uvA)) * W; \
                    }
                half3 albedo = 0;
                half3 normalTS = 0;
                // Tint desaturasi tropis: hijau/kuning diturunkan.
                LAYER(_GrassMap, _GrassNormal, wGrass, half3(0.50, 0.82, 0.40))
                LAYER(_DirtMap, _DirtNormal, wDirt, half3(0.95, 0.88, 0.78))
                LAYER(_BeachMap, _BeachNormal, wBeach, half3(1.0, 0.97, 0.90))
                LAYER(_DesertMap, _DesertNormal, wDesert, half3(0.98, 0.90, 0.78))
                LAYER(_GravelMap, _GravelNormal, wGravel, half3(0.92, 0.90, 0.86))
                LAYER(_CliffMap, _CliffNormal, wCliff, half3(0.94, 0.86, 0.78))
                #undef LAYER
                normalTS = normalize(normalTS + half3(0, 0, 0.001));
                normalTS.xy *= _NormalScale;
                normalTS = normalize(normalTS);

                // Patch14: hijau lembah dalam + lumut makro +
                // bercak tanah, kurangi olive pucat.
                float moss = bio.x * smoothstep(0.42, 0.75,
                    Fbm(xz * 0.015 + 7.0));
                albedo = lerp(albedo,
                    albedo * half3(0.52, 0.88, 0.48), moss * 0.60);
                float soilPatch = bio.x * smoothstep(0.68, 0.86, nMid);
                albedo = lerp(albedo, half3(0.30, 0.23, 0.15),
                    soilPatch * 0.16);
                // Variasi makro memecah tiling dari jauh.
                albedo *= 0.84 + nBig * 0.32;
                albedo *= _Tint.rgb;

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = albedo;
                surface.metallic = 0.0;
                surface.smoothness = _Smoothness;
                surface.normalTS = normalTS;
                surface.occlusion = 1.0;
                surface.alpha = 1.0;

                InputData input = (InputData)0;
                input.positionWS = IN.positionWS;
                input.normalWS = normalize(IN.normalWS);
                input.viewDirectionWS = GetWorldSpaceNormalizeViewDir(IN.positionWS);
                input.shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                input.fogCoord = IN.fogFactor;
                input.bakedGI = SampleSH(input.normalWS);
                input.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(IN.positionCS);
                float sgn = IN.tangentWS.w;
                float3 bitangent = sgn * cross(input.normalWS, IN.tangentWS.xyz);
                input.tangentToWorld = half3x3(IN.tangentWS.xyz, bitangent, input.normalWS);

                half4 color = UniversalFragmentPBR(input, surface);
                color.rgb = MixFog(color.rgb, IN.fogFactor);
                return color;
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
    FallBack "Universal Render Pipeline/Lit"
}
