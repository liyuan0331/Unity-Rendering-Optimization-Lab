// Show relative sample pitch on the same camera plane. The grid is enlarged
// sixfold so that native and coarse spacing are both readable in the wipe.
float _Pitch;
float3 LabSamples(float2 screen,float shade)
{
    float2 d=abs(frac(screen/(6*max(1.0,_Pitch))+.5)-.5)*(6*max(1.0,_Pitch));
    float stroke=1-smoothstep(.15,.95,min(d.x,d.y));
    float3 c=_Pitch>1?float3(.12,.79,.64):float3(.35,.64,1);
    return lerp(c*shade,float3(.84,.99,1),stroke*.54);
}
