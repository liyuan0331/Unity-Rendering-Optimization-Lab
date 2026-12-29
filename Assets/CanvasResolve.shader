Shader "Hidden/LightLab/CanvasResolve"
{
    Properties { _MainTex("Scene",2D)="black" {} }
    SubShader
    {
        ZTest Always ZWrite Off Cull Off
        CGINCLUDE
        #include "UnityCG.cginc"
        Texture2D<float4> _MainTex;
        float4 _MainTex_TexelSize;
        float4 _Lens;
        Texture2D<float4> _Original;
        float _Split;
        int2 limit(){return int2(_MainTex_TexelSize.zw)-1;}
        float4 tap(int2 p){return _MainTex.Load(int3(clamp(p,0,limit()),0));}
        // Integrate an estimated straight boundary across the pixel.
        // On oblique edges the uncovered sliver is a triangle.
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
            return coverage(fromNext?1-d:d,diag);
        }
        float4 resolve(v2f_img i):SV_Target
        {
            int2 p=int2(i.uv*_MainTex_TexelSize.zw);
            float4 a=tap(p);
            float4 l=tap(p-int2(1,0)),r=tap(p+int2(1,0));
            float4 u=tap(p-int2(0,1)),v=tap(p+int2(0,1));
            float4 tags=round(float4(l.a,r.a,u.a,v.a)*255);
            float center=round(a.a*255);
            if(center==255)center=0;
            tags=tags==255?0:tags;
            [branch] if(max(center,max(max(tags.x,tags.y),max(tags.z,tags.w)))<16)
                return float4(a.rgb,1);
            float4 w;
            [unroll] for(int j=0;j<4;j++)
                w[j]=max(contribution(center,j,false),contribution(tags[j],j^1,true));
            float area=dot(w,1);
            float3 d=w.x*(l.rgb-a.rgb)+w.y*(r.rgb-a.rgb)+w.z*(u.rgb-a.rgb)+w.w*(v.rgb-a.rgb);
            return float4(a.rgb+d/max(1,2*area),1);
        }
        // Point sampling makes Z a true inspection of output pixels.
        float4 display(v2f_img i):SV_Target
        {
            float2 uv=i.uv;
            if(_Lens.z>1)uv=_Lens.xy+(uv-.5)/_Lens.z;
            int2 p=clamp(int2(uv*_MainTex_TexelSize.zw),0,limit());
            if(abs(i.uv.x-_Split)<_MainTex_TexelSize.x)return float4(.20,.98,.85,1);
            return float4(i.uv.x<_Split?_Original.Load(int3(p,0)).rgb:tap(p).rgb,1);
        }
        float4 reference(v2f_img i):SV_Target
        {
            int scale=(int)_Lens.w;
            int2 base=int2(i.uv*_MainTex_TexelSize.zw/scale)*scale;
            float3 sum=0;
            [loop] for(int y=0;y<scale;y++)
            [loop] for(int x=0;x<scale;x++)
                sum+=_MainTex.Load(int3(base+int2(x,y),0)).rgb;
            return float4(sum/(scale*scale),1);
        }
        ENDCG
        Pass
        {
            CGPROGRAM
            #pragma target 4.5
            #pragma vertex vert_img
            #pragma fragment resolve
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma target 4.5
            #pragma vertex vert_img
            #pragma fragment display
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma target 4.5
            #pragma vertex vert_img
            #pragma fragment reference
            ENDCG
        }
    }
}
