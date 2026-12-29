Shader "Duel/Depth" {
 Properties { _Write("Channels",Float)=0 _IsRoad("Road",Float)=0 }
 SubShader {Tags { "Queue"="Geometry" }
 Pass {
    ColorMask [_Write] ZWrite On Cull Off
    CGPROGRAM
    #pragma vertex vert
    #pragma fragment frag
    #include "UnityCG.cginc"
    #pragma multi_compile_local __ LAB_DIAGNOSTIC
    #if defined(LAB_DIAGNOSTIC)
    #include "SamplingView.hlsl"
    float _IsRoad;
    struct V{float4 pos:SV_POSITION;float3 world:TEXCOORD0;};
    V vert(float4 p:POSITION){
        V o;o.pos=UnityObjectToClipPos(p);
        o.world=mul(unity_ObjectToWorld,p).xyz;
        return o;
    }
    float4 frag(V i):SV_Target{
        float3 n=normalize(cross(ddy(i.world),ddx(i.world)));
        float shade=.48+.48*abs(dot(n,normalize(float3(.29,.84,-.43))));
        float3 col=lerp(float3(.68,.77,.89)*shade,float3(.12,.17,.26),smoothstep(.24,1.56,distance(i.world,_WorldSpaceCameraPos)));
        if(_IsRoad>.5)col=_Pitch>0?LabSamples(i.pos.xy,.7):float3(.19,.25,.34);
        return float4(col,1);
    }
    #else
    float4 vert(float4 p:POSITION):SV_POSITION{return UnityObjectToClipPos(p);}
    float4 frag():SV_Target{return 0;}
    #endif
    ENDCG
 }
 }
}
