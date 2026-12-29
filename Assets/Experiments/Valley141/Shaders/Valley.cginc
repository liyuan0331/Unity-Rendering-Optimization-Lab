#ifndef YUAN_VALLEY
#define YUAN_VALLEY
#include "UnityCG.cginc"
float _Clock,_Extent;
static const float3 Sun=float3(-.338,.265,.903);
float hash(float2 p){
    float3 q=frac(p.xyx*float3(.1031,.1030,.0973));
    q+=dot(q,q.yzx+33.33);
    return frac((q.x+q.y)*q.z);
}
float noise2(float2 p){
    float2 f=frac(p);p=floor(p);f=f*f*(3-2*f);
    return lerp(lerp(hash(p),hash(p+float2(1,0)),f.x),lerp(hash(p+float2(0,1)),hash(p+1),f.x),f.y);
}
float hill(float2 xz){
    float x=xz.x,z=xz.y;
    float e=saturate((abs(x)-11)/120)*saturate((z+2)/90);
    return e*(15+9*sin(.032*x+.017*z)+7*cos(.026*z-.016*x)+5*sin(.064*x+.048*z)+20*saturate((abs(x)-90)/180));
}
float3 mist(float3 c,float3 p){
    float3 v=p-_WorldSpaceCameraPos;
    float d=length(v);
    float depth=min(d,280)+max(0,d-280)/max(1,_Extent);
    float f=saturate(1-exp2(-.00255*max(depth-20,0)));
    float hot=pow(saturate(dot(v/max(d,.01),Sun)),8);
    float3 sky=lerp(float3(.65,.778,.82),float3(1,.825,.655),hot);
    return lerp(c,sky,f);
}
#endif
