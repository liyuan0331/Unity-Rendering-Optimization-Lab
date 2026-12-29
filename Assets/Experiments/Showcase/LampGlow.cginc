#ifndef YUAN_LAMP_GLOW_INCLUDED
#define YUAN_LAMP_GLOW_INCLUDED

// Keep the original projected halo footprint, independent of its depth test.
static const float2 GlowOffset = float2(0,-.17);
static const float GlowRadius = 1.57;
static const float GlowFront = .52;

float lampFade(float d){
    return (.95+.09*sin(_Angle*3+d))*(1-.18*smoothstep(25,118,d));
}
float3 lampGlow(float2 q,float fade){
    float r=dot(q,q);
    float glow=.24*exp(-r*7.7)+.073*exp(-r*3.5);
    return float3(1,.32,.067)*glow*fade*saturate(2-2*r);
}
// Project a paper point onto the same plane used for the glow footprint.
// Divide after perspective interpolation so the edge matches at every LOD.
float4 paperGlowCoord(float3 centerVS,float3 pointVS,float size){
    float d=-centerVS.z;
    float2 origin=centerVS.xy+size*GlowOffset;
    float2 q=pointVS.xy*(d-GlowFront*size)+pointVS.z*origin;
    return float4(q/(size*GlowRadius),-pointVS.z,lampFade(d));
}
float3 paperGlow(float4 coord){
    return lampGlow(coord.xy/coord.z,coord.w);
}
float4 outerGlowClip(float3 centerVS,float size,float2 corner){
    float d=-centerVS.z;
    float2 xy=centerVS.xy+size*(corner*GlowRadius+GlowOffset);
    // A unit sphere can reach through the next lantern. Bound the rotating
    // mesh in view Z instead. Including folds and sway, half-depth is below
    // .65 * scale for all meshes and .58 world units for all three variants
    // (the widest paper is the smallest scale). Keep the original depth for
    // distant atlas cards. Only Z changes, never the projected glow radius.
    float shell=min(.65*size,.58);
    float back=d+lerp(shell,size,smoothstep(12.0,21.0,d));
    return mul(UNITY_MATRIX_P,float4(xy*(back/(d-GlowFront*size)),-back,1));
}
#endif
