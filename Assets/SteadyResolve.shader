Shader "Hidden/LightLab/SteadyResolve"
{
    Properties { _MainTex("Scene",2D)="black" {} }
    SubShader
    {
        ZTest Always ZWrite Off Cull Off
        Pass
        {
            CGPROGRAM
            #pragma target 4.5
            #pragma vertex vert_img
            #pragma fragment ink
            #include "UnityCG.cginc"
            Texture2D<float4> _MainTex;
            Texture2D<float> _DepthTex;
            float4 _MainTex_TexelSize;
            #pragma multi_compile_local __ LAB_HALF_LOCK
            float _Clip;
            float coverage(float d,bool slanted)
            {
                float q=.5-d;
                float corner=max(0,.35-abs(q));
                return max(0,q)+(slanted?corner*corner/1.4:0);
            }
            float contribution(float byteValue,int dir,bool fromNext)
            {
                float value=byteValue-16-56*dir;
                if(value<0 || value>55)return 0;
                bool diag=value>=28;
                float d=(value-(diag?28:0))/27.;
                float a=coverage(fromNext?1-d:d,diag);
                #ifdef LAB_HALF_LOCK
                // Contrast case. A 40..46.5% ramp followed by a fixed 50% choice.
                return lerp(a,.5,smoothstep(.40,.465,a));
                #else
                return a;
                #endif
            }
            float depth(int2 p)
            {
                float z=_DepthTex.Load(int3(p,0));
                #if !defined(UNITY_REVERSED_Z)
                z=1-z;
                #endif
                return z+_Clip;
            }
            float4 ink(v2f_img i):SV_Target
            {
                int2 p=int2(i.uv*_MainTex_TexelSize.zw);
                int2 hi=int2(_MainTex_TexelSize.zw)-1;
                int2 L=max(p-int2(1,0),0),R=min(p+int2(1,0),hi);
                int2 U=max(p-int2(0,1),0),D=min(p+int2(0,1),hi);
                float4 a=_MainTex.Load(int3(p,0));
                float4 l=_MainTex.Load(int3(L,0)),r=_MainTex.Load(int3(R,0));
                float4 u=_MainTex.Load(int3(U,0)),v=_MainTex.Load(int3(D,0));
                float4 tags=round(float4(l.a,r.a,u.a,v.a)*255);
                float center=round(a.a*255);
                if(center==255)center=0;
                tags=tags==255?0:tags;
                [branch] if(max(center,max(max(tags.x,tags.y),max(tags.z,tags.w)))<16)
                    return float4(a.rgb,1);
                float4 own,other;
                [unroll] for(int j=0;j<4;j++)
                {
                    own[j]=contribution(center,j,false);
                    other[j]=contribution(tags[j],j^1,true);
                }
                #ifdef LAB_HALF_LOCK
                float4 w=max(own,other);
                #else
                // Inverse eye depth up to a common scale. Positive dist means the
                // center owns the front surface. Preserve the old rule on a tie.
                float z=depth(p);
                float4 q=float4(depth(L),depth(R),depth(U),depth(D));
                float4 dist=(z-q)/max(q,z)*_MainTex_TexelSize.w;
                float4 fade=smoothstep(1.,6.,abs(dist));
                float4 w=lerp(max(own,other),dist>0?own:other,fade);
                #endif
                float area=dot(w,1);
                float3 d=w.x*(l.rgb-a.rgb)+w.y*(r.rgb-a.rgb)+w.z*(u.rgb-a.rgb)+w.w*(v.rgb-a.rgb);
                return float4(a.rgb+d/max(1,2*area),1);
            }
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma target 4.5
            #pragma vertex vert_img
            #pragma fragment show
            #include "UnityCG.cginc"
            Texture2D<float4> _MainTex,_Before;
            float4 _MainTex_TexelSize,_Zoom;
            float _Split;
            float4 show(v2f_img i):SV_Target
            {
                float2 uv=(i.uv-.5)*_Zoom.zw+_Zoom.xy;
                if(any(uv<0) || any(uv>=1))return float4(.04,.06,.085,1);
                int3 p=int3(uv*_MainTex_TexelSize.zw,0);
                if(abs(i.uv.x-_Split)<.001)return float4(.13,.96,.8,1);
                return float4(i.uv.x<_Split?_Before.Load(p).rgb:_MainTex.Load(p).rgb,1);
            }
            ENDCG
        }
    }
}
