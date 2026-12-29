Shader "Yuan/LanternGlow"{
 SubShader{Tags {"Queue"="Transparent"}
 Pass {
    ZWrite Off ZTest Less Blend One One Cull Off ColorMask RGB
    CGPROGRAM
    #pragma target 3.5
    #pragma vertex vert
    #pragma fragment frag
    #pragma multi_compile_instancing
    #include "UnityCG.cginc"
    float _Angle;
    #include "../LampGlow.cginc"
    #include "Patch.cginc"
    struct App{float4 p:POSITION;float4 mark:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID};
    struct V{float4 pos:SV_POSITION;float2 q:TEXCOORD0;float fade:TEXCOORD1;};
    V vert(App v){
        UNITY_SETUP_INSTANCE_ID(v);
        float size;
        float3 angles;
        float3 p=patchLamp(v.mark,size,angles);
        float4 center=mul(UNITY_MATRIX_V,float4(p,1));
        V o;
        o.pos=outerGlowClip(center.xyz,size,v.p.xy);
        o.q=v.p.xy;o.fade=lampFade(-center.z);
        return o;
    }
    float4 frag(V i):SV_Target{
        return float4(lampGlow(i.q,i.fade),0);
    }
    ENDCG
 }}
}
