Shader "WarSimulation/Town Ground"
{
    // UVs are plan metres. The weight map holds grass (R), tilled soil (G), paving (B) and packed earth (A);
    // whatever is left is loose earth.
    Properties
    {
        _Splat ("Ground weights", 2D) = "black" {}
        _SplatRect ("Weights origin (XY) and size (ZW) in metres", Vector) = (-112, -112, 224, 280)
        _EarthMap ("Earth", 2D) = "white" {}
        _EarthNormal ("Earth normal", 2D) = "bump" {}
        _GrassMap ("Grass", 2D) = "gray" {}
        _StoneMap ("Paving", 2D) = "white" {}
        _StoneNormal ("Paving normal", 2D) = "bump" {}
        _EarthTile ("Earth repeat (m)", Float) = 5
        _Tile ("Paving repeat (m)", Float) = 2.55
        _GrassTile ("Grass repeat (m)", Float) = 7
        _GrassColor ("Grass", Color) = (0.37, 0.43, 0.25, 1)
        _EarthColor ("Earth", Color) = (0.62, 0.58, 0.47, 1)
        _EarthSaturation ("Earth saturation", Range(0, 1)) = 0.75
        _FieldColor ("Tilled soil", Color) = (0.55, 0.43, 0.34, 1)
        _StoneColor ("Paving", Color) = (0.42, 0.40, 0.33, 1)
        [HideInInspector] _BaseMap ("Base", 2D) = "white" {}
        [HideInInspector] _BaseColor ("Base colour", Color) = (1, 1, 1, 1)
        [HideInInspector] _BumpScale ("Normal strength", Float) = 1
        [HideInInspector] _Smoothness ("Smoothness", Range(0, 1)) = 0.1
        [HideInInspector] _Metallic ("Metallic", Range(0, 1)) = 0
        [HideInInspector] _Cull ("Cull", Float) = 2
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
            #pragma target 3.0
            #pragma vertex LitPassVertex
            #pragma fragment LitPassFragment
            #define _NORMALMAP 1
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #define InitializeStandardLitSurfaceData InitializeUnusedSurface
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #undef InitializeStandardLitSurfaceData

            TEXTURE2D(_Splat); SAMPLER(sampler_Splat);
            TEXTURE2D(_EarthMap); SAMPLER(sampler_EarthMap); TEXTURE2D(_EarthNormal);
            TEXTURE2D(_GrassMap);
            TEXTURE2D(_StoneMap); TEXTURE2D(_StoneNormal);
            float4 _SplatRect;
            float _EarthTile, _GrassTile, _Tile;
            half4 _GrassColor, _EarthColor, _FieldColor, _StoneColor;
            half _EarthSaturation;

            // Arithmetic hash: the sin() variant bands at large coordinates on mobile and Web GPUs.
            float Hash(float2 p)
            {
                float3 q = frac(float3(p.xyx) * 0.1031);
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1), f.x), f.y);
            }
            float Fbm(float2 p) { return Noise(p) * 0.5 + Noise(p * 2.03 + 7.1) * 0.3 + Noise(p * 4.1 + 3.7) * 0.2; }
            half3 Tone(half3 texel, half3 tint)
            {
                half luminance = dot(texel, half3(0.2126, 0.7152, 0.0722));
                half tone = saturate((luminance - 0.036h) / (0.64h - 0.036h));
                return lerp(tint * 0.62h, min(1.0h, tint * 1.52h), tone);
            }
            half Luma(half3 c) { return dot(c, half3(0.2126, 0.7152, 0.0722)); }
            float2 Turn(float2 p, float a) { float s = sin(a), c = cos(a); return float2(c * p.x - s * p.y, s * p.x + c * p.y); }

            void InitializeStandardLitSurfaceData(float2 uv, out SurfaceData surface)
            {
                InitializeUnusedSurface(uv, surface);
                float2 plan = uv;
                half4 w = SAMPLE_TEXTURE2D(_Splat, sampler_Splat, (plan - _SplatRect.xy) / _SplatRect.zw);
                half edge = Fbm(plan / 1.3) - 0.5h;
                half field = smoothstep(0.4h, 0.6h, w.g + edge * 0.3h);
                half packed = smoothstep(0.1h, 0.9h, w.a + edge * 0.2h);
                half stone = smoothstep(0.42h, 0.58h, w.b);

                // Earth: the painted tile (height in alpha) and a second one, turned and at another scale, blended by
                // 6 m noise so the repeat never lines up.
                float2 t = plan / _EarthTile;
                float2 t2 = Turn(plan, 1.93) / (_EarthTile * 1.37) + 0.41;
                half swap = smoothstep(0.35h, 0.65h, Fbm(plan / 6.5 + 31.7));
                half4 earth = lerp(SAMPLE_TEXTURE2D(_EarthMap, sampler_EarthMap, t), SAMPLE_TEXTURE2D(_EarthMap, sampler_EarthMap, t2), swap);
                // 5-20 m patches the camera sees after mipmapping: dry pale earth, damp dark earth, trodden grey earth
                // on the packed parts. The painted earth is a light orange on its own; town soil is a deep brown leaning to
                // yellow, since darkening the orange alone turned it pink.
                half damp = smoothstep(0.5h, 0.75h, Fbm(plan / 9 + 17.9)) * 0.75h;
                half dry = smoothstep(0.45h, 0.72h, Fbm(plan / 14 + 3.1)) * (1 - damp);
                half3 soil = lerp(Luma(earth.rgb).xxx, earth.rgb, _EarthSaturation) * _EarthColor.rgb * (0.88h + 0.24h * Fbm(plan / 4.3 + 9.2));
                soil = lerp(soil, lerp(Luma(soil).xxx, soil, 0.6h) * 1.08h, packed * 0.5h);
                // Next to grass the grainy dark earth read as holes, so it keeps half its grain and packs to a pale tan.
                half3 plain = SAMPLE_TEXTURE2D_LOD(_EarthMap, sampler_EarthMap, t, 7).rgb * _EarthColor.rgb;
                soil = lerp(plain, soil, 0.5h) * lerp(1.4h, 1.85h, packed);
                soil = lerp(Luma(soil).xxx, soil, 0.78h);
                soil *= lerp(half3(1, 1, 1), half3(1.12, 1.1, 1.06), dry);
                soil *= lerp(half3(1, 1, 1), half3(0.84, 0.84, 0.81), damp);
                soil = lerp(soil, earth.rgb * _FieldColor.rgb, field);

                // The grass is the painted one of the battle maps, retinted to the town by dividing out its mean colour.
                // Its tufts stand upright, so the second layer is shifted and scaled but never turned.
                float2 g = plan / _GrassTile;
                half3 blades = lerp(SAMPLE_TEXTURE2D(_GrassMap, sampler_EarthMap, g), SAMPLE_TEXTURE2D(_GrassMap, sampler_EarthMap, g / 1.31 + 0.37), swap).rgb;
                half3 strokes = max(0.3h, 1 + (blades / SAMPLE_TEXTURE2D_LOD(_GrassMap, sampler_EarthMap, g, 9).rgb - 1) * 1.7h);
                // Damp deep green drifts into sunlit yellow over 5 m.
                half3 turf = _GrassColor.rgb * strokes * lerp(half3(0.74, 0.86, 0.84), half3(1.24, 1.12, 0.92), smoothstep(0.3h, 0.7h, Fbm(plan / 5 + 23.3)));
                // Thinning grass dries out, then breaks up along its painted clumps instead of fading like a stain.
                turf *= lerp(half3(1, 1, 1), half3(1.3, 1.12, 0.95), saturate(2 - 2 * w.r));
                half cover = smoothstep(0.34h, 0.66h, w.r + (Luma(strokes) - 1) * 1.1h + edge * 0.25h) * (1 - field);
                half3 albedo = lerp(soil, turf, cover);

                // Paving keeps the approved tone of the original streets: the painted stones mapped onto one grey-brown,
                // drifting a little over 7 m. Per-stone colour read as bricks showing through and was rejected.
                half3 stoneTex = SAMPLE_TEXTURE2D(_StoneMap, sampler_EarthMap, plan / _Tile).rgb;
                half3 paving = Tone(stoneTex, _StoneColor.rgb * (0.9h + 0.2h * Noise(plan / 7 + 41.7)));
                albedo = lerp(albedo, paving, stone);
                surface.albedo = albedo;

                half3 earthN = UnpackNormalScale(lerp(SAMPLE_TEXTURE2D(_EarthNormal, sampler_EarthMap, t), SAMPLE_TEXTURE2D(_EarthNormal, sampler_EarthMap, t2), swap), 1.0h);
                half3 stoneN = UnpackNormalScale(SAMPLE_TEXTURE2D(_StoneNormal, sampler_EarthMap, plan / _Tile), 0.25h);
                half3 n = lerp(lerp(earthN, half3(0, 0, 1), cover), stoneN, stone);
                surface.normalTS = normalize(n + half3(0, 0, 1e-3h));
                surface.smoothness = lerp(0.06h, 0.17h, stone) + damp * 0.08h;
                surface.metallic = 0;
                surface.alpha = 1;
                surface.emission = 0;
                surface.occlusion = 1;
            }
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
