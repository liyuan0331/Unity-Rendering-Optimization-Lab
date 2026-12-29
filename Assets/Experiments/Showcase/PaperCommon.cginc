// Both renderers use exactly the same per-instance palette and proportions.
// Uniform scale is fixed for the full loop, so variant membership is stable.
float _Mix, _Norm, _Angle;
float lampType(float scale){
    float size=scale*_Norm;
    return _Mix*(step(size,.88)-step(1.005,size));
}
float lampWidth(float kind){
    return kind>0?.22*kind:.17*kind;
}
float3 tintPaper(float3 c,float kind){
    float3 plum=float3(c.r,.52*c.g+.23*c.b,.19*c.r+.39*c.g+.40*c.b);
    float3 jade=float3(.12*c.r+.54*c.g,.54*c.r+.52*c.g,.51*c.r+.36*c.g+.25*c.b);
    return lerp(c,kind>0?plum:jade,abs(kind));
}
float3 paperAir(float3 c,float d){
    float haze=smoothstep(12,145,d);
    c=lerp(c,float3(.96,.43,.207),.37*haze);
    c+=float3(.13,.112,.08)*haze;
    return lerp(c,float3(.69,.31,.17),smoothstep(165,360,d)*.58);
}
#if defined(LAB_DIAGNOSTIC)
float _ShowTier,_Tier;
float3 inspectionColor(float weight){
    float3 c=float3(.71,.81,.94);
    if(_ShowTier>.5){
        c=_Tier<.5?float3(1,.70,.33):_Tier<1.5?float3(.99,.48,.5):
          _Tier<2.5?float3(.30,.73,1):_Tier<3.5?float3(.27,.97,.77):float3(.78,.49,1);
    }
    return c*weight;
}
#endif
