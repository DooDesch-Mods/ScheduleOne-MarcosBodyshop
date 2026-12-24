// Things that glow by themselves: sparks (_Shape 0, a streak with a white core), flashes (1, a soft ball with rays) and
// flames (2, a torn tongue). Added to the picture.
Shader "Bodyshop/Hot"
{
    Properties
    {
        _Tint ("Colour", Color) = (1, 1, 1, 1)
        _Intensity ("Intensity", Float) = 3
        _Shape ("0 streak, 1 flash, 2 flame", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+40" }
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
            #include "Grain.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _Tint;
            float _Intensity, _Shape;
            CBUFFER_END
            struct A { float3 pos : POSITION; half4 colour : COLOR; float4 uv : TEXCOORD0; float age : TEXCOORD1; };
            struct V { float4 pos : SV_POSITION; half4 colour : COLOR; float4 uv : TEXCOORD0; float age : TEXCOORD1; };
            V Vert(A v)
            {
                V o;
                o.pos = TransformWorldToHClip(TransformObjectToWorld(v.pos));
                o.colour = v.colour * _Tint;
                o.uv = float4(v.uv.xy * 2 - 1, v.uv.zw);
                o.age = saturate(v.age);
                return o;
            }
            half4 Frag(V i) : SV_Target
            {
                float2 p = i.uv.xy;
                float r = length(p);
                half3 c = i.colour.rgb;
                float a;
                if (_Shape < 0.5)
                {
                    float d = saturate(1 - abs(p.y)) * saturate(1 - abs(p.x));
                    a = d * d * 0.6;
                    float core = smoothstep(0.55, 0.95, d);
                    // Sparks cool down: white, yellow, then a dull red.
                    c = lerp(c, half3(1, 0.25, 0.05), smoothstep(0.35, 1.0, i.age));
                    c = lerp(c, 1, core * (1 - i.age));
                    a += core * 1.4;
                }
                else if (_Shape < 1.5)
                {
                    float soft = saturate(1 - r);
                    float way = atan2(p.y, p.x) + i.uv.z * 6.28;
                    float rays = pow(saturate(0.5 + 0.5 * sin(way * 9 + 2 * sin(way * 4))), 6);
                    a = soft * soft * soft * 0.5 + exp(-r * r * 40) * 2 + rays * soft * soft * exp(-r * 3.5) * 0.8;
                    c = lerp(c, 1, exp(-r * r * 30) * 0.8);
                }
                else
                {
                    float n = BS_Cloud(float3(p * float2(1.8, 1.3) + i.uv.zw * 37, i.age * 3 + i.uv.z * 11));
                    float body = saturate(1 - r) + (n - 0.5) * 1.1;
                    a = smoothstep(0.15 + 0.35 * i.age, 0.75, body);
                    c = lerp(c, half3(0.9, 0.95, 1), smoothstep(0.6, 1.0, body) * (1 - i.age) * 0.7);
                }
                return half4(c * (a * i.colour.a * _Intensity), 0);
            }
            ENDHLSL
        }
    }
}
