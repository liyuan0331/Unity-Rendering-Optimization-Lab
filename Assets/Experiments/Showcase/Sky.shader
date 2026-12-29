Shader "Yuan/Sky" {
 SubShader{Tags{"Queue"="Background"} Pass {
    ZTest Always ZWrite Off Cull Off
    CGPROGRAM
    #pragma vertex vert
    #pragma fragment frag
    #pragma target 3.0
    #include "UnityCG.cginc"
    float4 _View;
    struct V{float4 p:SV_POSITION;float2 uv:TEXCOORD0;};
    V vert(float4 p:POSITION){V o;o.p=float4(p.xy,.5,1);o.uv=p.xy*.5;return o;}
    float hash(float2 p){float3 p3=frac(p.xyx*float3(.1031,.103,.0973));p3+=dot(p3,p3.yzx+33.33);return frac((p3.x+p3.y)*p3.z);}
    float noise(float2 p){
        float2 i=floor(p),f=frac(p);f=f*f*(3-2*f);
        return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y);
    }
    float clouds(float2 p){
        return noise(p)*.54+noise(p*2.03)*.26+noise(p*4.01)*.13+noise(p*8.01)*.07;
    }
    float4 frag(V i):SV_Target{
        float2 q=i.uv*float2(_View.x,1);
        float y=q.y;
        float3 c=lerp(float3(.155,.22,.46),float3(.014,.036,.13),smoothstep(-.13,.46,y));
        c=lerp(c,float3(.69,.265,.255),1-smoothstep(-.27,.065,y));
        float2 moon=q-float2(.102*_View.x,.201);
        float radius=length(moon);
        c+=float3(.29,.32,.42)*exp(-9*radius);
        float g=clouds((q+float2(_View.y*.018,0))*float2(3.7,16));
        float veil=smoothstep(.45,.84,g)*(.38-.22*smoothstep(-.1,.38,y));
        c+=veil*float3(.68,.35,.47);
        float2 sq=q*113;
        float star=hash(floor(sq));
        float spark=length(frac(sq)-float2(.21+.53*star,.66-.33*star));
        c+=step(.932,star)*(.72+.23*sin(star*500+_View.w*12.566))*exp(-spark*spark*146)*smoothstep(-.13,.31,y);
        float disk=1-smoothstep(.041,.042,radius);
        c=lerp(c,float3(1,.969,.81)-.11*clouds(q*48),disk);
        c+=float3(.31,.28,.16)*exp(-radius*25);
        [unroll]for(int j=0;j<4;j++){
            float x=q.x+_View.y*(j+1)*.008;
            float peak=abs(x)*.20+.129*sin(x*5+.38*j)*sin(x*2-1);
            float ridge=-.247-.10*j+peak+.21*(clouds(float2(x*(4+j*.7),j*27.78))-.43);
            float3 rock=lerp(float3(.255,.18,.32),float3(.023,.037,.103),j*.3333);
            rock+=float3(.12,.066,.094)*saturate((ridge-y)*8);
            c=lerp(c,rock,smoothstep(-.002,.002,ridge-y));
        }
        c*=1-.20*dot(i.uv,i.uv);
        return float4(c,1);
    }
    ENDCG
 }}
}
