Shader "WarSimulation/Country Exterior Terrain"
{
    Properties
    {
        _GrassMap ("Grass", 2D) = "white" {}
        _EarthMap ("Earth", 2D) = "white" {}
        _EarthNormal ("Earth normal", 2D) = "bump" {}
        _RockMap ("Rock", 2D) = "white" {}
        _RockNormal ("Rock normal", 2D) = "bump" {}
        _GrassTile ("Grass repeat (m)", Float) = 7
        _EarthTile ("Earth repeat (m)", Float) = 8
        _RockTile ("Rock repeat (m)", Float) = 22
        _GrassColor ("Grass", Color) = (0.37, 0.43, 0.25, 1)
        _ForestFloorColor ("Woodland tint", Color) = (0.72, 0.70, 0.62, 1)
        _RoadColor ("Road earth tint", Color) = (0.64, 0.56, 0.44, 1)
        _BankColor ("Riverbank tint", Color) = (0.48, 0.44, 0.36, 1)
        _RockColor ("Mountain rock tint", Color) = (0.86, 0.87, 0.90, 1)
        _AlpineColor ("Alpine ridge tint", Color) = (0.62, 0.65, 0.62, 1)
        _HazeColor ("Aerial haze color", Color) = (0.55, 0.66, 0.7, 1)
        _HazeStart ("Haze start outside wall (m)", Float) = 130
        _HazeEnd ("Haze end outside wall (m)", Float) = 190
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _GrassTile;
                float _EarthTile;
                float _RockTile;
                half4 _GrassColor;
                half4 _ForestFloorColor;
                half4 _RoadColor;
                half4 _BankColor;
                half4 _RockColor;
                half4 _AlpineColor;
                half4 _HazeColor;
                float _HazeStart;
                float _HazeEnd;
            CBUFFER_END

            TEXTURE2D(_GrassMap); SAMPLER(sampler_GrassMap);
            TEXTURE2D(_EarthMap);
            TEXTURE2D(_EarthNormal);
            TEXTURE2D(_RockMap);
            TEXTURE2D(_RockNormal);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half4 color : COLOR;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.color = input.color;
                return output;
            }

            // Arithmetic hash safe on mobile and WebGL GPUs.
            float Hash(float2 p)
            {
                float3 q = frac(float3(p.xyx) * 0.1031);
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(
                    lerp(Hash(i), Hash(i + float2(1.0, 0.0)), f.x),
                    lerp(Hash(i + float2(0.0, 1.0)), Hash(i + 1.0), f.x),
                    f.y);
            }

            float Fbm(float2 p)
            {
                return Noise(p) * 0.5 + Noise(p * 2.03 + 7.1) * 0.3 + Noise(p * 4.11 + 3.7) * 0.2;
            }

            float2 Turn(float2 p, float a)
            {
                float s = sin(a), c = cos(a);
                return float2(c * p.x - s * p.y, s * p.x + c * p.y);
            }

            half Luma(half3 c) { return dot(c, half3(0.2126, 0.7152, 0.0722)); }

            half3 SampleTriplanarRock(float3 worldPos, float3 absN, float scale)
            {
                half3 w = pow(absN, 3.0);
                w /= max(w.x + w.y + w.z, 1e-4);
                half3 xCol = SAMPLE_TEXTURE2D(_RockMap, sampler_GrassMap, worldPos.zy / scale).rgb;
                half3 yCol = SAMPLE_TEXTURE2D(_RockMap, sampler_GrassMap, worldPos.xz / scale).rgb;
                half3 zCol = SAMPLE_TEXTURE2D(_RockMap, sampler_GrassMap, worldPos.xy / scale).rgb;
                return xCol * w.x + yCol * w.y + zCol * w.z;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 posWS = input.positionWS;
                float2 plan = posWS.xz;
                float3 nWS = normalize(input.normalWS);
                half3 absN = abs(nWS);
                float slope = 1.0 - saturate(nWS.y);
                float h = posWS.y;

                // The painted grass of the battle maps, retinted exactly like the town's so both sides of the wall match.
                float2 g = plan / _GrassTile;
                half gSwap = smoothstep(0.35h, 0.65h, Fbm(plan / 6.5 + 31.7));
                half3 blades = lerp(
                    SAMPLE_TEXTURE2D(_GrassMap, sampler_GrassMap, g).rgb,
                    SAMPLE_TEXTURE2D(_GrassMap, sampler_GrassMap, g / 1.31 + 0.37).rgb,
                    gSwap);
                half3 strokes = max(0.3h, 1 + (blades / SAMPLE_TEXTURE2D_LOD(_GrassMap, sampler_GrassMap, g, 9).rgb - 1) * 1.7h);
                half3 meadow = _GrassColor.rgb * strokes
                    * lerp(half3(0.74, 0.86, 0.84), half3(1.24, 1.12, 0.92), smoothstep(0.3h, 0.7h, Fbm(plan / 5 + 23.3)));
                // Wide drifts of sun-dried and lush grass break up the open ground.
                half macro = Fbm(plan / 55.0 + 4.3);
                meadow *= lerp(half3(0.88, 0.97, 0.90), half3(1.08, 1.04, 0.92), smoothstep(0.34h, 0.64h, Fbm(plan / 38.0 + 27.1)));

                half3 woodland = meadow * _ForestFloorColor.rgb;
                half3 albedo = lerp(meadow, woodland, input.color.b);

                // Damp earth/pebble riverbanks and dirt roads from vertex masks.
                float2 e1 = plan / _EarthTile;
                float2 e2 = Turn(plan, 1.71) / (_EarthTile * 1.37) + 0.29;
                half eSwap = smoothstep(0.35h, 0.65h, Fbm(plan / 12.0 + 31.7));
                half3 earthTex = lerp(
                    SAMPLE_TEXTURE2D(_EarthMap, sampler_GrassMap, e1).rgb,
                    SAMPLE_TEXTURE2D(_EarthMap, sampler_GrassMap, e2).rgb,
                    eSwap);
                half earthL = Luma(earthTex);
                half3 earthMuted = lerp(earthL.xxx, earthTex, 0.65h);

                half bankMask = input.color.g;
                half3 bankCol = earthMuted * _BankColor.rgb * (0.85h + 0.30h * Fbm(plan / 9.0 + 5.7));
                albedo = lerp(albedo, bankCol, bankMask * 0.9h);

                // Smoothly perturb road mask in fragment space so the coarse far grid never creates jagged stair-steps.
                float roadNoise = (Fbm(plan / 6.0 + 13.7) - 0.5) * 0.28;
                half roadMask = smoothstep(0.32h, 0.70h, input.color.r + roadNoise);
                half3 roadCol = earthMuted * _RoadColor.rgb * (0.90h + 0.22h * Fbm(plan / 7.5 + 11.2));
                albedo = lerp(albedo, roadCol, roadMask * 0.95h);

                // Triplanar stylized rock on steep cliff slopes and high exposed ridges.
                float rockBand = Fbm(float2(plan.x * 0.011 + h * 0.025, plan.y * 0.011 - h * 0.018)) - 0.5;
                float rockSlope = smoothstep(0.26, 0.31, slope + rockBand * 0.08 + (Fbm(plan / 2.6 + h * 0.2) - 0.5) * 0.22 + smoothstep(98.0, 185.0, h) * 0.14);
                half3 rockTex = SampleTriplanarRock(posWS, absN, _RockTile);
                half3 rockFar = SampleTriplanarRock(posWS, absN, _RockTile * 2.6);
                half3 rock = lerp(rockTex, rockFar, smoothstep(0.35h, 0.65h, macro)) * _RockColor.rgb;
                // Subtle strata and sunlit ridge warmth vs cool slate crevices.
                half strata = 0.88h + 0.22h * Noise(float2(h * 0.14 + macro * 2.8, plan.x * 0.004));
                rock *= strata;
                rock = lerp(rock * half3(0.92h, 0.95h, 1.03h), rock * half3(1.06h, 1.02h, 0.95h), saturate(nWS.y * 0.9h + 0.2h));
                albedo = lerp(albedo, rock, rockSlope);

                // Soft mossy grass clings on flatter ridges and shoulders.
                half grassCling = smoothstep(0.76, 0.92, nWS.y) * (1.0h - smoothstep(130.0, 195.0, h));
                albedo = lerp(albedo, woodland * 0.95h, grassCling * 0.32h);

                // Cool pale alpine moss/limestone whisper on highest distant summits.
                half alpine = smoothstep(155.0, 222.0, h + rockBand * 24.0) * smoothstep(0.35, 0.78, nWS.y);
                albedo = lerp(albedo, lerp(rock, _AlpineColor.rgb, 0.65h), alpine * 0.52h);

                // Micro normal detail from earth/rock blended subtly so distant terrain stays smooth.
                half3 eN = UnpackNormalScale(SAMPLE_TEXTURE2D(_EarthNormal, sampler_GrassMap, e1), 0.45h);
                half3 rN = UnpackNormalScale(SAMPLE_TEXTURE2D(_RockNormal, sampler_GrassMap, posWS.xz / _RockTile), 0.55h);
                half3 detailN = eN * saturate(roadMask + bankMask);
                detailN = lerp(detailN, rN, rockSlope);
                float3 perturbedN = normalize(nWS + float3(detailN.x, 0.0, detailN.y) * 0.28);

                InputData inputData = (InputData)0;
                inputData.positionWS = posWS;
                inputData.normalWS = perturbedN;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(posWS);
                inputData.shadowCoord = TransformWorldToShadowCoord(posWS);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                inputData.bakedGI = SampleSH(perturbedN);
                inputData.shadowMask = half4(1, 1, 1, 1);

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = albedo;
                surfaceData.alpha = 1.0h;
                surfaceData.metallic = 0.0h;
                surfaceData.smoothness = lerp(0.05h, 0.14h, rockSlope + bankMask * 0.6h);
                surfaceData.occlusion = lerp(0.72h, 1.0h, input.color.a);

                half4 col = UniversalFragmentPBR(inputData, surfaceData);

                // The town wall is centred at (154, 28) with half extents (112, 140).
                float outsideWall = length(max(abs(posWS.xz - float2(154, 28)) - float2(112, 140), 0));
                col.rgb = lerp(col.rgb, _HazeColor.rgb, smoothstep(_HazeStart, _HazeEnd, outsideWall));
                return half4(col.rgb, 1.0h);
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
