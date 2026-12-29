// 09. Charts 0..7 keep the 08 layout. 8 = right, 9 = back, 10 = top.
// The bottom rests on the floor, inaccessible to the camera.
#if defined(WALK_SHADE) || defined(WALK_VIEW)
int walkBlockFace(float3 n)
{
    if (n.y>.5) return 10;
    float2 q=localXZ(n.xz);
    if (abs(q.x)>.5) return q.x>0 ? 8:6;
    return q.y>0 ? 9:5;
}
#endif
#if defined(WALK_SHADE) || defined(WALK_TEACHER)
void walkBlockPoint(uint face,float2 uv,out float3 p,out float3 n,out int id)
{
    float2 a=uv*2-1;
    float2 q=face==8 ? float2(1,a.x) : (face==9 ? float2(a.x,1):a);
    p=Center[5].xyz;
    p.xz+=worldXZ(q*HalfSize[5].xz);
    p.y+=(face==10 ? 1:a.y)*HalfSize[5].y;
    n=float3(0,face==10 ? 1:0,0);
    n.xz=worldXZ(float2(face==8 ? 1:0,face==9 ? 1:0));
    id=5;
}
#endif

#ifdef WALK_TEACHER
// Stratify each of the 16 tiles on a surface, not on the camera sensor.
// Adjacent samples in a tile are local neighbours for the 06 region trainer.
bool walkReceiver(uint2 pixel,float2 jitter,out float3 p,out float3 n,out int id)
{
    uint tile=(pixel.x>>4)+4*(pixel.y>>4);
    uint chart=tile<3 ? 0 : (tile<9 ? tile-2 : (tile<12 ? tile-1:7));
    float2 uv=((pixel & 15u)+jitter)/16;
    if (chart==7)
    {
        uv.x=(tile-12+uv.x)*.25;
        uv.y=.5+asin(2*uv.y-1)/PI;
    }
    if (chart>=8) walkBlockPoint(chart,uv,p,n,id);
    else surfacePoint(chart,uv,p,n,id);
    if (id==0 && all(abs(localXZ(p.xz-Center[5].xz))<HalfSize[5].xz)) return false;
    return !emitter(id,p);
}
#endif

#ifdef WALK_VIEW
float2 walkBlockUV(int face,float3 p)
{
    float2 q=localXZ(p.xz-Center[5].xz)/HalfSize[5].xz;
    float y=(p.y-Center[5].y)/HalfSize[5].y;
    return (face==10 ? q:float2(face==8 ? q.y:q.x,y))*.5+.5;
}

// The eye stays within the room's X/Y limits, but can cross its open front.
// Rays leaving through the opening must still test the two interior objects.
int walkHit(float2 px,out float3 p,out float3 n)
{
    float2 uv=2*px/Height-1;
    float3 d=normalize(Forward.xyz+Right.xyz*uv.x+Up.xyz*uv.y);
    float3 o=Eye.xyz;
    p=o; n=0;
    if (o.z< -1)
    {
        if (d.z<=0) return 12;
        float2 front=abs(o.xy+d.xy*((-1-o.z)/d.z)-float2(0,1));
        float high=max(front.x,front.y);
        if (high>1) return high<=1.01 && min(front.x,front.y)<=1 ? 13:12;
    }
    float3 exitT=(1-sign(d)*(o-float3(0,1,0)))/max(abs(d),1e-8);
    float t=min(exitT.z,min(exitT.x,exitT.y));
    int face=t==exitT.z ? (d.z>0 ? 2:12) :
        (t==exitT.x ? (d.x<0 ? 3:4) : (d.y<0 ? 0:1));
    float3 bn;
    float block=hitBox(o,d,5,bn);
    if (block<t)
    {
        face=walkBlockFace(bn);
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
    // Keep spherical coordinates finite at either pole.
    if (face==7 && dot(n.xz,n.xz)<1e-12) n.z=-1e-6;
    return emitter(face,p) ? 11:face;
}
#endif
