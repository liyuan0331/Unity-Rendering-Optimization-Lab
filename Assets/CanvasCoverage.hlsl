// The 12.0 paths are opaque. An otherwise unused alpha byte stores the
// nearest outgoing cardinal direction, a slope bit and distance along
// that direction in pixel units. No second colour target or history.
float canvasInk(float distance,float2 inward)
{
    float2 g=abs(inward);
    float m=max(g.x,g.y);
    if(m<1e-8 || distance>=m)return 0;
    float dir=g.x>g.y?(inward.x>0?0:1):(inward.y>0?2:3);
    float slope=min(g.x,g.y)>.41*m?28:0;
    return (16+dir*56+slope+round(27*saturate(distance/m)))/255.;
}
float panelInk(float2 uv,float2 dx,float2 dy)
{
    float2 near=min(uv,1-uv);
    float2 scale=max(abs(dx),abs(dy));
    bool h=near.x*scale.y<near.y*scale.x;
    float2 g=h?float2(dx.x,dy.x):float2(dx.y,dy.y);
    return canvasInk(h?near.x:near.y,(h?uv.x:uv.y)<.5?g:-g);
}
float panelInk(float2 uv)
{
    return panelInk(uv,ddx(uv),ddy(uv));
}
float sphereInk(float3 normal)
{
    // In this study the sphere vertices lie half a unit along their
    // vertex normals. Its transform has uniform scale. Use the tangent
    // cone of the analytic sphere, before quantizing the edge position.
    float radius=.5*length(unity_ObjectToWorld._m00_m10_m20);
    float3 c=unity_ObjectToWorld._m03_m13_m23-_WorldSpaceCameraPos;
    float3 ray=normalize(c+normal*radius);
    float d=radius-length(cross(c,ray));
    return canvasInk(d,float2(ddx(d),ddy(d)));
}
