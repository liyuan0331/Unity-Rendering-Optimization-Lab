sampler2D _AccentAtlas;
float4 _AccentTile,_AccentInv;

// Integrate the two nearest panes on one axis. Their ratio is a
// bilinear texture coordinate. Transition to the mean glass fraction
// before a third pane becomes significant on this axis.
float2 accentAxis(float grid,float2 gradient,float glass)
{
    float2 axes=paneAxes(gradient);
    float span=length(gradient);
    float t=max(smoothstep(.70,1.15,span),smoothstep(1.15,1.36,axes.x+axes.y));
    float r=frac(grid-.5);
    float a=denseBand(r,glass,axes,false);
    float b=denseBand(1-r,glass,axes,false);
    float k=b/max(.00001,a+b);
    return float2(lerp(saturate(a+b),glass,t),floor(grid-.5)+lerp(k,r,t));
}

float4 accentSample(float2 grid,float2 cells,float2 base,float2 du,float2 dv)
{
    float2 u=accentAxis(grid.x,du,.64),v=accentAxis(grid.y,dv,.60);
    float2 p=clamp(float2(u.y,v.y),0,cells-1);
    float4 attr=tex2Dlod(_AccentAtlas,float4((base+p)*_AccentInv.xy,0,0));
    return float4(u.x*v.x,float3(attr.r,attr.b,attr.g-attr.a)*u.x*v.x);
}
float3 accentWindows(float2 grid,uint id,float3 paint,float light,float2 du,float2 dv,float2 cells)
{
    float2 w=float2(length(du),length(dv));
    float size=max(w.x,w.y);
    bool guide=_AccentTile.w==2;
    [branch] if(size<.335 && !guide)return denseWindows(grid,id,paint,light,du,dv);
    uint index=id-2u,cols=(uint)_AccentTile.z;
    float2 base=float2(index%cols,index/cols)*_AccentTile.xy+.5;
    if(guide)
    {
        float2 p=clamp(floor(grid),0,cells-1);
        float2 data=tex2Dlod(_AccentAtlas,float4((base+p)*_AccentInv.xy,0,0)).rg;
        float2 d=frac(grid)-.5;
        float a=denseBand(d.x,.64,paneAxes(du),false)*denseBand(d.y,.60,paneAxes(dv),false);
        float3 gray=lerp(float3(.075,.118,.165),float3(.12,.22,.29),a);
        float3 code=lerp(float3(.14,.83,.80),float3(1,.65,.14),data.y);
        return lerp(gray,code,saturate(data.x*a*1.6));
    }
    // Projected vertical edges in these upright cameras run mostly
    // along Y. Two overlapping horizontal regions separate skewed panes.
    // Let the two regions merge again when even the pane is subpixel.
    float split=.5*smoothstep(.335,.50,size)*(1-smoothstep(.68,1.40,size));
    float2 s=float2(1-split,1);
    float2 step=float2(du.x,dv.x)*(.5*split);
    float4 res=.5*(accentSample(grid-step,cells,base,du*s,dv*s)
                   +accentSample(grid+step,cells,base,du*s,dv*s));
    float area=res.r;
    // Each precomputed light contributes a continuous mixture of two
    // fades. Move its high frequencies into the same wall's low band.
    float level=lerp(min(w.x,w.y),size,.95);
    float fade=smoothstep(.70,1.50,level);
    float keep=smoothstep(1.19,2.55,level);
    float lit=lerp(res.g,res.b,fade);
    if(_AccentTile.w!=3)lit+=res.a*(fade-keep);
    float3 wall=saturate(paint*light);
    float3 off=saturate((paint*.56+float3(.025,.056,.075))*light);
    float3 warm=float3(1,.80,.48);
    float3 result=lerp(wall,off,area)+clamp(lit,0,area)*(warm-off);
    float3 mean=lerp(wall,lerp(off,warm,2./7.),.64*.60);
    return lerp(result,mean,smoothstep(.86,1.52,size));
}
