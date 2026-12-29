Shader "LightLab/Valley141/Shade"{
 Properties{_Trees("Foliage",Float)=0}
 SubShader{Tags{"Queue"="Transparent"}Pass{
    ZWrite Off Blend SrcAlpha OneMinusSrcAlpha Cull Off
    CGPROGRAM
    #pragma vertex vert
    #pragma fragment frag
    #pragma multi_compile_instancing
    #pragma target 3.0
    #include "Valley.cginc"
    float _Trees;
    struct A{float4 p:POSITION;UNITY_VERTEX_INPUT_INSTANCE_ID};
    struct V{float4 pos:SV_POSITION;float2 xy:TEXCOORD0;float fade:TEXCOORD1;};
    V vert(A v){
        UNITY_SETUP_INSTANCE_ID(v);
        V o;float3 p=mul(unity_ObjectToWorld,v.p).xyz;
        if(_Trees>.5)p.y+=hill(p.xz);
        o.pos=mul(UNITY_MATRIX_VP,float4(p,1));o.xy=v.p.xz;
        o.fade=1-smoothstep(42,84,distance(p,_WorldSpaceCameraPos));return o;
    }
    float4 frag(V i):SV_Target{
        float2 q=i.xy;
        if(_Trees>.5)q.x*=1+.31*q.y;
        float a=(1-smoothstep(.31,1,dot(q,q)))*i.fade;
        return float4(.044,.075,.088,a*(_Trees>.5?.40:.72));
    }
    ENDCG
 }}
}
