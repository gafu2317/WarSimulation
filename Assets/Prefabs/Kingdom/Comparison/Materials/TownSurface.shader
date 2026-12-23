Shader "WarSimulation/Town Surface"
{
    Properties
    {
        _BaseMaps ("Base colour layers", 2DArray) = "white" {}
        _NormalMaps ("Normal layers (X in A, Y in G)", 2DArray) = "bump" {}
        [NoScaleOffset] _Surfaces ("Surface table", 2D) = "white" {}
        [HideInInspector] _BaseMap ("Base", 2D) = "white" {}
        [HideInInspector] _BaseColor ("Colour", Color) = (1, 1, 1, 1)
        [HideInInspector] _Cutoff ("Cutoff", Float) = 0.5
        [HideInInspector] _Cull ("Cull", Float) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull [_Cull]
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D_ARRAY(_BaseMaps); SAMPLER(sampler_BaseMaps);
            TEXTURE2D_ARRAY(_NormalMaps); SAMPLER(sampler_NormalMaps);
            TEXTURE2D(_Surfaces);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float2 uv : TEXCOORD0;
                float2 surface : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 positionWS : TEXCOORD0; // w: fog
                half3 normalWS : TEXCOORD1;
                half4 tangentWS : TEXCOORD2;
                float4 uv : TEXCOORD3; // z: layer, w: kind
                half4 body : TEXCOORD4; // a: smoothness
                half4 shade : TEXCOORD5; // a: normal strength
                half4 edge : TEXCOORD6; // a: metallic
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                VertexPositionInputs positions = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normals = GetVertexNormalInputs(input.normalOS, input.tangentOS);
                int row = (int)(input.surface.x + 0.5);
                output.positionCS = positions.positionCS;
                output.positionWS = float4(positions.positionWS, ComputeFogFactor(positions.positionCS.z));
                output.normalWS = normals.normalWS;
                output.tangentWS = half4(normals.tangentWS, input.tangentOS.w * GetOddNegativeScale());
                output.uv = float4(input.uv, LOAD_TEXTURE2D_LOD(_Surfaces, int2(3, row), 0).xy);
                output.body = LOAD_TEXTURE2D_LOD(_Surfaces, int2(0, row), 0);
                output.shade = LOAD_TEXTURE2D_LOD(_Surfaces, int2(1, row), 0);
                output.edge = LOAD_TEXTURE2D_LOD(_Surfaces, int2(2, row), 0);
                return output;
            }

            half3 Albedo(Varyings input)
            {
                half3 detail = SAMPLE_TEXTURE2D_ARRAY(_BaseMaps, sampler_BaseMaps, input.uv.xy, round(input.uv.z)).rgb;
                half3 body = input.body.rgb;
                if (input.uv.w < 0.5) return detail * body;
                if (input.uv.w < 1.5)
                {
                    half tone = saturate((Luminance(detail) - 0.036h) / 0.604h);
                    return lerp(body * 0.62h, min(1.0h, body * 1.52h), tone);
                }
                if (input.uv.w < 2.5) return lerp(Luminance(detail).xxx, detail, input.shade.r) * body;
                half value = max(detail.r, max(detail.g, detail.b));
                half3 roof = lerp(input.shade.rgb, body, smoothstep(0.025, 0.24, value));
                return lerp(roof, input.edge.rgb, smoothstep(0.24, 0.85, value));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half2 slope = (SAMPLE_TEXTURE2D_ARRAY(_NormalMaps, sampler_NormalMaps, input.uv.xy, round(input.uv.z)).ag * 2 - 1) * input.shade.a;
                half3 bitangent = input.tangentWS.w * cross(input.normalWS, input.tangentWS.xyz);

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS.xyz;
                inputData.positionCS = input.positionCS;
                inputData.normalWS = normalize(input.tangentWS.xyz * slope.x + bitangent * slope.y + input.normalWS);
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS.xyz);
                inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS.xyz);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                inputData.bakedGI = SampleSH(inputData.normalWS);
                inputData.shadowMask = half4(1, 1, 1, 1);

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = Albedo(input);
                surface.alpha = 1;
                surface.metallic = input.edge.a;
                surface.smoothness = input.body.a;
                surface.occlusion = 1;

                half4 color = UniversalFragmentPBR(inputData, surface);
                return half4(MixFog(color.rgb, input.positionWS.w), 1);
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
