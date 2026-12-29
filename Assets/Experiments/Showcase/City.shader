Shader "Lab13/City" {
 SubShader {Pass {
    Cull Off
    CGPROGRAM
    #pragma target 3.0
    #pragma vertex vert
    #pragma fragment frag
    #include "UnityCG.cginc"
    struct V {float4 p:SV_POSITION;float4 data:TEXCOORD0;float3 world:TEXCOORD1;float3 c:COLOR;float2 uv:TEXCOORD2;};
    V vert(float4 p:POSITION,float4 c:COLOR,float3 grid:TEXCOORD0,float2 uv:TEXCOORD1)
    {
        V o;o.p=UnityObjectToClipPos(p);o.c=c.rgb;
        // The last component stays constant across the whole face, including
        // helper lanes used by fwidth beyond its left edge.
        o.data=float4(grid,step(0.0,grid.y));o.world=p.xyz;o.uv=uv;return o;
    }
    float rng(float3 p)
    {
        p=frac(p*float3(.1031,.1030,.0973));
        p+=dot(p,p.yzx+33.33);
        return frac((p.x+p.y)*p.z);
    }
    float4 frag(V i):SV_Target
    {
        float3 c=i.c;float3 p=i.world;
        float2 g=i.data.yz;
        float2 grad=max(fwidth(g),.0001);
        float2 border=min(i.uv,1-i.uv);
        float3 dusk=float3(.12,.22,.46);
        if(i.data.x<1.5)return float4(.077,.120,.177,1);
        if(i.data.w>.5)
        {
            // The face ID is discrete. Never hash tiny interpolation errors.
            float hash=rng(float3(floor(g),floor(i.data.x+.5)));
            float2 shape=saturate((float2(.312,.30)-abs(frac(g)-.5))/grad+.5);
            float3 wall=c*float3(.32,.43,.69)+float3(.018,.056,.084);
            float3 lit=lerp(float3(1,.70,.335),float3(1,.92,.674),saturate(hash*3.1));
            float3 dark=wall*float3(.36,.41,.51)+float3(.004,.038,.06);
            float3 pane=hash<.295?lit:dark;
            float2 offset=frac(g);
            float ledge=saturate((offset.y-.24)/grad.y)-saturate((offset.y-.30)/grad.y);
            float3 detail=lerp(wall,pane,shape.x*shape.y)+ledge*shape.x*.035;
            c=lerp(detail,lerp(wall,lerp(dark,float3(1,.81,.48),.295),.375),
                   smoothstep(.57,1.34,max(grad.x,grad.y)));
        }
        else
        {
            float rim=1-smoothstep(.025,.069,min(border.x,border.y));
            c=lerp(c*float3(.4,.51,.73),c*.29,rim);
        }
        float haze=saturate((length(_WorldSpaceCameraPos-p)-1.0)*.20);
        return float4(lerp(c,dusk,haze*haze),1);
    }
    ENDCG
 } }
}
