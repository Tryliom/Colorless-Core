#ifndef COLORLESS_RAY_BEND_INCLUDED
#define COLORLESS_RAY_BEND_INCLUDED

// Visual bend of a ray body, driven per renderer by Ray (MaterialPropertyBlock).
// Left to zero (any other renderer using this shader), the sprite is drawn untouched.
// The curve is computed per pixel from the world position, so it stays smooth whatever the mesh of the sprite is
// (one tiled quad or one quad per tile).

// xy: world origin of the ray, zw: world direction of the ray (normalized)
float4 _RayBendFrame;
// x: offset of the tip (world), y: length of the ray (world), z: wave amplitude (world), w: wave frequency (radians per world unit)
float4 _RayBendShape;
// x: half height of the sprite (world, <= 0 disables the bend), y: min V of the sprite, z: max V of the sprite, w: snap of the offset (world, 0 = smooth)
float4 _RayBendSprite;
// x: wave phase (radians), y: margin added on each side of the sprite to draw the bent part (world)
float4 _RayBendWave;

// Offset of the ray at the given distance from its origin, along its normal (world units).
float RayBendOffset(float distance)
{
    float t = saturate(distance / max(_RayBendShape.y, 0.0001));
    float curve = _RayBendShape.x * t * t;
    float wave = _RayBendShape.z * t * sin(distance * _RayBendShape.w - _RayBendWave.x);

    return curve + wave;
}

// Vertex stage: pushes the edges of the sprite away from the ray axis so the bent body has room to be drawn.
void RayBendVertex_float(float3 PositionOS, out float3 Out)
{
    Out = PositionOS;

    if (_RayBendSprite.x <= 0.0 || _RayBendWave.y <= 0.0)
    {
        return;
    }

    float3 positionWS = TransformObjectToWorld(PositionOS);
    float2 normal = float2(-_RayBendFrame.w, _RayBendFrame.z);
    float side = dot(positionWS.xy - _RayBendFrame.xy, normal) >= 0.0 ? 1.0 : -1.0;
    float2 deltaWS = normal * side * _RayBendWave.y;

    // Back to object space with the inverse of the XY block only: the sprites of a ray have a Z scale of 0
    // (see Ray.UpdateYVariation), so the full world to object matrix is singular and would give NaN.
    float4x4 objectToWorld = GetObjectToWorldMatrix();
    float2x2 xy = float2x2(objectToWorld._m00, objectToWorld._m01, objectToWorld._m10, objectToWorld._m11);
    float determinant = xy._m00 * xy._m11 - xy._m01 * xy._m10;

    if (abs(determinant) < 1e-8)
    {
        return;
    }

    float2x2 inverseXY = float2x2(xy._m11, -xy._m01, -xy._m10, xy._m00) / determinant;

    Out.xy += mul(inverseXY, deltaWS);
}

// Fragment stage: samples the straight sprite shifted by the curve offset, Mask is 0 outside the bent body.
void RayBendUV_float(float2 UV, float3 PositionWS, out float2 OutUV, out float Mask)
{
    OutUV = UV;
    Mask = 1.0;

    float halfHeight = _RayBendSprite.x;

    if (halfHeight <= 0.0)
    {
        return;
    }

    float2 direction = _RayBendFrame.zw;
    float2 normal = float2(-direction.y, direction.x);
    float2 relative = PositionWS.xy - _RayBendFrame.xy;
    float offset = RayBendOffset(dot(relative, direction));

    if (_RayBendSprite.w > 0.0)
    {
        offset = round(offset / _RayBendSprite.w) * _RayBendSprite.w;
    }

    float v = (dot(relative, normal) - offset) / (2.0 * halfHeight) + 0.5;

    Mask = step(0.0, v) * step(v, 1.0);
    OutUV.y = lerp(_RayBendSprite.y, _RayBendSprite.z, saturate(v));
}

void RayBendVertex_half(half3 PositionOS, out half3 Out)
{
    float3 result;

    RayBendVertex_float(PositionOS, result);
    Out = result;
}

void RayBendUV_half(half2 UV, half3 PositionWS, out half2 OutUV, out half Mask)
{
    float2 uv;
    float mask;

    RayBendUV_float(UV, PositionWS, uv, mask);
    OutUV = uv;
    Mask = mask;
}

#endif
