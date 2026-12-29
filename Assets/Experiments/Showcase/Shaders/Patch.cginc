// Kept in sync with LanternField.Seed and SetPose. No per-lamp buffers.
// The matrix translation packs two wind coefficients and a patch index.
float4 _Field;
float3 patchLamp(float4 mark,out float size,out float3 angles)
{
    float3 group=unity_ObjectToWorld._m03_m13_m23;
    float g=floor(group.z+.5);
    float4 q=frac(mark+g*float4(653,337,873,427)/1024);
    float band=(g-64)*7;
    bool mid=g>=64 && (band-20*floor(band/20))<7;
    float lo=g<24?82:g<64?153:mid?82:140;
    float hi=g<24?156:mid?140:346;
    float depth=lo+(hi-lo)*q.z;
    float baseX=(g-floor(g/5)*5+q.x)*.2-.5;
    float baseY=-.48+(g<24?1.0:g<64?.54:mid?.94:.67)*q.y*(.34+.66*q.y);
    float sway=group.x*(.72+.28*q.w)+group.y*(.24*q.w-.12);
    float rise=group.y*(.8+.2*q.w)+group.x*(.16*q.w-.08);
    size=(.82+.24*q.w)*_Field.y;
    angles=radians(float3(6*sway,q.w*360+11*sway,9*rise));
    float3 p=float3(baseX*_Field.x*depth+(.16+.01*depth)*sway,
                    baseY*depth+(.15+.018*depth)*rise,
                    depth+.38*(.75*group.y-.25*group.x));
    float2 extent=(p.z-_WorldSpaceCameraPos.z)*.485*float2(_Field.x,1);
    p.xy=_WorldSpaceCameraPos.xy+clamp(p.xy-_WorldSpaceCameraPos.xy,-extent,extent);
    return p;
}
