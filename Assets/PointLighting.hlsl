#if defined(LIGHTLAB_TEACHER) || defined(LIGHTLAB_MODEL) || defined(LIGHTLAB_DECODE)
// One scalar transport function shared by R/G/B. The room, block and sphere
// size stay fixed. Only the side paints, ball location and light location vary.
// The receiver's reflectance and the lamp power are applied after prediction.
struct PointInput { float4 v[8]; };

float3 blockSpace(float3 p)
{
    float c=Center[5].w, s=HalfSize[5].w;
    float3 q=p-Center[5].xyz;
    q.xz=mul(float2x2(c,-s,s,c),q.xz);
    return q;
}

float4 roomEdges(float3 p, int id)
{
    float3 walls=float3(1-abs(p.x),min(p.y,2-p.y),1-p.z);
    if (id==3 || id==4) walls.x=2;
    if (id==0 || id==1) walls.y=2;
    if (id==2) walls.z=2;
    return float4(walls,p.z+1);
}

PointInput pointInput(float3 p, float3 n, int id)
{
    float3 ball=p-Sphere.xyz;
    float3 q=blockSpace(p);
    float3 toBox=clamp(q,-HalfSize[5].xyz,HalfSize[5].xyz)-q;
    float gapBox=length(toBox);
    float gapBall=max(0,length(ball)-Sphere.w);
    float3 light=float3(Lamp.x,2,Lamp.y)-p;
#ifdef FIELD_ENCODE
    float visibility=surfaceDirect(p,n,id);
#else
    float visibility=0;
    [loop] for (uint j=0; j<16; j++)
        visibility+=directAt(p+n*EPS,n,(float2(j%4u,j/4u)+.5)/4);
    visibility/=16*max(Emission,.00001);
#endif
    float3 walls=roomEdges(p,id).xyz;
    float3 ballAxis=ball/max(length(ball),.001);
    float3 boxAxis=toBox/max(gapBox,.001);
    PointInput x;
    x.v[0]=float4(p,n.x);
    x.v[1]=float4(n.yz,Lamp.xy);
    x.v[2]=float4(Sphere.xz,0,0); // Last two entries are the channel's wall reflectances.
    x.v[3]=float4(exp(-5*walls),exp(-3*(p.z+1)));
    x.v[4]=float4(ballAxis*exp(-2*gapBall),exp(-10*gapBall));
    x.v[5]=float4(boxAxis*exp(-2*gapBox),exp(-10*gapBox));
    x.v[6]=float4(light*rsqrt(.04+dot(light,light)),1/(.4+dot(light,light)));
    x.v[7]=float4(visibility/(.025+visibility),exp(-18*min(walls.x,min(walls.y,walls.z))),
                  id==5 ? 1:0,id==6 ? 1:0);
    return x;
}

bool firstSurface(float2 uv, out float3 p, out float3 n, out int id)
{
    float3 d=normalize(Forward.xyz+Right.xyz*uv.x+Up.xyz*uv.y);
    float t=closest(Eye.xyz,d,id,n);
    p=Eye.xyz+t*d;
    return t<1000 && !emitter(id,p) && !(id<5 && id!=2 && n.z<-.99);
}
#endif

#ifdef LIGHTLAB_TEACHER
int SceneIndex, Paths;
RWStructuredBuffer<float> Examples;

// Each example uses a single receiver. Only this offline kernel traces
// secondary rays. Its four-bounce label excludes emission and direct lighting.
[numthreads(8,8,1)]
#ifdef WALK_TEACHER
void WalkExamples(uint3 tid : SV_DispatchThreadID)
#else
void PointExamples(uint3 tid : SV_DispatchThreadID)
#endif
{
    uint index=tid.x+64*tid.y;
    uint rng=(uint(SceneIndex)*4096u+index)*0x9E3779B9u+0xc2514e39u;
    float3 p,n;
    int id;
    uint start=index*33;
    Examples[start+32]=-1;
#ifdef WALK_TEACHER
    if (!walkReceiver(tid.xy,draw2(rng),p,n,id)) return;
#else
    float2 uv=(tid.xy+draw2(rng))/32-1;
    if (!firstSurface(uv,p,n,id)) return;
#endif
    PointInput x=pointInput(p,n,id);
    int ch=min(2,(int)(random01(rng)*3));
    x.v[2].zw=float2(Reflectance[3][ch],Reflectance[4][ch]);
    [unroll] for (uint j=0;j<32;j++) Examples[start+j]=x.v[j/4][j%4];
    float sum=0;
    [loop] for (int sample=0;sample<Paths;sample++)
    {
        float3 o=p+n*EPS, d=bounce(n,draw2(rng));
        float weight=1;
        [loop] for (int k=0;k<4;k++)
        {
            float3 face;
            int hit;
            float t=closest(o,d,hit,face);
            if (t>=1000) break;
            float3 pointHit=o+t*d;
            if (emitter(hit,pointHit)) break;
            o=pointHit+face*EPS;
            weight*=Reflectance[hit][ch];
            sum+=weight*directAt(o,face,draw2(rng));
            d=bounce(face,draw2(rng));
        }
    }
    Examples[start+32]=sum/(Paths*Emission);
}
#endif

#ifdef LIGHTLAB_MODEL
// Same scalar MLP for each wavelength. float3 carries the channels in parallel.
StructuredBuffer<float> Model;
StructuredBuffer<uint> QueryIds;
RWStructuredBuffer<float3> Predictions;
int QueryCount;

float3 silu(float3 x)
{
    return x/(1+exp(-x));
}

// 05 and 06 use the same hidden layer dimensions, with independent weights.
#ifdef LIGHTLAB_COEFFICIENTS
#define LIGHTLAB_OUTPUTS 16
#else
#define LIGHTLAB_OUTPUTS 1
#endif
void predictLight(PointInput x, out float3 prediction[LIGHTLAB_OUTPUTS])
{
    float3 a[64], b[64];
    [loop] for (uint j=0; j<64; j++)
    {
        uint offset=j*33;
        float z=Model[offset+32];
        [unroll] for (uint i=0; i<32; i++) z+=x.v[i/4][i%4]*Model[offset+i];
        a[j]=silu(z+Reflectance[3].rgb*Model[offset+10]+Reflectance[4].rgb*Model[offset+11]);
    }
    [loop] for (uint h=0; h<64; h++)
    {
        uint offset=2112+h*65;
        float3 z=Model[offset+64];
        [unroll] for (uint i=0; i<64; i++) z+=a[i]*Model[offset+i];
        b[h]=silu(z);
    }
    [unroll] for (uint r=0; r<LIGHTLAB_OUTPUTS; r++) prediction[r]=Model[10496+65*r];
    [loop] for (uint k=0; k<64; k++)
    {
        uint offset=6272+k*65;
        float3 z=Model[offset+64];
        [unroll] for (uint i=0; i<64; i++) z+=b[i]*Model[offset+i];
        float3 h3=silu(z);
        [unroll] for (uint row=0; row<LIGHTLAB_OUTPUTS; row++)
            prediction[row]+=h3*Model[10432+65*row+k];
    }
}

#ifndef LIGHTLAB_COEFFICIENTS
float3 pointPrediction(float2 uv)
{
    float3 p,n;
    int id;
    if (!firstSurface(uv,p,n,id)) return 0;
    float3 prediction[1];
    predictLight(pointInput(p,n,id),prediction);
    float3 amp=max(0,prediction[0]+3)/30;
    return amp*amp*Emission*Reflectance[id].rgb;
}

[numthreads(64,1,1)]
void PointRender(uint3 tid : SV_DispatchThreadID)
{
    uint index=tid.x;
    bool sparse=QueryCount>0;
    if (index>=(sparse ? (uint)QueryCount : Width*Height)) return;
    uint pixel=sparse ? QueryIds[index] : index;
    uint2 xy=uint2(pixel%Width,pixel/Width);
    uint grid=1;
    if (!sparse)
    {
        uint2 mask=coverageAt(xy);
        if (!any(mask)) { Predictions[index]=0; return; }
        if (!any(mask & 0x40404040u)) grid=4;
    }
    float3 sum=0;
    [loop] for (uint k=0; k<grid*grid; k++)
    {
        float2 offset=(float2(k%grid,k/grid)+.5)/grid;
        sum+=pointPrediction((2*(xy+offset)-float2(Width,Height))/Height);
    }
    Predictions[index]=sum/(grid*grid);
}
#endif
#endif
