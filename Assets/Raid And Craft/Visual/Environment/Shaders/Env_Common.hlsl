#ifndef RAC_ENV_COMMON_INCLUDED
#define RAC_ENV_COMMON_INCLUDED

// Tham số toàn cục do Env_Global_Settings đẩy vào (Shader.SetGlobal...).
// Đặt NGOÀI CBUFFER UnityPerMaterial nên không phá SRP Batcher / GPU Resident Drawer.

// ---- Gió ----
float4 _RAC_WindDir;      // xz = hướng gió (đã chuẩn hoá), w = không dùng
float4 _RAC_WindParams;   // x = độ mạnh (m), y = tốc độ, z = tần số gợn lá, w = độ cao bắt đầu lắc (m, local)

// ---- Rêu ----
TEXTURE2D(_RAC_MossMap);    SAMPLER(sampler_RAC_MossMap);
TEXTURE2D(_RAC_MossNormal); SAMPLER(sampler_RAC_MossNormal);
float4 _RAC_MossColor;    // rgb = tint, a = không dùng
float4 _RAC_MossParams;   // x = độ phủ (0..1), y = độ sắc mép, z = tiling texture rêu (lần/m), w = tỉ lệ noise loang (1/m)

// ---- Lá ----
float4 _RAC_FoliageParams; // x = translucency (ánh sáng xuyên lá), y = độ đậm màu xuyên, z/w = không dùng

// Value noise 2D rẻ (không cần texture)
float RAC_Hash(float2 p)
{
    p = frac(p * float2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return frac(p.x * p.y);
}

float RAC_Noise(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    float2 u = f * f * (3.0 - 2.0 * f);
    float a = RAC_Hash(i);
    float b = RAC_Hash(i + float2(1, 0));
    float c = RAC_Hash(i + float2(0, 1));
    float d = RAC_Hash(i + float2(1, 1));
    return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
}

// Lệch đỉnh do gió, tính trong object space. Càng cao (positionOS.y) lắc càng mạnh.
float3 RAC_ApplyWind(float3 positionOS)
{
    float strength = _RAC_WindParams.x;
    if (strength <= 0.0001) return positionOS;

    float3 pivotWS = TransformObjectToWorld(float3(0, 0, 0));
    float3 posWS   = TransformObjectToWorld(positionOS);

    float h = max(0.0, positionOS.y - _RAC_WindParams.w);
    float bend = h * h;                         // gốc đứng yên, ngọn lắc nhiều

    float t = _Time.y * _RAC_WindParams.y;
    float phase = dot(pivotWS.xz, float2(0.37, 0.61));
    // Lắc chính cả cây + gợn lá nhỏ theo vị trí đỉnh
    float main  = sin(t + phase) * 0.6 + sin(t * 0.43 + phase * 1.7) * 0.4 + 0.35;
    float flutter = sin(t * _RAC_WindParams.z + dot(posWS, float3(2.1, 1.3, 1.7))) * 0.15;

    float3 dirWS = float3(_RAC_WindDir.x, 0, _RAC_WindDir.z);
    float3 offsetWS = dirWS * (main * bend * strength) + float3(0, flutter * h * strength * 0.5, 0);
    float3 offsetOS = TransformWorldToObjectDir(offsetWS, false);
    return positionOS + offsetOS;
}

// Mask rêu: mặt hướng lên trời + noise loang theo world XZ.
half RAC_MossMask(float3 positionWS, half3 normalWS, half baseLuma)
{
    half amount = (half)_RAC_MossParams.x;
    if (amount <= 0.001h) return 0;
    half up = normalWS.y;
    half n = (half)(RAC_Noise(positionWS.xz * _RAC_MossParams.w) * 0.65 + RAC_Noise(positionWS.xz * _RAC_MossParams.w * 3.1) * 0.35);
    // Rêu bám hốc tối trước (baseLuma thấp) cho mép tự nhiên
    half h = up + (n - 0.5h) * 0.6h + (0.5h - baseLuma) * 0.35h;
    half threshold = 1.0h - amount * 1.4h;
    return saturate((h - threshold) * (half)_RAC_MossParams.y);
}

#endif
