// 08. Eight surface charts in room/object coordinates, independent of the camera.
#if defined(SURFACE_TEACHER) || defined(FIELD_ENCODE) || defined(FIELD_SHADE) || defined(FIELD_VIEW)
float2 localXZ(float2 d)
{
    float c=Center[5].w, s=HalfSize[5].w;
    return float2(c*d.x-s*d.y,s*d.x+c*d.y);
}
float2 worldXZ(float2 d)
{
    float c=Center[5].w, s=HalfSize[5].w;
    return float2(c*d.x+s*d.y,-s*d.x+c*d.y);
}

void surfacePoint(uint chart, float2 uv, out float3 p, out float3 n, out int id)
{
    float2 t=uv*2-1;
    id=chart<6 ? chart : chart-1;
    if (chart==0 || chart==1)
    {
        p=float3(t.x,2*chart,t.y);
        n=float3(0,chart==0 ? 1:-1,0);
    }
    else if (chart==2) { p=float3(t.x,1+t.y,1); n=float3(0,0,-1); }
    else if (chart<5)
    {
        p=float3(chart==3 ? -1:1,1+t.y,t.x);
        n=float3(-p.x,0,0);
    }
    else if (chart<7)
    {
        float2 offset=chart==5 ? float2(t.x,-1):float2(-1,t.x);
        p=Center[5].xyz;
        p.xz+=worldXZ(offset*HalfSize[5].xz);
        p.y+=t.y*HalfSize[5].y;
        n=0;
        n.xz=worldXZ(chart==5 ? float2(0,-1) : float2(-1,0));
    }
    else
    {
        float angle=t.x*PI, lat=t.y*(PI*.5);
        n=float3(sin(angle)*cos(lat),sin(lat),-cos(angle)*cos(lat));
        p=Sphere.xyz+Sphere.w*n;
    }
}
#endif

#if defined(SURFACE_TEACHER) || defined(FIELD_ENCODE) || defined(FIELD_SHADE)
struct ShadowInput { float4 v[6]; };

// Signed clearances retain how close a light direction passes to an occluder.
// This pass has no binary ray/occluder visibility decisions.
ShadowInput shadowFeatures(float3 p,float3 n,int id,out float freeLight)
{
    float3 l=float3(Lamp.x,2,Lamp.y)-p;
    float3 ball=Sphere.xyz-p;
    float2 q=localXZ(p.xz-Center[5].xz);
    float2 halfBox=HalfSize[5].xz;
    float ymax=Center[5].y+HalfSize[5].y;
    float stop=saturate((ymax-p.y)/max(l.y,.001));
    float3 dir=l*rsqrt(dot(l,l)+1e-6);
    float features[24];
    features[0]=dir.x; features[1]=dir.y; features[2]=dir.z;
    features[3]=dot(n,dir);
    features[4]=p.y;
    features[5]=rsqrt(dot(l,l)+.01);
    freeLight=0;
    [unroll] for (uint j=0;j<9;j++)
    {
        float2 k=float2(j%3u,j/3u)-1;
        float3 d=l;
        d.xz+=k*.7745966692*Lamp.zw;
        float r2=max(.00001,dot(d,d));
        float2 weights=(8-3*abs(k))/18;
        freeLight+=weights.x*weights.y*max(0,dot(n,d))*max(0,d.y)/(r2*r2);

        float t=saturate(dot(ball,d)/r2);
        float margin=length(ball-t*d)-Sphere.w;
        features[6+j]=id==6 ? 1 : margin/(abs(margin)+.18*t+.006);

        // Separating axes of the horizontal ray segment below the top of the box.
        float2 ray=localXZ(d.xz);
        float2 mid=ray*(stop*.5);
        float2 a=abs(q+mid)-abs(mid)-halfBox;
        float2 perp=float2(-ray.y,ray.x);
        float sep=abs(dot(q,perp))-dot(halfBox,abs(perp));
        float box=max(max(a.x,a.y),sep*rsqrt(dot(ray,ray)+1e-5));
        box=max(box,p.y-ymax);
        float along=clamp(-dot(q,ray)/(dot(ray,ray)+.0001),0,stop);
        features[15+j]=id==5 ? 1 : box/(abs(box)+.18*along+.006);
    }
    freeLight*=4*Lamp.z*Lamp.w/PI;
    ShadowInput x;
    [unroll] for(uint h=0;h<6;h++)
        x.v[h]=float4(features[4*h],features[4*h+1],features[4*h+2],features[4*h+3]);
    return x;
}
#endif

#if defined(FIELD_ENCODE) || defined(FIELD_SHADE)
// Packed output-major rows with input normalization folded into layer one.
StructuredBuffer<float4> ShadowWeights;
float surfaceDirect(float3 p,float3 n,int id)
{
    if (id==1) return 0;
    float base;
    ShadowInput x=shadowFeatures(p,n,id,base);
    float4 a[6], b[6], c[4];
    [unroll] for (uint j=0;j<24;j++)
    {
        float z=ShadowWeights[144+j/4][j%4];
        [unroll] for (uint i=0;i<6;i++) z+=dot(x.v[i],ShadowWeights[6*j+i]);
        a[j/4][j%4]=z/(1+exp(-z));
    }
    [unroll] for (uint k=0;k<24;k++)
    {
        float z=ShadowWeights[294+k/4][k%4];
        [unroll] for (uint m=0;m<6;m++) z+=dot(a[m],ShadowWeights[150+6*k+m]);
        b[k/4][k%4]=z/(1+exp(-z));
    }
    [unroll] for (uint h=0;h<16;h++)
    {
        float z=ShadowWeights[396+h/4][h%4];
        [unroll] for (uint l=0;l<6;l++) z+=dot(b[l],ShadowWeights[300+6*h+l]);
        c[h/4][h%4]=z/(1+exp(-z));
    }
    float pred=ShadowWeights[404].x;
    [unroll] for (uint r=0;r<4;r++) pred+=dot(c[r],ShadowWeights[400+r]);
    float amp=max(0,(pred+1)*.5);
    return base*min(1.05,amp*amp);
}
#endif

#ifdef SURFACE_TEACHER
RWStructuredBuffer<float> ShadowData;
uint PoseIndex, LightPaths;
[numthreads(8,8,1)]
void SurfaceExamples(uint3 tid : SV_DispatchThreadID)
{
    uint index=tid.x+64*tid.y;
    uint rng=(PoseIndex*4096u+index+1)*0x9E3779B9u;
    float2 uv=draw2(rng);
    uint choice=index%16;
    uint chart=choice<6 ? 0 : (choice<12 ? 2+(choice-6)/2 : (choice<14 ? 7 : choice-9));
    float3 p,n;
    int id;
    surfacePoint(chart,uv,p,n,id);
    float base;
    ShadowInput x=shadowFeatures(p,n,id,base);
    uint start=index*26;
    [unroll] for(uint j=0;j<24;j++) ShadowData[start+j]=x.v[j/4][j%4];
    // Skip floor hidden inside the block and receivers facing away from the lamp.
    if (base<.00005 || (id==0 && all(abs(localXZ(p.xz-Center[5].xz))<HalfSize[5].xz)))
    {
        ShadowData[start+24]=-1;
        ShadowData[start+25]=0;
        return;
    }
    float total=0;
    [loop] for (uint k=0;k<LightPaths;k++)
    {
        float2 sampleUV=float2((k+.5)/LightPaths,frac((k+.5)*.61803398875));
        total+=directAt(p+n*EPS,n,sampleUV);
    }
    ShadowData[start+24]=base;
    ShadowData[start+25]=total/(LightPaths*Emission);
}
#endif
