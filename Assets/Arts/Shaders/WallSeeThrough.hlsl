#ifndef WALL_SEE_THROUGH_INCLUDED
#define WALL_SEE_THROUGH_INCLUDED

// These three values are set every frame by SeeThroughHole.cs (on the Main Camera).
float4 _HolePos;    // xy = where Shebu is on screen (0 to 1, like viewport position)
float  _HoleSize;   // radius of the hole in screen units (0 = no hole)
float  _HoleDepth;  // distance from the camera to Shebu

// Returns Alpha: 0 = cut this pixel away (inside the hole), 1 = keep the wall.
// Softness (0 to 1) is how wide the dithered fuzzy edge is.
void WallHole_float(float3 WorldPos, float Softness, out float Alpha)
{
    Alpha = 1.0;

    // Never cut holes in shadows: the shadow pass looks from the light, not the camera.
    #if defined(SHADERPASS) && defined(SHADERPASS_SHADOWCASTER)
        #if SHADERPASS == SHADERPASS_SHADOWCASTER
            return;
        #endif
    #endif

    // No hole right now, the wall stays fully solid.
    if (_HoleSize <= 0.0001)
        return;

    // Only cut walls that are in FRONT of Shebu (closer to the camera than he is).
    if (distance(_WorldSpaceCameraPos, WorldPos) >= _HoleDepth)
        return;

    // Where is this pixel on screen? (0 to 1, bottom-left is 0,0)
    float4 clipPos = TransformWorldToHClip(WorldPos);
    float2 screenPos;
    screenPos.x = clipPos.x / clipPos.w * 0.5 + 0.5;
    screenPos.y = clipPos.y / clipPos.w * 0.5 * _ProjectionParams.x + 0.5;

    // Distance to the hole center, stretched by the screen shape so the hole is round.
    float aspect = _ScreenParams.x / _ScreenParams.y;
    float2 offset = (screenPos - _HolePos.xy) * float2(aspect, 1.0);
    float dist = length(offset);

    // 1 in the middle of the hole, fading to 0 at the edge.
    float edgeWidth = max(_HoleSize * Softness, 0.0001);
    float inside = saturate((_HoleSize - dist) / edgeWidth);

    // Dither pattern: makes the edge look soft instead of a hard cut-out.
    static const float bayer[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
    uint2 pixel = (uint2)(screenPos * _ScreenParams.xy) % 4;
    float dither = (bayer[pixel.y * 4 + pixel.x] + 0.5) / 16.0;

    Alpha = (inside > dither) ? 0.0 : 1.0;
}

#endif
