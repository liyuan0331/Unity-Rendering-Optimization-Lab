// Pixel coverage of a half-plane and a narrow strip in ground coordinates.
// Integrate the linear projection over a unit square, also at oblique angles.
float2 roadFoot(float x)
{
    float2 g=abs(float2(ddx(x),ddy(x)));
    float m=max(1e-7,max(g.x,g.y));
    return float2(rcp(m),.5*min(g.x,g.y)/m);
}
float roadStep(float d,float2 foot)
{
    float q=.5+d*foot.x;
    float t=max(0,foot.y-min(abs(q),abs(q-1)));
    return saturate(q)+(q<.5?1:-1)*t*t/max(4*foot.y,1e-6);
}
float roadBand(float d,float width,float2 foot)
{
    return roadStep(d+width,foot)-roadStep(d-width,foot);
}
float3 steadyRoad(float2 q,float3 asphalt)
{
    float2 x=roadFoot(q.x),y=roadFoot(q.y);
    float z=abs(q.y);
    // All derivatives must be evaluated before the varying branches.
    // Skip markings outside the pixel's support on this road.
    float2 radius=.5*fwidth(q)+1e-6;
    float3 c=asphalt;
    [branch] if(z-radius.y<.121)
    {
        // Keep the half-width at the midpoint of the original minimum ramp.
        [branch] if(z-radius.y<.0046)
            c=lerp(c,float3(1,.76,.25),roadBand(z-.0032,.001325,y));
        [branch] if(z+radius.y>.1172)
            c=lerp(c,float3(.95,.94,.83),roadBand(z-.119,.001725,y));
        [branch] if(abs(abs(q.x)-.51)<.052+radius.x && z<.112+radius.y)
        {
            float crossing=roadBand(abs(q.x)-.51,.052,x)*(1-roadStep(z-.112,y));
            float bars=roadBand((frac(q.y*48)-.5)/48,.28/48,y);
            c=lerp(c,float3(.89,.90,.86),crossing*bars);
        }
    }
    [branch] if(z+radius.y>=.126 && z-radius.y<.137)
    {
        c=lerp(c,float3(.31,.36,.41),roadStep(z-.126,y));
        float block=roadBand((frac(6*q.x+.25)-.5)/6,.25/6,x);
        float3 curb=lerp(float3(.29,.32,.36),float3(.98,.77,.32),block);
        c=lerp(c,curb,roadStep(z-.131,y));
    }
    [branch] if(z+radius.y>=.126)
    {
        float joint=roadBand((frac((q.x+.03)*14+.491)-.5)/14,.009/14,x);
        float seam=roadBand(z-.145,.0006,y);
        float3 walk=float3(.73,.75,.73)*(1-.26*(joint+seam-joint*seam));
        c=lerp(c,walk,roadStep(z-.137,y));
    }
    return c;
}
