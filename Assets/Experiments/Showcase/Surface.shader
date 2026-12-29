Shader "Duel/Surface" {
 Properties{ _MainTex("Wet road",2D)="black"{} }
 SubShader {Pass {
    CGPROGRAM
    #pragma vertex vert
    #pragma fragment frag
    #include "UnityCG.cginc"
    sampler2D _MainTex;
    struct V{float4 p:SV_POSITION;float4 uv:TEXCOORD0;};
    V vert(float4 p:POSITION){
        V o;o.p=UnityObjectToClipPos(p);
        o.uv=ComputeScreenPos(o.p);
        return o;
    }
    float4 frag(V i):SV_Target{return tex2Dproj(_MainTex,UNITY_PROJ_COORD(i.uv));}
    ENDCG
 }}
}
