// The visible cone under a spot light: haze that is brightest near the lamp and fades to its sides and its end. Drawn on
// a cone along +Z, uv.y = 0 at the lamp and 1 at the far end.
Shader "Bodyshop/Beam"
{
    Properties
    {
        _Tint ("Colour", Color) = (1, 0.95, 0.85, 1)
        _Strength ("Strength", Float) = 0.3
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+10" "DisableBatching" = "True" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Grain.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _Tint;
            float _Strength;
            CBUFFER_END
            struct A { float3 pos : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; float3 ws : TEXCOORD0; float3 n : TEXCOORD1; float3 uv : TEXCOORD2; };
            V Vert(A v)
            {
                V o;
                o.ws = TransformObjectToWorld(v.pos);
                o.pos = TransformWorldToHClip(o.ws);
                o.n = TransformObjectToWorldNormal(v.n);
                o.uv = float3(v.uv, -TransformWorldToView(o.ws).z);
                return o;
            }
            half4 Frag(V i) : SV_Target
            {
                float3 view = normalize(_WorldSpaceCameraPos - i.ws);
                float edge = pow(abs(dot(normalize(i.n), view)), 1.6);
                float along = saturate(1 - i.uv.y);
                float haze = 0.7 + 0.6 * (BS_Cloud(i.ws * 1.3 + float3(0, -_Time.y * 0.12, _Time.y * 0.07)) - 0.5) * 1.6;
                float scene = LinearEyeDepth(SampleSceneDepth(i.pos.xy / _ScaledScreenParams.xy), _ZBufferParams);
                float soft = saturate((scene - i.uv.z) * 1.5) * saturate(i.uv.z - 0.3);
                return half4(_Tint.rgb * (_Strength * edge * along * along * haze * soft), 0);
            }
            ENDHLSL
        }
    }
}
