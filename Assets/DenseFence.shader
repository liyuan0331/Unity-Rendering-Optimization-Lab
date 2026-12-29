Shader "Hidden/LightLab/DenseFence"
{
    SubShader
    {
        Cull Off ZTest LEqual
        CGINCLUDE
        #include "UnityCG.cginc"
        #include "DenseCoverage.hlsl"
        float4x4 _VP;
        float2 _HalfSize;
        float _Brush,_Rods;
        struct Flat {float4 pos:SV_POSITION;float3 rgb:COLOR;};
        Flat hardware(float4 p:POSITION,float3 c:COLOR)
        {
            Flat o;o.pos=mul(_VP,p);o.rgb=c;return o;
        }
        float4 solid(Flat i):SV_Target {return float4(i.rgb,1);}
        struct Line
        {
            float4 pos:SV_POSITION;
            float3 rgb:COLOR;
            noperspective float3 xyw:TEXCOORD0;
            nointerpolation float3 shape:TEXCOORD1;
            noperspective float2 spacing:TEXCOORD2;
        };
        Line expand(float3 rgb:COLOR,float2 corner:TEXCOORD0,float3 A:TEXCOORD1,float3 B:TEXCOORD2,float3 side:TEXCOORD3)
        {
            float4 a=mul(_VP,float4(A,1)),b=mul(_VP,float4(B,1));
            float2 span=(b.xy/b.w-a.xy/a.w)*_HalfSize;
            float len=max(.0001,length(span));
            float2 axis=span/len,n=float2(-axis.y,axis.x);
            float4 p=lerp(a,b,corner.x);
            float4 e=p+mul(_VP,float4(side,0));
            float s=dot(n,(e.xy/e.w-p.xy/p.w)*_HalfSize);
            float y=corner.y*(s+sign(s)*1.5);
            float ext=2*corner.x-1;
            p.xy+=(axis*ext+n*y)*p.w/_HalfSize;
            Line o;
            o.pos=p;o.rgb=rgb;
            o.xyw=float3(corner.x*len+ext,y*sign(s),2*abs(s));
            // Smaller inter-rod pitch in projection increases the number of
            // neighbours contributing to one pixel. Exclude the outer frame.
            o.spacing=0;
            if(_Rods>0 && side.x>0 && side.x<.005)
                o.spacing=float2(abs(s)*2/(_Rods*side.x),round((1-A.x)*.5*_Rods-.5));
            o.shape=float3(len,max(abs(axis.x),abs(axis.y)),min(abs(axis.x),abs(axis.y)));
            return o;
        }
        float4 paint(Line i):SV_Target
        {
            float2 axes=i.shape.yz;
            float d=i.xyw.y,w=i.xyw.z;
            float a=denseBand(d,w,axes,_Brush==1);
            // At high density several opaque rods project into one pixel.
            // Clip overlap against the next rod, then compensate source-over
            // for the remaining coverage. Keep the two wire planes separate.
            [branch] if(_Brush==2 && i.spacing.x>0 && i.spacing.y>.5 && a>0)
            {
                float pitch=i.spacing.x;
                float dw=pitch*.0012*_Rods/(_Rods-1);
                float left=-.5*w-d;
                float right=min(.5*w,pitch-.5*(w+dw))-d;
                a=denseStep(right,axes)-denseStep(left,axes);
                float later=0;
                [loop] for(int j=1;j<=4 && j<=i.spacing.y;j++)
                {
                    float halfW=.5*(w+j*dw);
                    float lo=j*pitch-halfW-d;
                    if(lo>=.5*(axes.x+axes.y))break;
                    float hi=j*pitch+halfW-d;
                    if(j<i.spacing.y)hi=min(hi,(j+1)*pitch-halfW-.5*dw-d);
                    later+=denseStep(hi,axes)-denseStep(lo,axes);
                }
                // Behaviour near unequal rod tips is approximate.
                a=lerp(a,a/max(.0001,1-later),smoothstep(1,6,i.shape.x-i.xyw.x));
            }
            a*=denseStep(i.xyw.x,axes)*denseStep(i.shape.x-i.xyw.x,axes);
            return float4(i.rgb,saturate(a));
        }
        ENDCG
        Pass
        {
            ZWrite On
            CGPROGRAM
            #pragma target 4.5
            #pragma vertex hardware
            #pragma fragment solid
            ENDCG
        }
        Pass
        {
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            CGPROGRAM
            #pragma target 4.5
            #pragma vertex expand
            #pragma fragment paint
            ENDCG
        }
    }
}
