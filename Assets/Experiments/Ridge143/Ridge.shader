Shader "LightLab/Ridge143/Skyline"{
 Properties{
    _Profile("Profiles",2D)="black"{}
    _Protection("Selected",2D)="black"{}
    [HideInInspector] _Dst("Destination blend",Float)=0
 }
 SubShader{Tags{"RenderType"="Opaque"} Pass{
    Cull Off
    Blend One [_Dst]
    CGPROGRAM
    #pragma vertex vert
    #pragma fragment frag
    #pragma target 3.5
    #pragma multi_compile_local __ KEEP_GAPS
    #pragma multi_compile_local __ EDGE_COVERAGE
    #include "UnityCG.cginc"
    sampler2D _Profile,_Protection;
    float4 _Profile_TexelSize;
    float _Mark,_Mask;
    struct A{float4 p:POSITION;float4 color:COLOR;float4 card:TEXCOORD0;float4 style:TEXCOORD1;};
    struct V{float4 pos:SV_POSITION;float3 world:TEXCOORD0;float4 meta:TEXCOORD1;float3 uv:TEXCOORD2;float3 col:COLOR;};
    V vert(A v){
        V o;
        o.pos=UnityObjectToClipPos(v.p);o.world=v.p.xyz;
        o.meta=v.style;o.col=v.color.rgb;
        o.uv=float3((v.p.x-v.card.x)/max(.001,v.card.y),(v.p.y-v.card.z)/max(.001,v.card.w),0);
        #if defined(KEEP_GAPS)
            if(v.style.x>0)o.uv.z=tex2Dlod(_Protection,float4(v.style.x*_Profile_TexelSize.y,.5,0,0)).r;
        #endif
        return o;
    }
    float3 sky(float3 p){
        float2 ray=(p.xy-_WorldSpaceCameraPos.xy)/p.z;
        float3 c=lerp(float3(1,.837,.606),float3(.28,.533,.682),smoothstep(.004,.142,ray.y));
        float sun=length(ray-float2(.067,.080));
        c+=float3(.16,.104,.065)*exp(-sun*33);
        c=lerp(c,float3(1,.977,.806),1-smoothstep(.0115,.01195,sun));
        float a=p.x*.013;
        float edge=.020+.014*sin(a)+.008*cos(3.2*a)+.003*cos(a*8.3)+.0008*sin(a*24);
        float ridge=.006+.009*cos(a*1.41)+.003*sin(5*a)+.0014*sin(a*15);
        c=lerp(c,float3(.66,.673,.66),(1-smoothstep(edge-.00045,edge+.00045,ray.y))*.65);
        return lerp(c,float3(.47,.572,.592),1-smoothstep(ridge-.0004,ridge+.0004,ray.y));
    }
    // Fine treetops inside the lower, opaque slope. These never enter the sky mask.
    float pines(float2 p,float seed){
        float u=p.x+seed;
        float r=frac(sin(floor(u)*23.31+seed)*735.83);
        float tip=.38+.61*r-abs(frac(u)-.5)*1.48;
        tip+=.08*frac(p.y*5+r);
        return smoothstep(-.025,.025,tip-p.y);
    }
    float profileCut(float x,float y,float slot){
        float top=tex2Dlod(_Profile,float4(x*.5+.5,slot*_Profile_TexelSize.y,0,0)).r;
        return (255*top-1)/254-y;
    }
    // Coverage over one half of a pixel, between signed heights a and b.
    float halfArea(float a,float b,float dy){
        return saturate(.5+.5*(a+b)/max(dy,abs(a-b)));
    }
    float4 frag(V i):SV_Target{
        float3 p=i.world;
        if(i.meta.x< -1.5)return _Mask>.5?float4(1,1,1,1):float4(sky(p),1);
        float depth=saturate((p.z-675)/130);
        float3 fog=float3(.82,.786,.699);
        if(i.meta.x<0){
            if(_Mask>.5)return float4(0,0,0,1);
            float light=.5+.5*sin(p.x*.051+.09*p.y);
            float3 c=lerp(float3(.11,.236,.214),float3(.31,.41,.275),light);
            if(i.meta.x< -1.1){
                float a=p.x*.042;
                float2 uv=float2(p.x,p.y-4*sin(a*1.35));
                c=lerp(c,float3(.26,.39,.336),pines(uv/float2(1.13,4.0)-float2(0,4.1),1.04));
                c=lerp(c,float3(.14,.28,.266),pines((p.xy+float2(0,4*sin(a+.7)))/float2(1.9,6.1)-float2(0,1.35),1.7));
                c=lerp(c,float3(.074,.187,.2),pines(uv/float2(2.6,8.0),2.3));
                c=lerp(c,float3(.047,.132,.149),pines((p.xy+float2(0,6*cos(a)))/float2(3.4,11.0)+float2(0,.98),4.8));
            }
            return float4(lerp(c,fog,depth*.53),1);
        }
        float x=i.uv.x,y=i.uv.y,t=i.meta.y,s=i.meta.z,tone=i.meta.w;
        // Match the alpha test of Valley141/Grove on unprotected and landmark cards.
        float conifer=max(.075,1.17-1.10*y-.175*frac(4.5*y));
        if(y<.17)conifer=.082;
        float hardwood=y<.31?.063:min(.98-.16*abs(y-.63),min(.18+2.7*(y-.31),3.7*(1-y)));
        float r=t==1?hardwood:conifer;
        float u=x*2.35+tone,tooth=abs(frac(u)-.5)*2;
        float crown=.9-.09*abs(frac(y*3+tone)-.5)*2;
        crown*=1-smoothstep(.89,1.01,y+.18*tooth-.042*cos(x*11));
        float cut=lerp(r,crown,s)-abs(x)-.0002;
        #if defined(KEEP_GAPS)
            if(i.uv.z>.5)cut=profileCut(x,y,i.meta.x);
        #endif
        #if defined(EDGE_COVERAGE)
            // Only the visible boundary is translucent. The sorted canopy is
            // drawn after opaque ground, with no history buffer or extra pass.
            // GPU quads alternate left/right neighbours during translation.
            // Use the linear UV footprint, never the derivative of a clipped tip.
            float dx=max(.00001,fwidth(x)),dy=max(.00001,fwidth(y));
            float coverage=saturate(.5+cut/dx);
            if(i.uv.z>.5){
                float a=profileCut(x-.5*dx,y,i.meta.x);
                float b=profileCut(x+.5*dx,y,i.meta.x);
                coverage=.5*(halfArea(a,cut,dy)+halfArea(cut,b,dy));
            }
            coverage=min(coverage,saturate((1-abs(x))/dx));
            clip(coverage-.001);
        #else
            clip(cut);
        #endif
        // Validation only: the same patch ID for a canopy and its individual trees.
        if(_Mask>1.5){
            float id=floor(i.meta.x)+1;
            return float4(fmod(id,256),floor(id/256),0,255)/255;
        }
        if(_Mask>.5)return float4(0,0,0,1);
        float v=y*2.05+tooth*.57;
        float cell=.618*floor(u)+.392*floor(v)+tone;
        float seed=frac(cell),shade=frac(v);
        #if defined(EDGE_COVERAGE)
            // A narrow colour band at a folded tooth can be smaller than a pixel.
            // Mix only adjoining paint cells intersected by this pixel's footprint.
            float2 side=frac(float2(u,v))-.5;
            float2 span=float2(2.35*dx,2.05*dy+1.14*2.35*dx);
            float2 mixWeight=saturate(.5-(.5-abs(side))/span);
            float2 stepCell=sign(side)*float2(.618,.392);
            float row0=lerp(seed,frac(cell+stepCell.x),mixWeight.x);
            float row1=lerp(frac(cell+stepCell.y),frac(cell+stepCell.x+stepCell.y),mixWeight.x);
            seed=lerp(row0,row1,mixWeight.y);
            shade-=sign(side.y)*mixWeight.y;
        #endif
        float3 leaf=lerp(float3(.115,.335,.283),float3(.32,.483,.212),seed);
        if(frac(tone*13)<.28)leaf=lerp(float3(.72,.269,.093),float3(.93,.664,.209),seed);
        float3 c=lerp(i.col,leaf,s*.8)*(.62+.43*y+.15*saturate(.6-x))*(.87+.22*shade);
        c*=.81+.35*tone;
        if(y<.18&&s<.1)c=float3(.28,.2,.13);
        c=lerp(c,fog,depth*.63);
        if(_Mark>.5){
            float3 highlight=i.uv.z>.8?float3(1,.55,.13):float3(.07,.96,.83);
            c=i.uv.z>.5?lerp(c,highlight,.79):lerp(c,float3(.1,.23,.26),.65);
        }
        #if defined(EDGE_COVERAGE)
            return float4(c*coverage,coverage);
        #else
            return float4(c,1);
        #endif
    }
    ENDCG
 }}
}
