Shader "Hidden/LightLab/GroupLattice"
{
    SubShader
    {
        Cull Off ZTest LEqual ZWrite Off
        Blend One OneMinusSrcAlpha, One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma target 4.5
            #pragma vertex project
            #pragma fragment ink
            #pragma multi_compile_local __ GROUP_RODS
            #include "UnityCG.cginc"
            #include "DenseCoverage.hlsl"
            float4x4 _VP;
            float _Density,_Guide;
            struct V {float4 pos:SV_POSITION;float3 world:TEXCOORD0;};
            V project(float4 v:POSITION)
            {
                V o;o.pos=mul(_VP,v);o.world=v.xyz;return o;
            }
            // Second integral of a periodic strip minus its mean coverage.
            // At a corner the phase is folded into [-.5,.5]. The four
            // corners integrate all periods in the pixel in constant work.
            float4 primitive(float4 x,float duty)
            {
                float4 d=abs(frac(x+.5)-.5);
                float4 e=max(0,d-.5*duty);
                return .5*((1-duty)*d*d-e*e);
            }
            float periodic(float phase,float duty,float2 axes,float fade)
            {
                float x=frac(phase+.5)-.5;
                float a=axes.x,b=axes.y;
                [branch] if(fade>=1 || duty>=1)return duty;
                if(abs(x)+.5*(a+b)<1-.5*duty)
                    return lerp(denseBand(x,duty,axes,false),duty,fade);
                float w;
                if(b<.001 || a*b<.00002)
                {
                    float2 p=x+float2(-.5,.5)*a;
                    float2 k=floor(p+.5);
                    float2 integral=k*duty+clamp(p-k+.5*duty,0,duty);
                    w=(integral.y-integral.x)/a;
                }
                else
                {
                    float2 span=.5*float2(a+b,a-b);
                    float4 sum=primitive(x+float4(span,-span),duty);
                    w=duty+((sum.x+sum.z)-(sum.y+sum.w))/(a*b);
                }
                return lerp(saturate(w),duty,fade);
            }
            float4 ink(V i):SV_Target
            {
                float2 p=i.world.xy;
                #ifdef GROUP_RODS
                float n=240*_Density;
                float phase=(p.x+1)*(.5*n)-.5;
                float index=clamp(floor(phase+.5),0,n-1);
                float x=(index+.5)*(2/n)-1;
                float top=1.28+.24*sin(5*x)+.12*cos(13*x);
                float ratio=(.00044+.0024*index/(n-1))*(.5*n);
                // When rods overlap, the later rod owns the overlap.
                phase+=.5*max(0,ratio-1);
                float duty=min(1,ratio);
                float repeat=5;
                float along=saturate(p.y/top);
                #else
                float b=p.y+(i.world.z< -1.033?p.x:-p.x);
                float phase=(b+1)*(50*_Density)-.5;
                float duty=.00082*1.41421356*50*_Density;
                float repeat=12;
                float lo=max(0,b-1),hi=min(1.8,b+1);
                float along=saturate((p.y-lo)/max(.00001,hi-lo));
                #endif
                float2 g=abs(float2(ddx(phase),ddy(phase)));
                float2 axes=float2(max(1e-5,max(g.x,g.y)),min(g.x,g.y));
                float span=length(g);
                float fade=smoothstep(.95,2.6,span);
                #ifdef GROUP_RODS
                fade=smoothstep(3.2,5.1,span);
                #endif
                float accentFade=smoothstep(.72,1.65,span/repeat);
                float cover=periodic(phase,duty,axes,fade);
                float gold=min(cover,periodic(phase/repeat,duty/repeat,axes/repeat,accentFade));
                float3 metal=lerp(float3(14,24,35),float3(24,41,59),along)/255.;
                float3 brass=lerp(float3(147,90,33),float3(251,154,56),along)/255.;
                float3 c=cover*metal+gold*(brass-metal);
                #ifdef GROUP_RODS
                float end=saturate(.5+(top-p.y)/max(1e-6,fwidth(p.y)));
                c*=end;cover*=end;
                if(end<=0)discard;
                #endif
                if(_Guide>.5)
                {
                    float3 group=lerp(float3(1,.84,.27),float3(1,.36,.12),fade);
                    return float4((_Guide<1.5?float3(.14,.81,.74):group)*.70,.70);
                }
                return float4(c,cover);
            }
            ENDCG
        }
    }
}
