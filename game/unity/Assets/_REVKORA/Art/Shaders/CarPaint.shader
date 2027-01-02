// Car paint. Low and Medium draw plain URP Lit; High and Ultra add a clear coat, metal flakes and a colour that deepens at the edges.
// SceneQuality switches the global keyword _RVK_RICH_PAINT. The constants are the ones of URP Lit, so the other passes can be shared:
// _DetailAlbedoMapScale is the amount of flakes and _DetailNormalMapScale the smoothness of the colour under the coat.
Shader "REVKORA/CarPaint"
{
    Properties
    {
        [MainTexture] _BaseMap ("Atlas", 2D) = "white" {}
        [MainColor] _BaseColor ("Colour", Color) = (1, 1, 1, 1)
        _Smoothness ("Smoothness", Range(0, 1)) = 0.9
        _Metallic ("Metallic", Range(0, 1)) = 0.6
        _ClearCoatMask ("Clear coat", Range(0, 1)) = 1
        _ClearCoatSmoothness ("Clear coat smoothness", Range(0, 1)) = 0.97
        _DetailAlbedoMapScale ("Flakes", Range(0, 1)) = 1
        _DetailNormalMapScale ("Smoothness under the coat", Range(0, 1)) = 0.6
        [HideInInspector] _Cull ("Cull", Float) = 2
        [HideInInspector] _Cutoff ("Cutoff", Float) = 0.5
        [HideInInspector] _EmissionColor ("Emission", Color) = (0, 0, 0)
        [HideInInspector] _SpecColor ("Specular", Color) = (0.2, 0.2, 0.2)
        [HideInInspector] _OcclusionStrength ("Occlusion", Float) = 1
        [HideInInspector] _BumpScale ("Bump", Float) = 1
        [HideInInspector] _Parallax ("Parallax", Float) = 0.005
        [HideInInspector] _Surface ("Surface", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "UniversalMaterialType" = "Lit" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex LitPassVertex
            #pragma fragment PaintFragment
            #pragma multi_compile_fragment _ _RVK_RICH_PAINT
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ EVALUATE_SH_MIXED EVALUATE_SH_VERTEX
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"

            #if defined(_RVK_RICH_PAINT)
                #define _CLEARCOAT 1
            #endif
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"

            float3 Hash(float3 p)
            {
                p = frac(p * float3(0.1031, 0.1030, 0.0973));
                p += dot(p, p.yxz + 33.33);
                return frac((p.xxy + p.yxx) * p.zyx);
            }

            // One layer of flakes: every cell tilts its own way and lights up when it mirrors something brighter than the panel.
            half3 Flakes(float3 local, float size, half3 normal, half3 view, half3 around, Light sun)
            {
                half3 tilted = normalize(normal + (Hash(floor(local / size) + 517) - 0.5) * 0.7);
                half3 seen = GlossyEnvironmentReflection(reflect(-view, tilted), 0.3, 1);
                half glint = pow(saturate(dot(tilted, normalize(view + sun.direction))), 160);
                return clamp(seen - around, -0.25 * around, 0.6) + min(glint * sun.color, 0.8);
            }

            half4 PaintFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                SurfaceData surface;
                InitializeStandardLitSurfaceData(input.uv, surface);
                InputData data;
                InitializeInputData(input, surface.normalTS, data);
            #if defined(_RVK_RICH_PAINT)
                half3 map = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb;
                // Shut lines and dark trim drawn in the atlas are not painted metal.
                half painted = smoothstep(0.25, 0.6, map.g);
                half flakes = _DetailAlbedoMapScale * painted;
                half facing = saturate(dot(data.normalWS, data.viewDirectionWS));
                surface.smoothness = _DetailNormalMapScale;
                surface.clearCoatMask *= painted;
                surface.albedo *= lerp(1, lerp(0.72, 1.25, facing), flakes);
            #endif
                InitializeBakedGIData(input, data);
                half4 color = UniversalFragmentPBR(data, surface);
            #if defined(_RVK_RICH_PAINT)
                // The panorama stores a lamp no brighter than white. A coat mirrors only a few percent, so lamps get their real strength back.
                half3 mirrored = GlossyEnvironmentReflection(reflect(-data.viewDirectionWS, data.normalWS), 0.06, 1);
                half lamp = max(mirrored.r, max(mirrored.g, mirrored.b));
                half fresnel = 0.04 + 0.96 * pow(1 - facing, 5);
                color.rgb += mirrored * min(fresnel * 9 * lamp * lamp, 0.7) * surface.clearCoatMask;
                if (flakes > 0.01)
                {
                    // Fixed to the panel. Flakes never get smaller than a pixel, so they fade with distance instead of flickering.
                    float3 axis = float3(length(UNITY_MATRIX_M._m00_m10_m20), length(UNITY_MATRIX_M._m01_m11_m21), length(UNITY_MATRIX_M._m02_m12_m22));
                    float3 local = TransformWorldToObject(input.positionWS) * axis;
                    float pixel = max(length(ddx(input.positionWS)), length(ddy(input.positionWS)));
                    float level = log2(max(pixel * 1.5, 0.0012) / 0.0012);
                    float size = 0.0012 * exp2(floor(level));
                    half3 around = GlossyEnvironmentReflection(reflect(-data.viewDirectionWS, data.normalWS), 0.3, 1);
                    Light sun = GetMainLight();
                    half3 shine = lerp(Flakes(local, size, data.normalWS, data.viewDirectionWS, around, sun),
                                       Flakes(local, size * 2, data.normalWS, data.viewDirectionWS, around, sun), frac(level));
                    color.rgb = max(0, color.rgb + shine * surface.albedo * flakes * 0.3 * saturate(0.005 / size));
                }
            #endif
                color.rgb = MixFog(color.rgb, data.fogCoord);
                return half4(color.rgb, 1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
