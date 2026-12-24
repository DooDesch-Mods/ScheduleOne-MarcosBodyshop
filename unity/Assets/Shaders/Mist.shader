// Spray mist, smoke and dust: soft torn clouds that take the light of the scene and fray out with age.
Shader "Bodyshop/Mist"
{
    Properties
    {
        _Tint ("Colour", Color) = (1, 1, 1, 1)
        _Lift ("Light it always gets, so that it shows in the dark", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+20" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Grain.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _Tint;
            float _Lift;
            CBUFFER_END
            // The particle system sends a random pair and the age (0..1) behind the uv.
            struct A { float3 pos : POSITION; half4 colour : COLOR; float4 uv : TEXCOORD0; float age : TEXCOORD1; };
            struct V { float4 pos : SV_POSITION; half4 colour : COLOR; float4 uv : TEXCOORD0; float2 more : TEXCOORD1; };
            V Vert(A v)
            {
                V o;
                float3 ws = TransformObjectToWorld(v.pos);
                o.pos = TransformWorldToHClip(ws);
                half3 light = SampleSH(half3(0, 1, 0)) + _MainLightColor.rgb * 0.3;
                o.colour = half4(v.colour.rgb * _Tint.rgb * (light * 1.2 + 0.03 + _Lift), v.colour.a * _Tint.a);
                o.uv = float4(v.uv.xy * 2 - 1, v.uv.zw * 61.0);
                o.more = float2(saturate(v.age), -TransformWorldToView(ws).z);
                return o;
            }
            half4 Frag(V i) : SV_Target
            {
                float2 p = i.uv.xy;
                float r = length(p);
                float n = BS_Cloud(float3(p * 1.7 + i.uv.zw, i.uv.z + i.more.x * 0.8)) - 0.5;
                float body = (1 - r) * 1.15 + n * 0.75;
                float fray = 0.10 + 0.5 * i.more.x;
                float a = smoothstep(fray, fray + 0.85, body) * saturate((1 - r) * 3.5);
                // Soft where it meets the car, the floor and the walls.
                float scene = LinearEyeDepth(SampleSceneDepth(i.pos.xy / _ScaledScreenParams.xy), _ZBufferParams);
                a *= saturate((scene - i.more.y) * 5.0) * saturate((i.more.y - 0.25) * 2.0);
                return half4(i.colour.rgb * (0.82 + 0.3 * smoothstep(0.2, 0.9, body)), i.colour.a * a);
            }
            ENDHLSL
        }
    }
}
