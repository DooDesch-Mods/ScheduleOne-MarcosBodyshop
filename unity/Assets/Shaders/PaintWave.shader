// The old paint on a car that is being sprayed. It lies as a skin on the body, which already wears the new paint, and
// gives way from the front of the car to its rear: ahead of the edge the old paint gets speckled and wet, behind it the
// skin is gone. The game renders deferred, so the skin goes into the G-buffer and takes every light like the body.
Shader "Bodyshop/PaintWave"
{
    Properties
    {
        _BaseMap ("Old texture", 2D) = "white" {}
        _BaseColor ("Old colour", Color) = (1, 1, 1, 1)
        _MetallicGlossMap ("Old metal map", 2D) = "white" {}
        _HasMetalMap ("1 when the old paint reads the metal map", Float) = 0
        _Metallic ("Old metal", Range(0, 1)) = 0
        _Smoothness ("Old gloss", Range(0, 1)) = 0.5
        _NewColor ("New colour", Color) = (1, 1, 1, 1)
        _Origin ("Middle of the car", Vector) = (0, 0, 0, 0)
        _Dir ("The way the car faces", Vector) = (0, 0, 1, 0)
        _Front ("The edge, in m ahead of the middle", Float) = 0
        _In ("Share of the old paint that is there", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry+10" "UniversalMaterialType" = "Lit" "DisableBatching" = "True" }
        Pass
        {
            Name "GBuffer"
            Tags { "LightMode" = "UniversalGBuffer" }
            ZWrite On
            ZTest LEqual
            Offset -1, -1
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/UnityGBuffer.hlsl"
            #include "Grain.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_MetallicGlossMap); SAMPLER(sampler_MetallicGlossMap);
            CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor, _NewColor;
            float4 _Origin, _Dir;
            float _Front, _In;
            half _Metallic, _Smoothness, _HasMetalMap;
            CBUFFER_END

            struct A { float3 pos : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; };
            struct V { float4 positionCS : SV_POSITION; float3 ws : TEXCOORD0; float3 n : TEXCOORD1; float2 uv : TEXCOORD2; };

            V Vert(A v)
            {
                V o;
                o.ws = TransformObjectToWorld(v.pos);
                o.positionCS = TransformWorldToHClip(o.ws);
                o.n = TransformObjectToWorldNormal(v.n);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                return o;
            }

            FragmentOutput Frag(V i)
            {
                float3 at = i.ws - _Origin.xyz;
                float d = dot(at, _Dir.xyz);
                float ragged = (BS_Cloud(at * 5.0) - 0.5) * 0.34;
                float ahead = _Front + ragged - d; // above 0 the old paint is still there, in m to the edge
                clip(ahead);
                clip(_In - BS_Hash(floor(at * 140.0)) - 0.0001);

                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _BaseColor.rgb;
                half metallic = _Metallic, smoothness = _Smoothness;
                if (_HasMetalMap > 0.5)
                {
                    half4 m = SAMPLE_TEXTURE2D(_MetallicGlossMap, sampler_MetallicGlossMap, i.uv);
                    metallic = m.r;
                    smoothness = m.a * _Smoothness;
                }
                // The spray lands ahead of the edge: single drops first, then more and more of them.
                float drops = smoothstep(0.55, 0.0, ahead);
                float grain = BS_Hash(floor(at * 95.0)) * 0.6 + BS_Noise(at * 34.0) * 0.4;
                float wet = smoothstep(1.02 - drops * 1.05, 1.06 - drops * 0.98, grain);
                albedo = lerp(albedo, _NewColor.rgb, wet);
                smoothness = lerp(smoothness, 0.92, max(wet, drops * 0.6));
                float3 n = normalize(i.n);

                InputData inputData = (InputData)0;
                inputData.positionWS = i.ws;
                inputData.positionCS = i.positionCS;
                inputData.normalWS = n;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.ws);
                inputData.bakedGI = SampleSH(n);
                inputData.shadowMask = half4(1, 1, 1, 1);
                BRDFData brdf;
                half alpha = 1;
                InitializeBRDFData(albedo, metallic, half3(0, 0, 0), smoothness, alpha, brdf);
                half3 gi = GlobalIllumination(brdf, inputData.bakedGI, 1, i.ws, n, inputData.viewDirectionWS);
                return BRDFDataToGbuffer(brdf, inputData, smoothness, gi, 1);
            }
            ENDHLSL
        }
    }
}
