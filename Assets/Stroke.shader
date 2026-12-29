Shader "Hidden/LightLab/Stroke"
{
    SubShader
    {
        Cull Off ZTest LEqual
        CGINCLUDE
        #include "UnityCG.cginc"
        float4x4 _VP;
        float4 _Screen; // half resolution, width in final pixels, guard radius
        struct Flat { float4 pos:SV_POSITION; float3 rgb:COLOR; };
        Flat flatVert(float4 v:POSITION,float3 c:COLOR)
        {
            Flat o;o.pos=mul(_VP,v);o.rgb=c;return o;
        }
        float4 flatFrag(Flat i):SV_Target {return float4(i.rgb,1);}

        struct Strip
        {
            float4 pos:SV_POSITION;
            nointerpolation float3 rgb:COLOR;
            noperspective float2 local:TEXCOORD0; // along, across
            nointerpolation float3 shape:TEXCOORD1; // length, major and minor direction cosines
        };
        Strip segment(float4 start:POSITION,float3 end:TEXCOORD1,float2 corner:TEXCOORD0,float3 rgb:COLOR)
        {
            float4 a=mul(_VP,start),b=mul(_VP,float4(end,1));
            float2 span=(b.xy/b.w-a.xy/a.w)*_Screen.xy;
            float len=max(length(span),1e-5);
            float2 axis=span/len,side=float2(-axis.y,axis.x);
            float x=corner.x,ext=(2*x-1)*min(1,_Screen.w);
            float y=corner.y*(.5*_Screen.z+_Screen.w);
            Strip o;
            o.pos=lerp(a,b,x);
            o.pos.xy+=(axis*ext+side*y)*o.pos.w/_Screen.xy;
            o.local=float2(x*len+ext,y);
            o.shape=float3(len,max(abs(axis.x),abs(axis.y)),min(abs(axis.x),abs(axis.y)));
            o.rgb=rgb;
            return o;
        }
        float4 solid(Strip i):SV_Target {return float4(i.rgb,1);}
        // Integral of a half plane over a square pixel, as in SteadyRoad.
        float edgeArea(float d,float2 axes)
        {
            float q=.5+d/axes.x, b=.5*axes.y/axes.x;
            float t=max(0,b-min(abs(q),abs(q-1)));
            return saturate(q)+(q<.5?1:-1)*t*t/max(4*b,1e-6);
        }
        float4 paint(Strip i):SV_Target
        {
            float2 axes=i.shape.yz;
            float x=i.local.x,d=abs(i.local.y),h=.5*_Screen.z;
            float a=edgeArea(d+h,axes)-edgeArea(d-h,axes);
            #if defined(LAB_STROKE)
            // Distribute one scanline's ink across at most three samples.
            // Quadratic cardinal B-spline, unit mass and fixed second moment.
            float u=d/axes.x;
            float r=max(0,1.5-u);
            float kernel=u<.5?.75-u*u:.5*r*r;
            float w=_Screen.z/axes.x;
            a=lerp(w*kernel,a,smoothstep(.75,1.30,w));
            #endif
            // Butt ends. Independent clipping is approximate at oblique corners.
            a*=edgeArea(x,axes)*edgeArea(i.shape.x-x,axes);
            return float4(i.rgb,saturate(a));
        }
        ENDCG
        Pass
        {
            ZWrite On
            CGPROGRAM
            #pragma target 4.5
            #pragma vertex flatVert
            #pragma fragment flatFrag
            ENDCG
        }
        Pass
        {
            ZWrite Off
            CGPROGRAM
            #pragma target 4.5
            #pragma vertex segment
            #pragma fragment solid
            ENDCG
        }
        Pass
        {
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            CGPROGRAM
            #pragma target 4.5
            #pragma vertex segment
            #pragma fragment paint
            #pragma multi_compile_local __ LAB_STROKE
            ENDCG
        }
    }
}
