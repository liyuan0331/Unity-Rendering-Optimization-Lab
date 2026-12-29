// 07. Surface-attached centers. One group per center, one lane per neuron.
// Weights are transposed once on upload so neighboring lanes read neighboring floats.
#ifdef LIVE_ENCODE
StructuredBuffer<float4> Anchors;
groupshared float3 A[64], B[64];

[numthreads(64,1,1)]
#ifdef FIELD_ENCODE
void SurfaceEncode(uint3 group : SV_GroupID, uint lane : SV_GroupIndex)
#else
void LiveEncode(uint3 group : SV_GroupID, uint lane : SV_GroupIndex)
#endif
{
    uint site=group.x;
    uint start=site*RecordSize;
    if (lane==0)
    {
        float4 anchor=Anchors[site*2], face=Anchors[site*2+1];
        int id=(int)face.w;
        float3 p=anchor.xyz, n=face.xyz;
        if (anchor.w==1) p.xz+=Sphere.xz;
        if (id==6)
        {
#ifdef FIELD_ENCODE
            n.z=-n.z; // Fixed object frame, including the hidden hemisphere.
#else
            float3 view=normalize(Eye.xyz-Sphere.xyz);
            float3 horizontal=normalize(cross(view,float3(0,1,0)));
            n=n.x*horizontal+n.y*cross(horizontal,view)+n.z*view;
#endif
            p=Sphere.xyz+Sphere.w*n;
        }
        PointInput x=pointInput(p,n,id);
        RegionData[start]=p;
        RegionData[start+1]=x.v[3].xyz;
        RegionData[start+2]=float3(x.v[3].w,x.v[4].w,x.v[5].w);
        [unroll] for (uint j=0;j<32;j++) A[j]=x.v[j/4][j%4];
        A[10]=Reflectance[3].rgb;
        A[11]=Reflectance[4].rgb;
    }
    GroupMemoryBarrierWithGroupSync();
    float3 z=Model[32*64+lane];
    [unroll] for (uint i=0;i<32;i++) z+=A[i]*Model[i*64+lane];
    B[lane]=silu(z);
    GroupMemoryBarrierWithGroupSync();
    z=Model[2112+64*64+lane];
    [unroll] for (uint h=0;h<64;h++) z+=B[h]*Model[2112+h*64+lane];
    A[lane]=silu(z);
    GroupMemoryBarrierWithGroupSync();
    z=Model[6272+64*64+lane];
    [unroll] for (uint k=0;k<64;k++) z+=A[k]*Model[6272+k*64+lane];
    B[lane]=silu(z);
    GroupMemoryBarrierWithGroupSync();
    if (lane<16)
    {
        z=Model[10432+64*16+lane];
        [unroll] for (uint r=0;r<64;r++) z+=B[r]*Model[10432+r*16+lane];
        RegionData[start+3+lane]=z;
    }
}
#endif

#if defined(LIVE_SHADE) || defined(LIVE_RESOLVE)
uint GridSize;
// IDs 0..7 correspond to the same eight faces used in 06.
int visibleFace(float2 uv, out float3 p, out float3 n, out int id)
{
    float3 d=normalize(Forward.xyz+Right.xyz*uv.x+Up.xyz*uv.y);
    float t=closest(Eye.xyz,d,id,n);
    p=Eye.xyz+t*d;
    if (t>=1000) return 9;
    if (emitter(id,p)) return 8;
    if (id<5 && id!=2 && n.z<-.99) return 10;
    return id==6 ? 7 : (id==5 && n.x<-.5 ? 6 : id);
}
float3 outsideColor(int face)
{
    if (Mode==2) return 0;
    return face==8 ? Emission : (face==9 ? float3(.006,.008,.012) : 0);
}
#endif

#ifdef LIVE_SHADE
RWTexture2D<float4> GridOut;
[numthreads(8,8,1)]
void LiveShade(uint3 tid : SV_DispatchThreadID)
{
    float3 p,n;
    int id;
    int face=visibleFace(2*(tid.xy+.5)/GridSize-1,p,n,id);
    float3 rgb=0;
    if (face<8)
    {
        if (Mode!=0)
        {
            float3 unused;
            decodeAt(p,n,id,rgb,unused);
        }
        if (Mode!=2)
        {
            // Fixed low-discrepancy quadrature, no per-frame random seed.
            float direct=0;
            [loop] for (uint j=0;j<96;j++)
            {
                float2 uv=float2((j+.5)/96,frac((j+.5)*.61803398875));
                direct+=directAt(p+n*EPS,n,uv);
            }
            rgb+=Reflectance[id].rgb*(direct/96);
        }
    }
    else rgb=outsideColor(face);
    GridOut[tid.xy]=float4(rgb,face);
}
#endif

#ifdef LIVE_RESOLVE
Texture2D<float4> GridIn;
RWTexture2D<float4> LiveFrame;

float3 resolveEdge(float2 px, float4 a, float4 b, float4 c, float4 e, float4 weights, int2 cell)
{
    float3 p,n;
    int id;
    int face=visibleFace(2*px/Height-1,p,n,id);
    if (face>=8) return outsideColor(face);
    float4 w=weights*float4(a.w==face,b.w==face,c.w==face,e.w==face);
    float sum=dot(w,1);
    if (sum>1e-6) return (a.rgb*w.x+b.rgb*w.y+c.rgb*w.z+e.rgb*w.w)/sum;
    // At a thin silhouette there may be no matching bilinear tap.
    [loop] for (int y=-1;y<=2;y++)
    [loop] for (int x=-1;x<=2;x++)
    {
        float4 tap=GridIn[clamp(cell+int2(x,y),0,(int)GridSize-1)];
        if (tap.w==face) return tap.rgb;
    }
    return 0;
}

[numthreads(8,8,1)]
void LiveResolve(uint3 tid : SV_DispatchThreadID)
{
    float2 center=tid.xy+.5;
    float2 at=center*GridSize/Height-.5;
    int2 cell=int2(floor(at));
    int2 lo=max(0,cell), hi=min((int)GridSize-1,cell+1);
    float4 a=GridIn[lo], b=GridIn[int2(hi.x,lo.y)];
    float4 c=GridIn[int2(lo.x,hi.y)], e=GridIn[hi];
    float2 f=frac(at);
    float3 rgb;
    [branch] if (a.w==b.w && a.w==c.w && a.w==e.w)
        rgb=lerp(lerp(a.rgb,b.rgb,f.x),lerp(c.rgb,e.rgb,f.x),f.y);
    else
    {
        float4 weights=float4(1-f.x,f.x,1-f.x,f.x)*float4(1-f.y,1-f.y,f.y,f.y);
        rgb=0;
        [loop] for (uint j=0;j<4;j++)
            rgb+=resolveEdge(tid.xy+(float2(j&1u,j>>1u)+.5)*.5,a,b,c,e,weights,cell);
        rgb*=.25;
    }
    // Linear output is used only for the accuracy and temporal checks.
    if (Mode<=1)
    {
        rgb=saturate((rgb*(2.51*rgb+.03))/(rgb*(2.43*rgb+.59)+.14));
        rgb=pow(rgb,1.0/2.2);
    }
    LiveFrame[tid.xy]=float4(rgb,1);
}
#endif
