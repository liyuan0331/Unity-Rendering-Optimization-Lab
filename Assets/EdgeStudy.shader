Shader "Hidden/LightLab/EdgeStudy"
{
    Properties { _MainTex("Scene",2D)="black" {} }
    SubShader
    {
        ZTest Always ZWrite Off Cull Off
        CGINCLUDE
        #include "UnityCG.cginc"
        Texture2D<float4> _MainTex;
        float4 _MainTex_TexelSize;
        Texture2D<float> _Edges;
        float4 _Zoom;
        int _Mode;
        float _Split;

        int2 pixelAt(float2 uv)
        {
            return clamp(int2(uv*_MainTex_TexelSize.zw),0,int2(_MainTex_TexelSize.zw)-1);
        }

        // R8 bits 0..3: tag change, bits 4..7: RGB contrast >= 24/255.
        // Each nibble holds the four directions (-X,+X,-Y,+Y).
        uint comparePair(float4 center,float4 neighbor)
        {
            float4 d=abs(center-neighbor);
            return (d.a>.5/255.0 ? 1u:0u) | (max(d.x,max(d.y,d.z))>23.5/255.0 ? 16u:0u);
        }

        float classify(v2f_img i) : SV_Target
        {
            int2 p=pixelAt(i.uv);
            int2 hi=int2(_MainTex_TexelSize.zw)-1;
            float4 c=_MainTex.Load(int3(p,0));
            uint code= comparePair(c,_MainTex.Load(int3(max(p.x-1,0),p.y,0)))
                     | (comparePair(c,_MainTex.Load(int3(min(p.x+1,hi.x),p.y,0)))<<1)
                     | (comparePair(c,_MainTex.Load(int3(p.x,max(p.y-1,0),0)))<<2)
                     | (comparePair(c,_MainTex.Load(int3(p.x,min(p.y+1,hi.y),0)))<<3);
            return code/255.0;
        }

        float4 inspect(v2f_img i) : SV_Target
        {
            float2 uv=i.uv;
            if (_Zoom.z>1) uv=_Zoom.xy+(uv-.5)/_Zoom.z;
            int2 p=pixelAt(uv);
            float3 rgb=_MainTex.Load(int3(p,0)).rgb;
            if (_Mode==1) return float4(rgb,1);
            if (_Mode==6)
            {
                if (abs(i.uv.x-_Split)<1.0/_MainTex_TexelSize.z) return float4(.94,.97,.99,1);
                if (i.uv.x<_Split) return float4(rgb,1);
            }
            uint bits=(uint)round(255*_Edges.Load(int3(p,0)));
            bool geometry=(bits & 15u)!=0;
            bool contrast=(bits & 240u)!=0;
            float3 high=float3(1,.75,.22), low=float3(.17,.95,.94), colorOnly=float3(1,.37,.69);
            float3 ink=geometry ? (contrast ? high:low):colorOnly;
            float3 bg=float3(.028,.046,.078);
            if (_Mode==4) return float4(contrast ? float3(.95,.96,1):bg,1);
            if (_Mode==2) bg=rgb*.46;
            if (_Mode==5 && bits==0)
            {
                float v=0;
                [unroll] for (int y=-1;y<=1;y++)
                [unroll] for (int x=-1;x<=1;x++)
                    v=max(v,_Edges.Load(int3(clamp(p+int2(x,y),0,int2(_MainTex_TexelSize.zw)-1),0)));
                if (v>0) bg=float3(.20,.35,.64);
            }
            return float4(bits!=0 ? ink:bg,1);
        }
        ENDCG

        Pass
        {
            CGPROGRAM
            #pragma target 4.5
            #pragma vertex vert_img
            #pragma fragment classify
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma target 4.5
            #pragma vertex vert_img
            #pragma fragment inspect
            ENDCG
        }
    }
}
