Shader "Hidden/LightLab/AccentProbe"
{
    SubShader
    {
        ZTest Always ZWrite Off Cull Off
        Pass
        {
            CGPROGRAM
            #pragma target 4.5
            #pragma vertex vert_img
            #pragma fragment scan
            #include "UnityCG.cginc"
            #include "../DenseWindows.hlsl"
            #include "../GroupWindows.hlsl"
            #include "../AccentWindows.hlsl"
            StructuredBuffer<float4> _Samples;
            int _Prior;
            float4 scan(v2f_img i):SV_Target
            {
                uint row=(uint)i.pos.y;
                float4 key=_Samples[row*2],wall=_Samples[row*2+1];
                float span=.48+.84*floor(i.pos.x)/168.;
                float2 du=float2(span,0),dv=float2(0,span*.75);
                uint id=(uint)key.x;
                float2 cells=float2(key.w,wall.w);
                float3 c=_Prior!=0?groupWindows(key.yz,id,wall.rgb,1,du,dv,cells)
                                  :accentWindows(key.yz,id,wall.rgb,1,du,dv,cells);
                // The next window starts 0.68 cells away. At this centre,
                // all samples in this sweep see only the selected pane.
                float coverage=min(1.,.64/span)*min(1.,.60/(.75*span));
                return float4(c.r,lerp(saturate(wall.r),1.,coverage),row<128?1.:0.,1);
            }
            ENDCG
        }
    }
}
