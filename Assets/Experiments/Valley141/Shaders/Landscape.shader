Shader "LightLab/Valley141/Landscape"{
 Properties{_Kind("Kind",Float)=0 _Depth("Depth",Float)=1}
 SubShader{Pass{
    ZWrite [_Depth]
    Cull Off
    CGPROGRAM
    #pragma vertex vert
    #pragma fragment frag
    #pragma target 3.0
    #pragma multi_compile_instancing
    #include "Valley.cginc"
    float _Kind;
    struct A{float4 p:POSITION;float3 n:NORMAL;float4 c:COLOR;float4 uv:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID};
    struct V{float4 pos:SV_POSITION;float3 p:TEXCOORD0;float3 n:TEXCOORD1;float4 uv:TEXCOORD2;float4 c:COLOR;};
    V vert(A v){
        UNITY_SETUP_INSTANCE_ID(v);
        V o;
        float3 p=mul(unity_ObjectToWorld,v.p).xyz;
        if(_Kind==1&&_Extent>1){
            float extra=_Extent-1;
            p.x+=sign(p.x)*max(0,abs(p.x)-474)*(650.0/252.0)*extra;
            p.z+=max(0,p.z-912)*(1290.0/552.0)*extra;
            p.y=hill(p.xz);
        }
        if(_Kind==5){
            p.y*=1-smoothstep(v.uv.y*.75,v.uv.y,length(p.xz-_WorldSpaceCameraPos.xz)*.016);
            p.y+=hill(p.xz);
            float weight=v.p.y*1.7;
            p.x+=.12*weight*sin(_Clock*2+p.x*.72+p.z*.34);
        }
        o.p=p;o.pos=mul(UNITY_MATRIX_VP,float4(p,1));o.uv=v.uv;o.c=v.c;
        if(_Kind==7&&v.c.r>.7&&v.c.g>.27&&v.c.b<.2){
            float id=frac(abs(unity_ObjectToWorld._m03)*.417);
            if(id<.32)o.c.rgb=float3(.88,.16,.08);
            else if(id>.7)o.c.rgb=float3(.13,.58,.67);
        }
        o.n=UnityObjectToWorldNormal(v.n);
        return o;
    }
    float4 frag(V i):SV_Target{
        float3 v=i.p-_WorldSpaceCameraPos;
        float3 ray=normalize(v);
        float3 n=normalize(i.n);
        float3 c=i.c.rgb;
        float2 p=i.p.xz;
        if(_Kind==0){
            float a=saturate(dot(ray,Sun));
            float3 sky=lerp(float3(1,.782,.598),float3(.44,.722,.858),smoothstep(-.05,.38,ray.y));
            sky=lerp(sky,float3(.152,.437,.693),smoothstep(.24,.98,ray.y));
            float2 uv=ray.xz/max(ray.y+.07,.04);
            uv=uv*float2(1.65,3)+float2(2.4,.6);
            float clouds=noise2(uv)*.6+noise2(uv*2.15)*.27+noise2(uv*4.4)*.13;
            sky=lerp(sky,lerp(float3(1,.87,.705),float3(1,.99,.936),saturate(ray.y*2)),
                 smoothstep(.47,.67,clouds)*smoothstep(.035,.22,ray.y)*.86);
            sky+=float3(.28,.136,.013)*pow(a,9)+float3(.15,.062,.015)*pow(a,112);
            sky=lerp(sky,float3(1,1,.96),smoothstep(.99896,.99908,a));
            return float4(sky,1);
        }
        if(_Kind==1){
            float patches=noise2(p*.038)*.62+noise2(p*.17)*.24+noise2(p*.88)*.14;
            float f=smoothstep(.22,.82,patches);
            float3 grass=lerp(float3(.16,.312,.206),float3(.76,.732,.31),f);
            float e=saturate((abs(p.x)-11)*.1)*saturate(p.y*.03);
            grass*=1-.39*e;
            grass*=.88+.20*saturate(dot(n,Sun));
            grass+=.044*(hash(floor(p*22))-.5)*saturate(1-length(v)*.026);
            c=lerp(float3(.38,.392,.401),grass,smoothstep(-3,4,p.y));
            c=lerp(c,float3(.77,.655,.46)*(.74+.32*f),1-smoothstep(7,8.5,abs(p.x)+patches));
        }else if(_Kind==2){
            float x=abs(p.x);
            float grain=hash(floor(p*35))-.5;
            float road=.8+.15*noise2(p*float2(1.8,.086))+.12*grain*saturate(1-length(v)/65);
            c=float3(.293,.327,.357)*road;
            float w=clamp(fwidth(p.x),.002,.7);
            float mid=saturate((.064-abs(x-.122))/w+.5);
            float border=saturate((.086-abs(x-5.73))/w+.5);
            float dash=saturate((.06-abs(x-2.94))/w+.5)*(1-smoothstep(.142,.153,abs(frac(p.y*.12)-.5)));
            c=lerp(c,float3(1,.717,.215),mid);
            c=lerp(c,float3(.94,.912,.78),max(border,dash));
            float sideShadow=smoothstep(.22,.88,noise2(float2(p.y*.117,p.x*.102))+.18*step(.0,p.y));
            c*=1-.19*sideShadow*smoothstep(-3,6,p.x);
            c*=.81+.19*smoothstep(-2,3,p.y);
            // The bridge towers cast diagonal bands across the asphalt.
            float tower=abs(abs(p.y-246-1.42*p.x)-50);
            c*=1-.21*(1-smoothstep(1.0,1.8,tower));
            c+=.065*pow(saturate(dot(reflect(ray,float3(0,1,0)),Sun)),9);
        }else if(_Kind==3){
            float light=saturate(dot(n,Sun));
            float2 g=i.uv.xy;
            float2 fw=max(fwidth(g),.001);
            float2 window=saturate((float2(.344,.323)-abs(frac(g)-.5))/fw+.5);
            float q=hash(floor(g)+floor(i.uv.z+.5)*7.5);
            float3 glass=lerp(float3(.124,.231,.292),float3(.461,.656,.7),.26+q*.5+.2*light);
            glass=lerp( glass,float3(1,.799,.457),step(.873,q));
            c=lerp(c*(.72+.35*light),glass,window.x*window.y);
            c*=.78+.22*saturate(i.p.y*.052);
            c=lerp(c,float3(.397,.493,.564),smoothstep(.55,1.3,max(fw.x,fw.y))*.65);
        }else if(_Kind==4){
            float snow=smoothstep(120,242,i.p.y+34*noise2(p*.045)+n.y*50);
            c=lerp(c,float3(1,.93,.87),snow);
            c*=.785+.29*max(0,dot(n,Sun));
            c=lerp(c,float3(.8,.802,.817),.68*(1-smoothstep(40,190,i.p.y)));
            return float4(lerp(c,float3(1,.84,.708),.16*pow(saturate(dot(ray,Sun)),4)),1);
        }else if(_Kind==5){
            float3 ground=lerp(float3(.195,.307,.163),float3(.602,.635,.236),noise2(p*.072));
            c=lerp(ground*.63,c,saturate(i.uv.x+.07));
            clip(i.uv.y-length(v.xz)*.016);
        }else{
            float s=saturate(dot(n,Sun));
            c*=.70+.29*s+.12*n.y;
            if(_Kind==7)c+=saturate(i.c.a*255)*float3(.58,.42,.25)+.14*pow(saturate(dot(reflect(ray,n),Sun)),8);
            if(_Kind==8)c=i.c.rgb;
        }
        return float4(mist(c,i.p),1);
    }
    ENDCG
 }}
}
