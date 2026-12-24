#ifndef BODYSHOP_GRAIN_INCLUDED
#define BODYSHOP_GRAIN_INCLUDED

// Integer hash: hashes based on frac() repeat visibly at map coordinates.
float BS_Hash(float3 cell)
{
    uint3 q = uint3(int3(floor(cell))) * uint3(1597334677u, 3812015801u, 2798796415u);
    uint n = (q.x ^ q.y ^ q.z) * 1597334677u;
    n ^= n >> 15; n *= 2246822519u; n ^= n >> 13;
    return n * (1.0 / 4294967295.0);
}

// Value noise, 0..1.
float BS_Noise(float3 p)
{
    float3 i = floor(p), f = p - i;
    f = f * f * (3 - 2 * f);
    float4 a = float4(BS_Hash(i), BS_Hash(i + float3(1, 0, 0)), BS_Hash(i + float3(0, 1, 0)), BS_Hash(i + float3(1, 1, 0)));
    float4 b = float4(BS_Hash(i + float3(0, 0, 1)), BS_Hash(i + float3(1, 0, 1)), BS_Hash(i + float3(0, 1, 1)), BS_Hash(i + 1));
    float4 z = lerp(a, b, f.z);
    float2 y = lerp(z.xy, z.zw, f.y);
    return lerp(y.x, y.y, f.x);
}

float BS_Cloud(float3 p) { return BS_Noise(p) * 0.55 + BS_Noise(p * 2.3 + 7.1) * 0.3 + BS_Noise(p * 5.1 + 3.7) * 0.15; }

#endif
