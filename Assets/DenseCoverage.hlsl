// Use derivatives of the continuous coordinate, before frac or nearest-cell
// selection. Axes are absolute distances along each pixel axis in local units.
float denseStep(float d,float2 axes)
{
    float q=.5+d/axes.x,b=.5*axes.y/axes.x;
    float t=max(0,b-min(abs(q),abs(q-1)));
    return saturate(q)+(q<.5?1:-1)*t*t/max(4*b,1e-6);
}
float denseBand(float d,float width,float2 axes,bool brush)
{
    float a=denseStep(d+width*.5,axes)-denseStep(d-width*.5,axes);
    if(!brush)return a;
    // 12.3 quadratic B-spline, weighted by projected width.
    float u=abs(d)/axes.x,w=width/axes.x;
    float r=max(0,1.5-u);
    float k=u<.5?.75-u*u:.5*r*r;
    return lerp(w*k,a,smoothstep(.75,1.30,w));
}
float spokeInk(float2 p,float2 dx,float2 dy)
{
    // StreetCar.Wheel: six light sectors, each occupies 1/4 of its period.
    float2 g=.95492966*float2(-p.y,p.x)/max(.000001,dot(p,p));
    float2 pitch=abs(float2(dot(g,dx),dot(g,dy)));
    float2 axes=float2(max(.00001,max(pitch.x,pitch.y)),min(pitch.x,pitch.y));
    float d=frac(atan2(p.y,p.x)*.95492966+.375)-.5;
    float a=denseBand(d,.25,axes,true);
    // When several spokes project to a pixel keep the mean metal fraction.
    return lerp(a,.25,smoothstep(.35,.85,axes.x));
}
