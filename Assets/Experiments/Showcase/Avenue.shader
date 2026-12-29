Shader "Lab13/Avenue" {
 SubShader {Pass {
    Cull Off
    CGPROGRAM
    #pragma target 3.0
    #pragma vertex vert
    #pragma fragment frag
    #include "UnityCG.cginc"

    float3 _Cab;

    struct V {float4 p:SV_POSITION;float3 w:TEXCOORD0;float3 n:TEXCOORD1;float4 c:COLOR;};
    V vert(float4 p:POSITION,float3 n:NORMAL,float4 c:COLOR)
    {
        V o;o.p=UnityObjectToClipPos(p);o.n=UnityObjectToWorldNormal(n);
        o.w=mul(unity_ObjectToWorld,p).xyz;o.c=c;return o;
    }
    float4 frag(V i):SV_Target
    {
        float3 v=normalize(_WorldSpaceCameraPos-i.w);
        float3 n=normalize(i.n);if(dot(n,v)<0)n=-n;
        float3 l=normalize(float3(.45,1,-.38));
        float spec=pow(saturate(dot(normalize(v+l),n)),34);
        float rim=pow(1-saturate(dot(n,v)),3);
        float3 c=i.c.rgb*(.56+.56*saturate(dot(l,n)))+spec*.32+rim*float3(.13,.21,.27);
        c+=float3(.03,.13,.27)*rim;
        if(i.c.a>.001)c=i.c.rgb;
        return float4(c,1);
    }
    ENDCG
 } }
}
