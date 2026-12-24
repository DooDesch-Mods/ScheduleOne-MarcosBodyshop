// Light on fresh paint: the wet sheen that follows the edge of the spray, and the one bright band that runs over the
// whole car when it is done. Added on top of the body, so it needs no copy of its materials.
Shader "Bodyshop/Gloss"
{
    Properties
    {
        _Tint ("Colour", Color) = (1, 1, 1, 1)
        _Origin ("Middle of the car", Vector) = (0, 0, 0, 0)
        _Dir ("The way the car faces", Vector) = (0, 0, 1, 0)
        _Front ("Edge of the fresh paint, in m ahead of the middle", Float) = 100
        _Wet ("Strength of the sheen behind the edge", Float) = 0
        _Band ("Middle of the bright band, in m ahead of the middle", Float) = 100
        _Bright ("Strength of the band", Float) = 0
        _All ("Light over the whole body", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-20" "DisableBatching" = "True" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            ZTest LEqual
            Offset -2, -2
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Grain.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _Tint;
            float4 _Origin, _Dir;
            float _Front, _Wet, _Band, _Bright, _All;
            CBUFFER_END
            struct A { float3 pos : POSITION; float3 n : NORMAL; };
            struct V { float4 pos : SV_POSITION; float3 ws : TEXCOORD0; float3 n : TEXCOORD1; };
            V Vert(A v)
            {
                V o;
                o.ws = TransformObjectToWorld(v.pos);
                o.pos = TransformWorldToHClip(o.ws);
                o.n = TransformObjectToWorldNormal(v.n);
                return o;
            }
            half4 Frag(V i) : SV_Target
            {
                float3 at = i.ws - _Origin.xyz;
                float3 n = normalize(i.n), view = normalize(_WorldSpaceCameraPos - i.ws);
                float d = dot(at, _Dir.xyz);
                float rim = pow(1 - saturate(dot(n, view)), 2.2);
                float behind = d - _Front;
                float sheen = _Wet * smoothstep(-0.1, 0.45, behind) * exp(-max(behind, 0) * 1.8) * (0.10 + 0.9 * rim) * (0.75 + 0.5 * BS_Noise(at * 14));
                // The band leans back over the car and breaks where the body turns away from the light.
                float lean = d + at.y * 0.55 + dot(n, _Dir.xyz) * 0.12;
                float off = lean - _Band;
                float band = _Bright * (exp(-off * off * 26) * 0.55 + exp(-off * off * 260) * 0.9) * (0.35 + 0.65 * saturate(n.y * 0.6 + 0.6)) ;
                float glow = _All * (0.15 + 0.85 * rim);
                return half4(_Tint.rgb * (sheen + glow) + lerp(_Tint.rgb, 1, 0.65) * band, 0);
            }
            ENDHLSL
        }
    }
}
