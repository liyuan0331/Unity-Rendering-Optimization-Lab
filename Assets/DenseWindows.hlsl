#include "DenseCoverage.hlsl"
float2 paneAxes(float2 v)
{
    v=abs(v);
    return float2(max(.00001,max(v.x,v.y)),min(v.x,v.y));
}
float3 denseWindows(float2 grid,uint id,float3 paint,float light,float2 du,float2 dv)
{
    float3 wall=saturate(paint*light);
    float3 unlit=saturate((paint*.56+float3(.025,.056,.075))*light);
    float3 warm=float3(1,.80,.48);
    float3 distant=lerp(wall,lerp(unlit,warm,2./7.),.64*.60);
    float2 u=paneAxes(du),v=paneAxes(dv);
    float2 footprint=float2(u.x+u.y,v.x+v.y);
    float span=max(length(du),length(dv));
    if(span>=1.35)return distant;
    // A footprint narrower than both gaps can see at most one pane.
    [branch] if(footprint.x<=.36 && footprint.y<=.40)
    {
        uint2 cell=(uint2)floor(grid);
        uint hash=cell.x*1973u+cell.y*9277u+id*26699u;
        hash=(hash^(hash>>9u))*1597334677u;
        float2 offset=frac(grid)-.5;
        float weight=denseBand(offset.x,.64,u,false)*denseBand(offset.y,.60,v,false);
        return lerp(wall,hash%7u<2u?warm:unlit,weight);
    }
    float2 halfPane=float2(.32,.30);
    float2 extent=.5*footprint+halfPane;
    int2 first=max(0,(int2)floor(grid+.5-extent));
    int2 last=(int2)floor(grid-.5+extent);
    float3 c=wall;
    [loop] for(int y=first.y;y<=last.y;y++)
    {
        float fy=denseBand(y+.5-grid.y,.60,v,false);
        [loop] for(int x=first.x;x<=last.x;x++)
        {
            float fx=denseBand(x+.5-grid.x,.64,u,false);
            uint h=x*1973u+y*9277u+id*26699u;
            h=(h^(h>>9u))*1597334677u;
            c+=((h%7u<2u?warm:unlit)-wall)*(fx*fy);
        }
    }
    return lerp(c,distant,smoothstep(.78,1.35,span));
}
