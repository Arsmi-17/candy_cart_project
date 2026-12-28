#ifndef CANDYKART_KART_TINT_INCLUDED
#define CANDYKART_KART_TINT_INCLUDED

// Rebuilds the recolourable parts of a kart frame from Tools/kart3d's mask pass and lays the
// detail pass over them. Plain HLSL so the sprite (URP 2D) and UI shaders can share it.
//
//   detail  the frame minus the tintable surfaces (sticker border included), straight alpha
//   mask    R = kart body tone, G = helmet tone (lit / shadow code), B = highlight, A = coverage
//
// The maths is the toon material's in build_kart.py, done in linear like Blender does it:
//   lit = colour, shadow = lerp(colour * shade, lilac, mix), plus a hard highlight added on top.
// The two passes split coverage exactly, so the colour is the sum of both, premultiplied.

static const float CK_MaskShadowCode = 0.2140;   // MASK_SHADOW in build_kart.py (linear)

float3 CK_ToLinear(float3 c)
{
    float3 lo = c / 12.92;
    float3 hi = pow(max((c + 0.055) / 1.055, 0.0), 2.4);
    return lerp(lo, hi, step(0.04045, c));
}

float3 CK_ToSrgb(float3 c)
{
    float3 lo = c * 12.92;
    float3 hi = 1.055 * pow(max(c, 0.0), 1.0 / 2.4) - 0.055;
    return lerp(lo, hi, step(0.0031308, c));
}

// Returns premultiplied colour. Colours come in as sRGB (the project renders in Gamma space).
float4 CK_KartTint(float4 detail, float4 mask, float3 kartSrgb, float3 helmetSrgb, float3 lilacSrgb,
                   float shade, float shadowMix, float highlight)
{
    float isKart = step(mask.g, mask.r);
    float codeLin = CK_ToLinear(max(mask.r, mask.g).xxx).x;
    float t = saturate((codeLin - CK_MaskShadowCode) / (1.0 - CK_MaskShadowCode));

    float3 baseLin = CK_ToLinear(lerp(helmetSrgb, kartSrgb, isKart));
    float3 shadowLin = lerp(baseLin * shade, CK_ToLinear(lilacSrgb), shadowMix);
    float3 lin = lerp(shadowLin, baseLin, t) + highlight * CK_ToLinear(mask.bbb).x;
    float3 tinted = CK_ToSrgb(saturate(lin));

    float3 premul = detail.rgb * detail.a + tinted * mask.a;
    return float4(premul, saturate(detail.a + mask.a));
}

#endif
