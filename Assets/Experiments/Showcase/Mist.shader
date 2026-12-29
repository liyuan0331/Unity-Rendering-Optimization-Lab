Shader "Duel/Mist" {
 Properties { _Noise("Noise",2D)="gray"{} }
 SubShader {
 Tags { "Queue"="Transparent" "RenderType"="Transparent" }
 Pass {
    ZWrite Off Cull Off Blend One OneMinusSrcAlpha
    CGPROGRAM
    #pragma target 3.5
    #pragma multi_compile_local __ LAB_PARTICLES
    #pragma multi_compile_instancing
    #pragma multi_compile_local __ LAB_DIAGNOSTIC
    #pragma vertex vert
    #pragma fragment frag
    #include "UnityCG.cginc"
    #if defined(LAB_DIAGNOSTIC)
    #include "SamplingView.hlsl"
    #endif
    float3 _Cab;
    float _Density,_Beat;
    sampler2D _Noise;
    struct V {float4 p:SV_POSITION;float4 uv:TEXCOORD0;float4 color:TEXCOORD1;};
    struct App {
        float4 p:POSITION;
        #if !defined(LAB_PARTICLES)
        float4 seed:TEXCOORD0;
        #endif
        UNITY_VERTEX_INPUT_INSTANCE_ID
    };
    float4 generatedSeed(uint id)
    {
        uint4 x=id*4u+uint4(941,942,943,944);
        x^=x>>16; x*=0x7feb352du;
        x^=x>>15; x*=0x846ca68bu;
        x^=x>>16;
        return float4(x&0x00ffffffu)*(1.0/16777216.0);
    }
    V vert(App input)
    {
        UNITY_SETUP_INSTANCE_ID(input);
        float4 p=input.p;
        #if defined(LAB_PARTICLES)
        uint id=(uint)round(unity_ObjectToWorld._m03*65536.0+p.z);
        float4 seed=generatedSeed(id);
        #else
        float4 seed=input.seed;
        #endif
        float age=frac(seed.x+_Beat*(3+floor(seed.w*4)));
        float side=seed.z>.5?1:-1;
        float3 pos=_Cab+float3(-.085-.17*age+.055*(seed.y-.5),
            .021+age*age*(.081+.07*seed.z),side*(.04+age*.061)+.026*(seed.w-.5));
        float r=(.044+.072*age)*(.78+.46*seed.y);
        float3 center=mul(UNITY_MATRIX_V,float4(pos,1)).xyz;
        center.xy+=r*p.xy;
        V o;o.p=mul(UNITY_MATRIX_P,float4(center,1));
        o.uv=float4(p.xy,seed.y*3+age*.4,seed.z*3-age*.5);
        o.color.rgb=lerp(float3(1,.32,.13),float3(.14,.66,1),step(0,side));
        o.color.a=_Density*smoothstep(0,.15,age)*(1-smoothstep(.62,1,age));
        return o;
    }
    // Integrate density and glow through the local volume of each plume.
    float4 frag(V i):SV_Target
    {
        float2 p=i.uv.xy;
        float radius=dot(p,p);
        float4 sum=0;
        [unroll] for(int j=0;j<8;j++){
            float z=(j+.5)*.25-1;
            float2 uv=i.uv.zw+p*.034+float2(.021,-.013)*z;
            float3 a=tex2D(_Noise,uv).rgb;
            float3 b=tex2D(_Noise,uv*2.7+.008*a.xy).rgb;
            float3 c=tex2D(_Noise,uv*6.1+.003*b.xy).rgb;
            float f=dot(.60*a+.29*b+.11*c,float3(.21,.57,.22));
            float thick=saturate(1-radius-z*z);
            // Concentrate density in coherent wisps. Thousands of contributions
            // below one 8-bit step otherwise drift when blended over clear vs colour.
            float extinction=thick*thick*smoothstep(.54,.74,f);
            float3 light=lerp(i.color.rgb,float3(.58,.69,.8),.25+.46*f);
            light*=.53+.47*saturate(f+z*.55);
            sum+=float4(light,1)*extinction;
        }
        float opacity=saturate(sum.a*i.color.a*1.35);
        #if defined(LAB_DIAGNOSTIC)
        return float4(LabSamples(i.p.xy,.85)*opacity,opacity);
        #else
        return float4(sum.rgb*(opacity/max(.0001,sum.a)),opacity);
        #endif
    }
    ENDCG
 }
 }
}
