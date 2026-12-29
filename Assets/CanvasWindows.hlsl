// Differentiate the projected facade itself. CityField already stores
// its origin and both full edge vectors in the visibility buffer.
StructuredBuffer<float4> _CanvasFaces;
void canvasPlane(uint id,out float4 duv,out float4 dw)
{
    duv=dw=0;
    if(id<2)return;
    uint start=(id-2)*3;
    float3 u=_CanvasFaces[start+1].xyz,v=_CanvasFaces[start+2].xyz;
    float3 P=UnityObjectToClipPos(_CanvasFaces[start].xyz).xyw;
    float3 U=mul(UNITY_MATRIX_MVP,float4(u,0)).xyw;
    float3 V=mul(UNITY_MATRIX_MVP,float4(v,0)).xyw;
    float3 a=cross(V,P),b=cross(P,U),c=cross(U,V);
    float det=dot(a,U);
    if(abs(det)<1e-10)return;
    float2 pixel=float2(2,-2)/(_ScreenParams.xy*det);
    #if !UNITY_UV_STARTS_AT_TOP
    pixel.y=-pixel.y;
    #endif
    duv=float4(a.xy*pixel,b.xy*pixel);
    // Same spacing as StressGeometry.City.
    dw=float4(c.xy*pixel,max(float2(1,2),round(float2(length(u),length(v))/float2(.026,.036))));
}
// 12.0. Project a rectangular window over one pixel. In the common
// case a pixel intersects just one pane. For receding facades include
// adjacent panes before fading to the average lit fraction.
float3 canvasWindows(float2 grid,uint id,float3 paint,float light,float2 width)
{
    float3 wall=saturate(paint*light);
    float3 unlit=saturate((paint*.56+float3(.025,.056,.075))*light);
    float3 warm=float3(1,.80,.48);
    float3 distant=lerp(wall,lerp(unlit,warm,2./7.),.64*.60);
    float span=max(width.x,width.y);
    if(span>=1.35)return distant;
    // At most one pane under the footprint in the normal case.
    if(span<=.36)
    {
        uint2 cell=(uint2)floor(grid);
        uint h=cell.x*1973u+cell.y*9277u+id*26699u;
        h=(h^(h>>9u))*1597334677u;
        float2 fraction=saturate(.5+(float2(.32,.30)-abs(frac(grid)-.5))/width);
        return lerp(wall,h%7u<2u?warm:unlit,fraction.x*fraction.y);
    }
    float2 low=grid-width*.5,high=grid+width*.5;
    float2 halfPane=float2(.32,.30);
    int2 first=max(0,(int2)floor(low+.5-halfPane));
    int2 last=(int2)floor(high-.5+halfPane);
    float3 c=wall;
    [loop] for(int y=first.y;y<=last.y;y++)
    [loop] for(int x=first.x;x<=last.x;x++)
    {
        float2 mid=float2(x,y)+.5;
        float2 fraction=saturate((min(high,mid+halfPane)-max(low,mid-halfPane))/width);
        uint h=x*1973u+y*9277u+id*26699u;
        h=(h^(h>>9u))*1597334677u;
        c+=((h%7u<2u?warm:unlit)-wall)*(fraction.x*fraction.y);
    }
    return lerp(c,distant,smoothstep(.78,1.35,span));
}
