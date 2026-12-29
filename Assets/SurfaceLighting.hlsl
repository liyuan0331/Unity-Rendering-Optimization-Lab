// 08. Paint eight independent charts first. No visibility buffer or history.
#ifdef FIELD_SHADE
[numthreads(8,8,1)]
#ifdef WALK_SHADE
void WalkShade(uint3 tid : SV_DispatchThreadID)
#else
void SurfaceShade(uint3 tid : SV_DispatchThreadID)
#endif
{
    uint chart=tid.x/GridSize+4*(tid.y/GridSize);
    float2 uv=(tid.xy%GridSize)/(float)(GridSize-1);
    float3 p,n;
    int id;
#ifdef WALK_SHADE
    if (chart==11) return;
    if (chart>=8) walkBlockPoint(chart,uv,p,n,id);
    else
#endif
    surfacePoint(chart,uv,p,n,id);
    // Continue the exposed floor a fraction past the block footprint. This
    // keeps bilinear filtering from mixing in light from inside a solid.
    if (chart==0)
    {
        float2 q=localXZ(p.xz-Center[5].xz);
        // A quarter texel outside the footprint avoids grazing the solid.
        float2 extent=HalfSize[5].xz+.5/(GridSize-1);
        float2 gap=extent-abs(q);
        if (min(gap.x,gap.y)>0)
        {
            if (gap.x<gap.y) q.x=(q.x<0 ? -1:1)*extent.x;
            else q.y=(q.y<0 ? -1:1)*extent.y;
            p.xz=Center[5].xz+worldXZ(q);
        }
    }
    float3 rgb=0;
    if (Mode!=0)
    {
        float3 unused;
        decodeAt(p,n,id,rgb,unused);
    }
    // 10 can switch the mesh material between direct and full lighting
    // without repainting the atlas. The 08/09 view kernels only use RGB.
    float direct=Mode==2 ? 0 : Emission*surfaceDirect(p,n,id);
    GridOut[tid.xy]=float4(rgb+Reflectance[id].rgb*direct,direct);
}
#endif

#ifdef FIELD_VIEW
SamplerState samplerGridIn;
float2 chartUV(int face,float3 p,float3 n)
{
    if (face<2) return p.xz*.5+.5;
    if (face<5) return float2((face==2 ? p.x:p.z)+1,p.y)*.5;
    if (face<7)
    {
        float2 q=localXZ(p.xz-Center[5].xz)/HalfSize[5].xz;
        return float2(face==5 ? q.x:q.y,(p.y-Center[5].y)/HalfSize[5].y)*.5+.5;
    }
    return .5+float2(atan2(n.x,-n.z)*(.5/PI),asin(clamp(n.y,-1,1))/PI);
}
#ifdef WALK_VIEW
float4 readSurface(float2 px)
{
    float3 p,n;
    int face=walkHit(px,p,n);
    if (face>=11) return float4(outsideColor(face-3),face);
    float2 uv=face<8 ? chartUV(face,p,n):walkBlockUV(face,p);
    float2 tile=float2((uint)face & 3u,(uint)face >> 2u);
    float2 at=tile*GridSize+.5+saturate(uv)*(GridSize-1);
    float3 rgb=GridIn.SampleLevel(samplerGridIn,at/float2(GridSize*4,GridSize*3),0).rgb;
    return float4(rgb,face);
}
#else
// The fixed room is an open box with a thin front lip. Test its opening
// and exit plane once instead of intersecting five separate wall solids.
int cameraHit(float2 px,out float3 p,out float3 n)
{
    float2 uv=2*px/Height-1;
    float3 d=normalize(Forward.xyz+Right.xyz*uv.x+Up.xyz*uv.y);
    float3 o=Eye.xyz;
    p=o; n=0;
    float2 front=abs(o.xy+d.xy*((-1-o.z)/d.z)-float2(0,1));
    float high=max(front.x,front.y);
    if (high>1) return high<=1.01 && min(front.x,front.y)<=1 ? 10:9;

    float2 farXY=(1-sign(d.xy)*(o.xy-float2(0,1)))/max(abs(d.xy),1e-8);
    float farZ=(1-o.z)/d.z;
    float t=min(farZ,min(farXY.x,farXY.y));
    int face=(t==farZ) ? 2 : (t==farXY.x ? (d.x<0 ? 3:4) : (d.y<0 ? 0:1));
    float3 bn;
    float block=hitBox(o,d,5,bn);
    if (block<t)
    {
        face=bn.x<-.5 ? 6:5;
        t=block;
    }
    float ball=hitSphere(o,d);
    if (ball<t)
    {
        t=ball;
        face=7;
    }
    p=o+t*d;
    n=(p-Sphere.xyz)/Sphere.w;
    return emitter(face,p) ? 8:face;
}

float4 readSurface(float2 px)
{
    float3 p,n;
    int face=cameraHit(px,p,n);
    if (face>=8) return float4(outsideColor(face),face);
    float2 tile=float2((uint)face & 3u,(uint)face >> 2u);
    float2 at=tile*GridSize+.5+saturate(chartUV(face,p,n))*(GridSize-1);
    float3 light=GridIn.SampleLevel(samplerGridIn,at/float2(GridSize*4,GridSize*2),0).rgb;
    return float4(light,face);
}
#endif

// Share the corner samples between adjacent pixels. Only mixed footprints
// need four independent interior samples. Never blend across chart borders.
groupshared float4 corners[17*17];
[numthreads(16,16,1)]
#ifdef WALK_VIEW
void WalkView(uint3 tid : SV_DispatchThreadID, uint3 cell : SV_GroupThreadID, uint lane : SV_GroupIndex)
#else
void SurfaceView(uint3 tid : SV_DispatchThreadID, uint3 cell : SV_GroupThreadID, uint lane : SV_GroupIndex)
#endif
{
    uint i=cell.x+cell.y*17;
    corners[i]=readSurface(tid.xy);
    if (lane<33)
    {
        uint2 edge=lane<17 ? uint2(lane,16) : uint2(16,lane-17);
        corners[edge.x+17*edge.y]=readSurface(tid.xy-cell.xy+edge);
    }
    GroupMemoryBarrierWithGroupSync();
    float4 a=corners[i], b=corners[i+1], c=corners[i+17], e=corners[i+18];
    float3 rgb;
    [branch] if (a.w==b.w && a.w==c.w && a.w==e.w)
        rgb=(a.rgb+b.rgb+c.rgb+e.rgb)*.25;
    else
    {
        rgb=0;
        [loop] for (uint j=0;j<4;j++)
            rgb+=readSurface(tid.xy+(float2(j&1u,j>>1u)+.5)*.5).rgb;
        rgb*=.25;
    }
    if (Mode<=1)
    {
        rgb=saturate((rgb*(2.51*rgb+.03))/(rgb*(2.43*rgb+.59)+.14));
        rgb=pow(rgb,1.0/2.2);
    }
    LiveFrame[tid.xy]=float4(rgb,1);
}
#endif
