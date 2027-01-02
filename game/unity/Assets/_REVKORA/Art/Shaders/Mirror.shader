// Adds the picture of a mirrored camera to a flat floor. Only High and Ultra draw it.
Shader "REVKORA/Mirror"
{
    Properties
    {
        _Strength ("Strength", Range(0, 4)) = 1
        _Blur ("Blur", Range(0, 4)) = 1
        _Fade ("Fade distance", Float) = 60
        [Toggle] _Round ("Round", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-50" }
        Pass
        {
            Blend One One
            ZWrite Off
            Offset -1, -1
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MirrorTex);
            SAMPLER(sampler_MirrorTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MirrorTex_TexelSize;
                float _Strength, _Blur, _Fade, _Round;
            CBUFFER_END

            struct Attributes { float3 position : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 position : SV_POSITION; float2 uv : TEXCOORD0; float3 world : TEXCOORD1; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.world = TransformObjectToWorld(v.position);
                o.position = TransformWorldToHClip(o.world);
                o.uv = v.uv;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 view = GetCameraPositionWS() - i.world;
                float distance = length(view);
                // Water-like: almost nothing from above, more towards the horizon.
                float fresnel = 0.04 + 0.96 * pow(1 - saturate(view.y / distance), 4);
                float mask = saturate(1 - distance / _Fade);
                if (_Round > 0.5) mask *= saturate((0.5 - length(i.uv - 0.5)) * 40);
                // Rough ground smears a reflection mostly towards the viewer. Steps are measured in screen heights, so every size blurs alike.
                float2 uv = GetNormalizedScreenSpaceUV(i.position);
                float2 pace = float2(0.0022 * _MirrorTex_TexelSize.w / _MirrorTex_TexelSize.z, 0.0075) * _Blur;
                float level = max(0, log2(0.004 * _Blur * _MirrorTex_TexelSize.w));
                float3 sum = 0;
                float total = 0;
                for (int y = -3; y <= 3; y++)
                    for (int x = -1; x <= 1; x++)
                    {
                        float weight = exp(-0.28 * y * y - 0.6 * x * x);
                        // Lamps are capped, so a small light does not flood the ground.
                        sum += weight * min(SAMPLE_TEXTURE2D_LOD(_MirrorTex, sampler_MirrorTex, uv + pace * float2(x, y), level).rgb, 1.2);
                        total += weight;
                    }
                return half4(sum / total * (_Strength * fresnel * mask), 0);
            }
            ENDHLSL
        }
    }
}
