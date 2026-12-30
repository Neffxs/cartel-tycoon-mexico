Shader "GameTycoon/Prompt12Water"
{
    Properties
    {
        _NormalMap ("Ripple Normal", 2D) = "bump" {}
        _DeepColor ("Deep Color", Color) = (0.015, 0.16, 0.19, 0.92)
        _ShallowColor ("Shallow Color", Color) = (0.10, 0.42, 0.44, 0.55)
        _FoamColor ("Foam Color", Color) = (0.92, 0.97, 0.95, 0.85)
        _Smoothness ("Smoothness", Range(0,1)) = 0.88
        _FlowSpeed ("Flow Speed", Float) = 0.55
        _RippleScale ("Ripple Scale", Float) = 0.055
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" }
        LOD 200
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_NormalMap); SAMPLER(sampler_NormalMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _DeepColor;
                float4 _ShallowColor;
                float4 _FoamColor;
                float _Smoothness;
                float _FlowSpeed;
                float _RippleScale;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float2 uv : TEXCOORD0; // uv.x melintang 0..1, uv.y sepanjang aliran
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float4 tangentWS : TEXCOORD2;
                float2 uv : TEXCOORD3;
                half fogFactor : TEXCOORD4;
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
                OUT.uv = IN.uv;
                OUT.fogFactor = ComputeFogFactor(pos.positionCS.z);
                return OUT;
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                float t = _Time.y * _FlowSpeed;
                float2 uv1 = IN.positionWS.xz * _RippleScale + float2(t * 0.35, t);
                float2 uv2 = IN.positionWS.xz * _RippleScale * 2.3 - float2(t * 0.22, t * 0.7);
                half3 n1 = UnpackNormal(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, uv1));
                half3 n2 = UnpackNormal(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, uv2));
                half3 normalTS = normalize(half3(n1.xy * 0.55 + n2.xy * 0.45, 1.0));

                // Transparansi tepi: tengah dalam, pinggir dangkal + busa tipis.
                float edge = saturate(min(IN.uv.x, 1.0 - IN.uv.x) * 2.0);
                float depth = smoothstep(0.0, 0.55, edge);
                half4 water = lerp(_ShallowColor, _DeepColor, depth);
                float foamBand = smoothstep(0.16, 0.02, edge)
                               * (0.55 + 0.45 * sin(IN.uv.y * 140.0 - _Time.y * 2.2));
                water.rgb = lerp(water.rgb, _FoamColor.rgb, saturate(foamBand) * 0.45);
                water.a = lerp(water.a, _FoamColor.a, saturate(foamBand) * 0.6);

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = water.rgb;
                surface.metallic = 0.0;
                surface.smoothness = _Smoothness;
                surface.normalTS = normalTS;
                surface.occlusion = 1.0;
                surface.alpha = water.a;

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
                color.a = water.a;
                color.rgb = MixFog(color.rgb, IN.fogFactor);
                return color;
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
