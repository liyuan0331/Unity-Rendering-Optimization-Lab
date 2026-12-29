// One summed-area table per facade. Prefix values live at cell corners.
// Bilinear sampling gives the integral also at fractional cell coordinates.
sampler2D _PaneTable;
float4 _Tile; // stride x/y, columns, visualization
float4 _InvTable;
float countLit(float2 base,float2 p)
{
    return tex2Dlod(_PaneTable,float4((base+p)*_InvTable.xy,0,0)).r;
}
float2 glassSpace(float2 p)
{
    return floor(p)+saturate((frac(p)-float2(.18,.20))/float2(.64,.60));
}
float3 groupWindows(float2 grid,uint id,float3 paint,float light,float2 du,float2 dv,float2 cells)
{
    float2 w=float2(length(du),length(dv));
    float size=max(w.x,w.y);
    float t=smoothstep(.70,1.12,size);
    if(_Tile.w>.5)return lerp(float3(.14,.81,.74),float3(1,.53,.14),t);
    [branch] if(t<=0)return denseWindows(grid,id,paint,light,du,dv);
    uint index=id-2u,cols=(uint)_Tile.z;
    float2 base=float2(index%cols,index/cols)*_Tile.xy+.5;
    float2 span=max(w,.018);
    float2 low=max(0,grid-.5*span),high=min(cells,grid+.5*span);
    float2 a=glassSpace(low),b=glassSpace(high);
    float2 scale=float2(.64,.60)/max(.00001,high-low);
    // A very thin footprint in the other axis can lose its signal when
    // two nearly identical bilinear lookups are subtracted. Query a full
    // row/column and use the exact projected strip area for its weight.
    float2 offset=frac(grid)-.5;
    float2 single=float2(denseBand(offset.x,.64,paneAxes(du),false),
                         denseBand(offset.y,.60,paneAxes(dv),false));
    bool2 narrow=float2(dot(abs(du),1),dot(abs(dv),1))<=float2(.36,.40);
    a=narrow?floor(grid):a;
    b=narrow?a+1:b;
    scale=narrow?single:scale;
    float lit=countLit(base,b)+countLit(base,a)-countLit(base,float2(a.x,b.y))-countLit(base,float2(b.x,a.y));
    float2 glass=saturate((b-a)*scale);
    float alpha=glass.x*glass.y;
    float litArea=clamp(lit*scale.x*scale.y,0,alpha);
    float3 wall=saturate(paint*light);
    float3 off=saturate((paint*.56+float3(.025,.056,.075))*light);
    float3 grouped=lerp(wall,off,alpha)+litArea*(float3(1,.80,.48)-off);
    // Ease sparse or nearly edge-on samples toward the layout expectation.
    float3 mean=lerp(wall,lerp(off,float3(1,.80,.48),2./7.),.64*.60);
    grouped=lerp(grouped,mean,.5);
    [branch] if(t>=1)return grouped;
    return lerp(denseWindows(grid,id,paint,light,du,dv),grouped,t);
}
