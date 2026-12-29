Shader "Hidden/LightLab/CityHeight"
{
    SubShader
    {
        Pass
        {
            ZWrite Off ZTest Always Cull Off
            Blend One One
            BlendOp Max
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.5
            #include "UnityCG.cginc"
            struct Projected { float4 pos:SV_POSITION; float height:TEXCOORD0; };
            Projected vert(float4 vertex:POSITION)
            {
                Projected v;
                v.pos=float4(vertex.x,vertex.z,.5,1);
                #if UNITY_UV_STARTS_AT_TOP
                v.pos.y=-v.pos.y;
                #endif
                v.height=vertex.y;
                return v;
            }
            float frag(Projected v):SV_Target { return v.height; }
            ENDCG
        }
    }
}
