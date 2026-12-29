Shader "LightLab/Valley141/Grove"{
 Properties{_Detail("Tier",Float)=0}
 SubShader{Tags{"Queue"="Geometry+15"}Pass{
    Cull Off
    CGPROGRAM
    #pragma vertex vert
    #pragma fragment frag
    #pragma target 3.5
    #pragma multi_compile_instancing
    #pragma multi_compile_local __ FLAT_TREE
    #pragma multi_compile_local __ CANOPY
    #include "Valley.cginc"
    float _Merge,_Bands,_BlendEdges,_Detail;
    struct A{float4 p:POSITION;float3 n:NORMAL;float4 c:COLOR;float4 t:TEXCOORD0;float4 parent:TEXCOORD1;float4 palette:TEXCOORD2;UNITY_VERTEX_INPUT_INSTANCE_ID};
    struct V{float4 pos:SV_POSITION;float3 c:COLOR;float4 uv:TEXCOORD0;float3 p:TEXCOORD1;float cut:TEXCOORD2;float2 tone:TEXCOORD3;};
    V vert(A v){
        UNITY_SETUP_INSTANCE_ID(v);
        V o;o.tone=0;
        float3 cell=unity_ObjectToWorld._m03_m13_m23;
        float d=distance(cell,_WorldSpaceCameraPos);
        float zrow=floor(abs(cell.z)/40);
        float ax=floor((cell.x+8000)/40);
        float id=fmod(ax*173+zrow*251+ax*zrow*31,257.0);
        float2 flip=1-2*step(float2(.5,1.5),float2(fmod(id,2.),fmod(id,4.)));
        float2 jitter=float2(fmod(id,11.)*.29-1.45,fmod(id,13.)*.23-1.38);
        float type=v.t.w;
        float h=v.t.z;
        float2 local=v.t.xy;
        float morph=0,spread=0;
        float y=v.p.y;
        float width=h*(type==0?.23:type==1?.34:.16);
        float band=d<76?0:1;
        #if defined(FLAT_TREE)
          #if defined(CANOPY)
             morph=1;
          #else
             morph=smoothstep(_Merge,_Merge+110,d);
          #endif
          local=lerp(local,v.parent.xy,morph);
          h=lerp(h,v.parent.z,morph);
          float goal=abs(v.parent.w);
          spread=morph*saturate((goal-width)*.62);
          width=lerp(width,goal,morph);
          if(v.parent.w<0){width*=1-morph;y*=1-morph;}
          band=2+morph;
        #endif
        if(fmod(id,8.)>=4)local=local.yx;
        float2 xz=cell.xz+flip*local+jitter;
        o.cut=2;
        if(_BlendEdges>.5){
            if(abs(d-76)<9)o.cut=smoothstep(67,85,d)+(_Detail==0?0:3);
            else if(abs(d-172)<14)o.cut=smoothstep(158,186,d)+(_Detail==1?0:3);
        }
        float3 base=float3(xz.x,hill(xz),xz.y);
        float phase=.44*xz.x+.31*xz.y;
        float sway=sin(phase+_Clock*(1.16+.42*frac(id*.319)))*.019*y*y;
        float3 p;
        float3 color=v.c.rgb*(.865+.18*frac(phase));
        if(type==1&&fmod(id,5.)<1.1)color=lerp(color,float3(.91,.462,.132),.55);
        #if defined(FLAT_TREE)
            float3 across=UNITY_MATRIX_V[0].xyz;
            float3 up=lerp(float3(0,1,0),UNITY_MATRIX_V[1].xyz,
                 smoothstep(.33,.86,abs(UNITY_MATRIX_V[2].y)));
            p=base+across*(v.p.x*width)+float3(0,h*.5,0)+up*((y-.5)*h);
            p.x+=sway*h;
            o.uv=float4(v.p.x,v.p.y,type,spread);
            color=lerp(color,v.palette.xyz*(.97+.16*frac(phase)),spread*.79);
            o.tone=float2(frac(phase*.763+id*.431),v.palette.w);
        #else
            p=base+h*(v.p.xyz+float3(sway,0,0));
            float bright=saturate(dot(v.n,normalize(float3(-.72,.84,-.23))));
            color*=.67+.55*bright+.1*y;
            color+=float3(.185,.093,.017)*bright*y;
            o.uv=0;
        #endif
        if(_Bands>.5)color=band<.5?float3(1,.52,.24):band<1.5?float3(.73,.88,.25):
           lerp(float3(.13,.74,.85),float3(.72,.31,.93),morph);
        o.c=color;o.p=p;o.pos=mul(UNITY_MATRIX_VP,float4(p,1));
        return o;
    }
    float4 frag(V i):SV_Target{
        float3 c=i.c;
        if(abs(i.cut-2)>.5){
            float n=frac(52.982*frac(dot(floor(i.pos.xy),float2(.06711056,.00583715))));
            if(i.cut<1.5)clip(n-i.cut);
            else clip(i.cut-3-n-.00001);
        }
        #if defined(FLAT_TREE)
            float x=i.uv.x,y=i.uv.y,t=i.uv.z,s=i.uv.w;
            float conifer=max(.075,1.17-1.10*y-.175*frac(4.5*y));
            if(y<.17)conifer=.082;
            float hardwood=y<.31?.063:min(.98-.16*abs(y-.63),min(.18+2.7*(y-.31),3.7*(1-y)));
            float r=t==1?hardwood:conifer;
            if(s>.001){
                // Local leaf groups move with the canopy. No per-frame random noise.
                float u=x*2.35+i.tone.x;
                float tooth=abs(frac(u)-.5)*2;
                float crown=.9-.09*abs(frac(y*3+i.tone.x)-.5)*2;
                crown*=1-smoothstep(.89,1.01,y+.18*tooth-.042*cos(x*11));
                r=lerp(r,crown,s);
                if(_Bands<.5){
                    float v=y*2.05+tooth*.57;
                    float seed=frac(.618*floor(u)+.392*floor(v)+i.tone.x);
                    float warm=step(seed,i.tone.y*.85);
                    float3 summer=lerp(float3(.14,.343,.285),float3(.67,.74,.28),step(.84,seed));
                    float3 autumn=lerp(float3(.76,.67,.242),float3(.87,.421,.123),step(.147,seed));
                    float3 brush=lerp(summer,autumn,warm);
                    brush*=.89+.24*frac(v)+.15*step(frac(u),.5);
                    c=lerp(c,brush,s*.74);
                }
            }
            clip(r-abs(x)-.0002);
            c*=.897+.057*floor(y*3)+.044*floor((1-x)*2);
            c*=.64+.43*y+.20*saturate(.6-x);
            if(y<.18&&s<.1)c=float3(.28,.2,.13);
        #endif
        return float4(mist(c,i.p),1);
    }
    ENDCG
 }}
}
