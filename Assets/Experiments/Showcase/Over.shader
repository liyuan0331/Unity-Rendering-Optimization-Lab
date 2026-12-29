Shader "Duel/Over" {
 Properties { _MainTex("Premultiplied mist",2D)="black"{} _Dst("Destination",Float)=10 }
 SubShader {Pass {
    Cull Off ZTest Always ZWrite Off Blend One [_Dst]
    CGPROGRAM
    #pragma vertex vert_img
    #pragma fragment frag
    #include "UnityCG.cginc"
    sampler2D _MainTex;
    float _MistScale;
    float4 frag(v2f_img i):SV_Target{
        float2 uv=float2(i.uv.x*_MistScale,i.uv.y);
        return tex2D(_MainTex,uv)*step(uv.x,1);
    }
    ENDCG
 }}
}
