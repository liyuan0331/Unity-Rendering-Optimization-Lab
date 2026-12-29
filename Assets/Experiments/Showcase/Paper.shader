Shader "Yuan/Paper" {
 SubShader {Pass {
    Cull Off
    CGPROGRAM
    #pragma vertex vert
    #pragma fragment frag
    #pragma target 3.5
    #pragma multi_compile_instancing
    #pragma multi_compile_local __ LAB_DIAGNOSTIC
    #include "UnityCG.cginc"
    #include "PaperCommon.cginc"
    #include "LampGlow.cginc"
    struct App {float4 p:POSITION;float2 uv:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID};
    struct V {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;float4 shade:TEXCOORD1;float4 glow:TEXCOORD2;};
    V vert(App i){
        UNITY_SETUP_INSTANCE_ID(i);
        V o;o.uv=i.uv;
        // A gentle ripple travels up the paper. All four meshes share the same deformation.
        float size=length(unity_ObjectToWorld._m00_m10_m20);
        float kind=lampType(size);
        float body=saturate(i.uv.y);
        i.p.xz*=1+lampWidth(kind)*(4*body*(1-body));
        float wave=sin(i.uv.y*8-_Angle*3+unity_ObjectToWorld._m23);
        i.p.xz*=1+.013*wave;
        float4 pointVS=mul(UNITY_MATRIX_MV,i.p);
        o.pos=mul(UNITY_MATRIX_P,pointVS);
        float3 center=mul(unity_ObjectToWorld,float4(0,0,0,1)).xyz;
        o.glow=paperGlowCoord(mul(UNITY_MATRIX_V,float4(center,1)).xyz,pointVS.xyz,size);
        float3 side=mul((float3x3)unity_ObjectToWorld,float3(i.p.x,0,i.p.z));
        float angle=dot(normalize(side),normalize(_WorldSpaceCameraPos-center));
        float hue=saturate(.48+.58*sin(center.z*2.7));
        o.shade=float4(angle,hue,center.z,kind);
        return o;
    }
    float grid(float u,float r){
        float w=max(.0001,fwidth(u)),v=abs(frac(u+.5)-.5);
        return saturate((r-v)/w+.5)*(1-smoothstep(.22,.53,w));
    }
    float4 frag(V i):SV_Target{
        #if defined(LAB_DIAGNOSTIC)
        return float4(inspectionColor(.54+.36*abs(i.shade.x)+.11*saturate(i.uv.y)),1);
        #else
        float2 uv=i.uv;
        float t=uv.y,d=i.shade.z,a=i.shade.x,col=i.shade.y;
        float rib=grid(uv.x*8,.019),thin=grid(uv.x*24,.032);
        float fibers=sin(uv.x*264+sin(t*19))*sin(t*380+cos(uv.x*69));
        float stripes=grid(t*9,.059)*(.5+.5*cos(t*6.28));
        float edge=saturate(.2+.8*abs(a));
        float warm=.87-.68*t+.12*abs(a)+.11*sin(_Angle*4+d*3.6)*(1-saturate(t*2.1));
        warm+=.026*cos(uv.x*50.265)+.016*fibers-.045*stripes;
        float3 red=lerp(float3(.71,.048,.045),float3(1,.325,.061),col);
        float3 c=lerp(red,float3(1,.68,.177),saturate(warm));
        c=lerp(c,float3(1,.99,.67),smoothstep(.59,1.04,warm));
        c*=lerp(.75,1,edge)*(1-rib*.25-thin*.045);
        float trim=(1-smoothstep(.009,.014,abs(t-.044)))+(1-smoothstep(.012,.017,abs(t-.941)));
        c=lerp(c,float3(1,.74,.28),saturate(trim)*.73);
        float2 q=float2(frac(uv.x*4)-.5,(t-.52)*1.32);
        float kind=i.shade.w;
        float motif=abs(q.x)+abs(q.y);
        if(kind>.5)motif=length(q);
        if(kind<-.5)motif=max(abs(q.x),abs(q.y));
        float band=1-smoothstep(.009,.014,abs(motif-.23));
        float flower=1-smoothstep(.003,.008,abs(length(q)-.096-.034*cos(5*atan2(q.y,q.x+.00001))));
        if(kind>.5)flower=1-smoothstep(.011,.022,abs(length(q)-.13));
        if(kind<-.5)flower=1-smoothstep(.008,.015,abs(abs(q.x)+abs(q.y)-.125));
        c=lerp(c,float3(1,.80,.36),saturate(band+flower)*.86*(1-smoothstep(8,21,d)));
        if(t<0)c=lerp(float3(1,1,.76),float3(.97,.49,.07),smoothstep(-.19,-.077,t));
        if(t>1)c=red*.85;
        return float4(paperAir(tintPaper(c,kind),d)+paperGlow(i.glow),1);
        #endif
    }
    ENDCG
 }}
}
