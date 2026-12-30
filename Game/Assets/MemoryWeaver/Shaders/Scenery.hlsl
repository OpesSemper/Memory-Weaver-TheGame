#ifndef MEMORY_WEAVER_SCENERY
#define MEMORY_WEAVER_SCENERY

// Shared by everything in a scene: noise, the air between the camera and a surface, and blades that bend.
// Stage and Grass set the values.
float4 _MistColor;    // rgb far away, a how much
float4 _LowMistColor; // rgb of the thin layer on the ground, a how much
float4 _Walkers[4];   // where people stand, w is 1 for a used place

float Hash(float3 p)
{
    p = frac(p * 0.3183099 + 0.1);
    p *= 17.0;
    return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
}

float Noise(float3 x)
{
    float3 i = floor(x), f = frac(x);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(lerp(Hash(i), Hash(i + float3(1, 0, 0)), f.x),
                     lerp(Hash(i + float3(0, 1, 0)), Hash(i + float3(1, 1, 0)), f.x), f.y),
                lerp(lerp(Hash(i + float3(0, 0, 1)), Hash(i + float3(1, 0, 1)), f.x),
                     lerp(Hash(i + float3(0, 1, 1)), Hash(i + float3(1, 1, 1)), f.x), f.y), f.z);
}

float Hash(float2 p)
{
    p = frac(p * float2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return frac(p.x * p.y);
}

float Noise(float2 p)
{
    float2 i = floor(p), f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1), f.x), f.y);
}

float Fbm(float2 p, int octaves)
{
    float v = 0, a = 0.5;
    for (int i = 0; i < octaves; i++)
    {
        // Every step is turned, or the squares of the noise would show on flat ground.
        p = float2(p.x * 0.8 - p.y * 0.6, p.x * 0.6 + p.y * 0.8);
        v += a * Noise(p);
        p = p * 2.03 + 17.1;
        a *= 0.5;
    }
    // The middle stays the same for any number of octaves.
    return v + a;
}

float Fbm(float3 p, int octaves)
{
    float v = 0, a = 0.5;
    for (int i = 0; i < octaves; i++)
    {
        v += a * Noise(p);
        p = p * 2.03 + 17.1;
        a *= 0.5;
    }
    return v + a;
}

// Far things take the colour of the sky behind them, and a thin layer lies on the ground, thicker further out.
half3 ThroughAir(half3 color, float3 positionWS)
{
    float far = distance(positionWS, _WorldSpaceCameraPos), y = positionWS.y;
    half mist = saturate(1.0 - exp(-max(far - 14.0, 0.0) * 0.013)) * exp(-max(y - 1.5, 0.0) * 0.10);
    color = lerp(color, _MistColor.rgb, mist * _MistColor.a);
    // None of it inside the granary.
    half outside = 1.0 - step(abs(positionWS.x), 6.3) * step(abs(positionWS.z), 9.3);
    half low = exp(-max(y + 0.36, 0.0) * 1.35) * (1.0 - exp(-max(far - 7.0, 0.0) * 0.06)) * outside * _LowMistColor.a;
    if (low > 0.004)
        color = lerp(color, _LowMistColor.rgb, low * smoothstep(0.36, 0.66, Fbm(positionWS.xz * float2(0.13, 0.34) + 70 + _Time.y * float2(0.05, 0.02), 3)));
    return color;
}

// Wind moves the top of a blade, and people press it down and away. `along` is 0 at the root and 1 at the tip.
float3 BentBlade(float3 positionWS, float3 root, float along)
{
    float bend = along * along, high = positionWS.y - root.y;
    float gust = Noise(root.xz * 0.35 - _Time.y * float2(0.9, 0.5));
    float2 push = (gust * 0.22 + 0.05 * sin(_Time.y * 4.1 + root.x * 3.0 + root.z * 5.0)) * float2(0.86, 0.5) * high;
    float pressed = 0;
    for (int i = 0; i < 4; i++)
    {
        float2 away = root.xz - _Walkers[i].xz;
        float near = saturate(1.0 - length(away) / 0.55) * _Walkers[i].w * saturate(1.0 - (_Walkers[i].y - root.y) * 2.0);
        push += away / max(length(away), 0.05) * near * 0.24;
        pressed = max(pressed, near);
    }
    positionWS.xz += push * bend;
    positionWS.y -= high * bend * pressed * 0.65;
    return positionWS;
}

#endif
