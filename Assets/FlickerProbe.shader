Shader "Hidden/LightLab/FlickerProbe"
{
    Properties { _MainTex("Scene",2D)="black" {} }
    SubShader
    {
        ZTest Always ZWrite Off Cull Off
        CGINCLUDE
        #include "UnityCG.cginc"
        Texture2D<float4> _MainTex,_Reference,_Previous,_OldReference,_Delta,_Earlier,_Marks;
        float4 _MainTex_TexelSize,_Zoom;
        float2 _Fit;
        int _History,_Wall,_Cut,_View;
        float peak(float3 c){return max(c.x,max(c.y,c.z));}

        // Store a signed difference in display code values. Half floats
        // represent every integer in [-510,510] without rounding.
        float4 change(v2f_img i):SV_Target
        {
            int3 p=int3(i.uv*_MainTex_TexelSize.zw,0);
            if(_History==0)return 0;
            float3 a=round(255*_MainTex.Load(p).rgb)-round(255*_Previous.Load(p).rgb);
            float3 b=round(255*_Reference.Load(p).rgb)-round(255*_OldReference.Load(p).rgb);
            return float4(a-b,peak(abs(b)));
        }
        // Only consecutive opposite excursions of the SAME channel count.
        // On deliberate light cuts, retain the response error, never treat
        // either side of the discontinuity as ordinary shimmer.
        float4 mark(v2f_img i):SV_Target
        {
            int3 p=int3(i.uv*_MainTex_TexelSize.zw,0);
            if(_Wall && abs(round(255*_Reference.Load(p).a)-4)>.5)return 0;
            float4 d=_Delta.Load(p);
            float3 prev=_Earlier.Load(p).rgb;
            float3 flip=(d.rgb*prev<0)?min(abs(d.rgb),abs(prev)):0;
            float reverse=_History>=2 && !_Cut?peak(flip):0;
            return float4(min(255,peak(abs(d.rgb))),reverse,d.a,255)/255.;
        }
        float4 preview(v2f_img i):SV_Target
        {
            float2 uv=(i.uv-.5)*_Fit+.5;
            if(any(uv<0) || any(uv>1))return float4(.04,.06,.085,1);
            if(_Zoom.z>1)uv=_Zoom.xy+(uv-.5)/_Zoom.z;
            int3 p=int3(clamp(int2(uv*_MainTex_TexelSize.zw),0,int2(_MainTex_TexelSize.zw)-1),0);
            float3 c=_MainTex.Load(p).rgb;
            if(_View==0)return float4(c,1);
            if(_View==1)return float4(_Reference.Load(p).rgb,1);
            float4 m=round(255*_Marks.Load(p));
            if(m.a<1)return float4(c*.40,1);
            float3 paper=lerp(c*.48,float3(.12,.83,.88),.68*saturate(m.b/42));
            if(_Cut && m.r>=16)paper=lerp(paper,float3(1,.27,.68),saturate(.6+m.r/100));
            if(!_Cut && m.g>=8)paper=lerp(paper,float3(1,.56,.05),saturate(.7+m.g/75));
            return float4(paper,1);
        }
        ENDCG
        Pass
        {
            CGPROGRAM
            #pragma target 4.5
            #pragma vertex vert_img
            #pragma fragment change
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma target 4.5
            #pragma vertex vert_img
            #pragma fragment mark
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma target 4.5
            #pragma vertex vert_img
            #pragma fragment preview
            ENDCG
        }
    }
}
