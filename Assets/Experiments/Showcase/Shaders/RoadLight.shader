Shader "Yuan/RoadLight" {
 Properties { _Noise("Noise",2D)="gray"{} }
 SubShader {
 Tags {"Queue"="Geometry+10" "RenderType"="Opaque" "DisableBatching"="True"}
 Pass {
    // The isolated target contains only the horizontal wet road.
    ZWrite Off ZTest Always Cull Off Blend One One ColorMask RGB
    CGPROGRAM
    #pragma target 3.5
    #pragma vertex vert
    #pragma fragment frag
    #pragma multi_compile_instancing
    #include "UnityCG.cginc"
    #include "UnityPBSLighting.cginc"
    #include "../RoadMaterial.cginc"
    float _Strength,_Radius,_Angle;
    struct App {float4 p:POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID};
    struct V {
        float4 p:SV_POSITION;
        float3 pos:TEXCOORD0;
        float3 center:TEXCOORD1;
        float3 color:TEXCOORD2;
    };
    V vert(App input){
        UNITY_SETUP_INSTANCE_ID(input);
        V o;
        float id=round(unity_ObjectToWorld._m03*65536.0+input.p.z);
        float3 orbit=frac(float3(.41421356,.732051,.618034)*id+float3(.5,0,0));
        float w=6.2831853*frac(id*.1863),angle=w+_Angle*(1+fmod(id,3));
        bool red=orbit.z>.5;
        o.center=_Cab+float3((orbit.x-.5)*.58+.043*sin(angle),
            .035+.048*orbit.y+.016*sin(w+3*_Angle),(red?-.123:.075)+.058*cos(angle));
        o.color=_Strength*(red?float3(1,.177,.047):float3(.1,.58,1));
        float2 extent=float2(1,.16);
        float2 ground=clamp(o.center.xz+input.p.xy*_Radius,-extent,extent);
        o.pos=float3(ground.x,.009,ground.y);
        o.p=UnityWorldToClipPos(o.pos);
        return o;
    }
    float4 frag(V i):SV_Target{
        float3 delta=i.center-i.pos;
        float r2=dot(delta,delta)/(_Radius*_Radius);
        float falloff=saturate((1-r2)/.36)/(1+25*r2);
        SurfaceOutputStandard s=(SurfaceOutputStandard)0;
        wetRoad(i.pos,s);
        s.Normal=float3(s.Normal.x,s.Normal.z,s.Normal.y);
        s.Alpha=1;
        UnityGI gi=(UnityGI)0;
        gi.light.dir=normalize(delta);
        gi.light.color=i.color*falloff;
        return LightingStandard(s,normalize(_WorldSpaceCameraPos-i.pos),gi);
    }
    ENDCG
 }
 }
}
