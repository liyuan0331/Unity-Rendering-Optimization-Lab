// Light Lab 06. Only the coefficient pass has access to the trained network.
// Each record holds three geometric vectors and sixteen RGB coefficients.
#if defined(LIGHTLAB_COEFFICIENTS) || defined(LIGHTLAB_DECODE)
static const uint RecordSize=19;
#endif

#ifdef LIGHTLAB_COEFFICIENTS
RWStructuredBuffer<float3> RegionData;
[numthreads(64,1,1)]
void RegionCoefficients(uint3 tid : SV_DispatchThreadID)
{
    if (tid.x >= (uint)QueryCount) return;
    uint pixel=QueryIds[tid.x];
    float2 xy=float2(pixel%Width,pixel/Width);
    float3 p,n;
    int id;
    if (!firstSurface((2*(xy+.5)-float2(Width,Height))/Height,p,n,id)) return;
    PointInput features=pointInput(p,n,id);
    float3 prediction[16];
    predictLight(features,prediction);
    uint index=RecordSize*tid.x;
    RegionData[index]=p;
    RegionData[index+1]=features.v[3].xyz;
    RegionData[index+2]=float3(features.v[3].w,features.v[4].w,features.v[5].w);
    [unroll] for (uint r=0; r<16; r++) RegionData[index+3+r]=prediction[r];
}
#endif

#ifdef LIGHTLAB_DECODE
StructuredBuffer<float3> Records;
StructuredBuffer<uint> FaceStart;
RWStructuredBuffer<float3> RegionResult, ConstantResult;

#ifdef LIVE_SHADE
void decodeAt(float3 p, float3 n, int id, out float3 result, out float3 constantOnly)
#else
void decodeSurface(float2 uv, out float3 result, out float3 constantOnly)
#endif
{
    result=constantOnly=0;
#ifndef LIVE_SHADE
    float3 p,n;
    int id;
    if (!firstSurface(uv,p,n,id)) return;
#endif
    uint face=(id==6 ? 7 : (id==5 && n.x<-.5 ? 6 : id));
#ifdef WALK_SHADE
    if (id==5) face=walkBlockFace(n);
#endif
    float3 q=blockSpace(p);
    float gapBox=length(clamp(q,-HalfSize[5].xyz,HalfSize[5].xyz)-q);
    float gapBall=max(0,length(p-Sphere.xyz)-Sphere.w);
    float4 edge=exp(float4(-5,-5,-5,-3)*roomEdges(p,id));
    float3 more=float3(edge.w,exp(-10*gapBall),exp(-10*gapBox));
    float total=0;
    // Partition of unity on the same visible surface. Both controls use
    // the same world-space kernel, including its 0.18 unit length scale.
    [loop] for (uint i=FaceStart[face]; i<FaceStart[face+1]; i++)
    {
        uint index=i*RecordSize;
        float3 offset=p-Records[index];
        float dist2=dot(offset,offset);
        float w=rcp(.18*.18+dist2);
        w=w*w*w;
        // Limit quadratic extrapolation to the training radius.
        float3 d=3*offset*min(1,.6*rsqrt(max(dist2,1e-8)));
        float3 u=edge.xyz-Records[index+1], v=more-Records[index+2];
        uint k=index+3;
        float3 base=Records[k];
        float3 delta=Records[k+1]*d.x+Records[k+2]*d.y+Records[k+3]*d.z
                    +Records[k+4]*u.x+Records[k+5]*u.y+Records[k+6]*u.z
                    +Records[k+7]*v.x+Records[k+8]*v.y+Records[k+9]*v.z
                    +Records[k+10]*(d.x*d.x)+Records[k+11]*(d.y*d.y)+Records[k+12]*(d.z*d.z)
                    +Records[k+13]*(d.x*d.y)+Records[k+14]*(d.y*d.z)+Records[k+15]*(d.z*d.x);
        constantOnly+=w*base;
        result+=w*(base+delta);
        total+=w;
    }
    float3 scale=Emission*Reflectance[id].rgb;
    float3 a=max(0,result/total+3)/30;
    float3 b=max(0,constantOnly/total+3)/30;
    result=scale*a*a;
    constantOnly=scale*b*b;
}

#ifndef LIVE_SHADE
[numthreads(8,8,1)]
void RegionRender(uint3 tid : SV_DispatchThreadID)
{
    uint2 xy=tid.xy;
    uint index=xy.x+xy.y*Width;
    uint2 mask=coverageAt(xy);
    float3 color=0, flatColor=0;
    if (any(mask))
    {
        uint grid=any(mask & 0x40404040u) ? 1 : 4;
        [loop] for (uint j=0; j<grid*grid; j++)
        {
            float2 offset=(float2(j%grid,j/grid)+.5)/grid;
            float3 a,b;
            decodeSurface((2*(xy+offset)-float2(Width,Height))/Height,a,b);
            color+=a;
            flatColor+=b;
        }
        color/=grid*grid;
        flatColor/=grid*grid;
    }
    RegionResult[index]=color;
    ConstantResult[index]=flatColor;
}
#endif
#endif
