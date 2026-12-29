Shader "Yuan/LanternView" {
 Properties { _Views("Paper views",2D)="black"{} }
 SubShader {
 Tags { "Queue"="Geometry+10" }
 Pass {
    Cull Off ZWrite On ZTest LEqual
    Blend One OneMinusSrcAlpha
    CGPROGRAM
    #pragma vertex vert
    #pragma fragment frag
    #pragma target 3.5
    #pragma multi_compile_instancing
    #pragma multi_compile_local __ LAB_DIAGNOSTIC
    #pragma multi_compile_local __ LAMP_SINGLE
    #include "UnityCG.cginc"
    #include "../PaperCommon.cginc"
    #include "../LampGlow.cginc"
    sampler2D _Views;
    #include "Patch.cginc"
    struct App {float4 p:POSITION; float4 mark:TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID};
    struct V {
        float4 pos:SV_POSITION;
        float2 local:TEXCOORD0;
        float4 frames:TEXCOORD1;
        float4 lamp:TEXCOORD2;
        float4 variation:TEXCOORD3;
        float4 glow:TEXCOORD4;
    };
    V vert(App i){
        UNITY_SETUP_INSTANCE_ID(i);
        V o;
        // Native LOD supplies the individual transform. The grouped variant
        // reconstructs the same basis from the 64 marks and shared wind.
        #if defined(LAMP_SINGLE)
        float3 center=unity_ObjectToWorld._m03_m13_m23;
        float size=length(unity_ObjectToWorld._m00_m10_m20);
        float3 right=unity_ObjectToWorld._m00_m10_m20/size;
        float3 axis=unity_ObjectToWorld._m01_m11_m21/size;
        float3 forward=unity_ObjectToWorld._m02_m12_m22/size;
        #else
        float size;
        float3 angles;
        float3 center=patchLamp(i.mark,size,angles);
        float3 s,c;
        sincos(angles,s,c);
        // Columns of Ry * Rx * Rz, matching Quaternion.Euler.
        float3 a=float3(c.y,0,-s.y);
        float3 b=float3(s.y*s.x,c.x,c.y*s.x);
        float3 forward=float3(s.y*c.x,-s.x,c.y*c.x);
        float3 axis=b*c.z-a*s.z;
        float3 right=a*c.z+b*s.z;
        #endif
        float3 toEye=normalize(_WorldSpaceCameraPos-center);
        float3 across=normalize(cross(axis,toEye));
        float3 up=cross(toEye,across);
        float3 v=float3(dot(right,toEye),dot(axis,toEye),dot(forward,toEye));
        float az=frac(atan2(v.x,v.z)*.15915494309+1)*16;
        float el=clamp(asin(clamp(v.y,-1,1))*5.72957795+4,0,8);
        o.frames=float4(floor(az),floor(el),frac(az),frac(el));
        float kind=lampType(size);
        float d=center.z;
        o.local=i.p.xy*float2(.62,.85);
        float3 world=center+size*(o.local.x*across+o.local.y*up);
        float4 pointVS=mul(UNITY_MATRIX_V,float4(world,1));
        o.pos=mul(UNITY_MATRIX_P,pointVS);
        o.glow=paperGlowCoord(mul(UNITY_MATRIX_V,float4(center,1)).xyz,pointVS.xyz,size);
        o.lamp=float4(d,size,kind,v.y);
        o.variation=float4(saturate(.48+.58*sin(d*2.7)),.11*sin(_Angle*4+d*3.6),toEye.z,1);
        return o;
    }
    float4 samplePaper(float2 p,float4 frames){
        float2 uv=clamp(p/.026+float2(24,32),float2(.5,.5),float2(47.5,63.5));
        float2 lo=frames.xy,hi=float2(fmod(lo.x+1,16),min(8,lo.y+1));
        float2 a=(lo*float2(48,64)+uv)/float2(768,576);
        float2 b=(hi*float2(48,64)+uv)/float2(768,576);
        float4 c0=lerp(tex2D(_Views,a),tex2D(_Views,float2(b.x,a.y)),frames.z);
        float4 c1=lerp(tex2D(_Views,float2(a.x,b.y)),tex2D(_Views,b),frames.z);
        return lerp(c0,c1,frames.w);
    }
    float4 frag(V i,out float depth:SV_Depth):SV_Target{
        float d=i.lamp.x,scale=i.lamp.y,kind=i.lamp.z,tilt=i.lamp.w;
        // Reconstruct height on the visible shell, not the flat card.
        float2 p=i.local;
        float t=saturate(.5+(p.y+tilt*.28)/1.22);
        // Quadratic through widths at bottom, middle and top.
        float middle=4*t*(1-t);
        float delta=lampWidth(kind)*middle;
        float ripple=.013*sin(t*8-_Angle*3+d);
        float stretch=(1+delta)*(1+ripple);
        float2 source=float2(p.x/stretch,p.y+tilt*delta*.32);
        float4 atlas=samplePaper(source,i.frames);
        float sdf=(atlas.x-.5)*.32;
        float filterWidth=clamp(.60*max(length(ddx(p)),length(ddy(p))),.006,.26);
        float alpha=saturate(.5+sdf/filterWidth);
        clip(alpha-.005);
        float dz=(atlas.y-.5)*1.6*stretch;
        float cameraDepth=d-_WorldSpaceCameraPos.z+dz*scale*i.variation.z;
        float4 projected=mul(UNITY_MATRIX_P,float4(0,0,-cameraDepth,1));
        depth=projected.z/projected.w;
        #if defined(SHADER_API_GLES3) || defined(SHADER_API_GLCORE)
          depth=.5*depth+.5;
        #endif
        #if defined(LAB_DIAGNOSTIC)
        #if defined(LAMP_SINGLE)
        if(_ShowTier>.5)return float4(float3(.18,.88,1)*(.5*atlas.w+.34+.11*t)*alpha,alpha);
        #endif
        return float4(inspectionColor(.5*atlas.w+.34+.11*t)*alpha,alpha);
        #else
        float warmth=atlas.z*1.1+i.variation.y*(1-saturate(t*2.1));
        float3 red=lerp(float3(.71,.048,.045),float3(1,.325,.061),i.variation.x);
        float3 c=lerp(red,float3(1,.68,.177),saturate(warmth));
        c=lerp(c,float3(1,.99,.67),smoothstep(.59,1.04,warmth))*atlas.w;
        // The soft edge writes depth too. Only the paper color is coverage
        // weighted. The full halo contribution continues across the edge.
        return float4(paperAir(tintPaper(c,kind),d)*alpha+paperGlow(i.glow),alpha);
        #endif
    }
    ENDCG
 }}
}
