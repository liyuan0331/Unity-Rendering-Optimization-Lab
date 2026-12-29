Shader "Hidden/LightLab/StressSurface"
{
    SubShader
    {
        Tags { "Queue"="Geometry" "RenderType"="Opaque" }
        Pass
        {
            Cull Off ZWrite On ZTest LEqual
            CGPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #pragma multi_compile_local __ LAB_CITY
            #pragma multi_compile_local __ LAB_CANVAS LAB_WINDOWS_ONLY
            #pragma multi_compile_local __ LAB_DENSE LAB_GROUPED LAB_ACCENT
            #if defined(LAB_CITY) && (defined(LAB_CANVAS) || defined(LAB_WINDOWS_ONLY))
            #define CANVAS_FACADE
            #include "CanvasCoverage.hlsl"
            #include "CanvasWindows.hlsl"
            #if defined(LAB_DENSE) || defined(LAB_GROUPED) || defined(LAB_ACCENT)
            #include "DenseWindows.hlsl"
            #endif
            #ifdef LAB_GROUPED
            #include "GroupWindows.hlsl"
            #elif defined(LAB_ACCENT)
            #include "AccentWindows.hlsl"
            #endif
            #endif
            #ifdef LAB_CITY
            #include "CityReceiver.hlsl"
            #endif
            int _ReferenceIDs;
            struct Varyings
            {
                float4 pos : SV_POSITION;
                float3 paint : COLOR;
                float2 grid : TEXCOORD0;
                nointerpolation uint id : TEXCOORD1;
                #ifdef LAB_CITY
                float2 corner : TEXCOORD2;
                #ifdef CANVAS_FACADE
                nointerpolation float4 duv : TEXCOORD3;
                nointerpolation float4 dw : TEXCOORD4;
                float depth : TEXCOORD5;
                #endif
                #endif
            };
            Varyings vert(float4 p:POSITION,float4 paint:COLOR,float3 data:TEXCOORD0,float2 corner:TEXCOORD1)
            {
                Varyings o;
                o.pos=UnityObjectToClipPos(p);
                o.paint=paint.rgb;
                o.id=(uint)data.x;
                o.grid=data.yz;
                #ifdef LAB_CITY
                o.corner=corner;
                #ifdef CANVAS_FACADE
                canvasPlane(o.id,o.duv,o.dw);
                o.depth=o.pos.w;
                #endif
                #endif
                return o;
            }
            float4 frag(Varyings i) : SV_Target
            {
                // In a separate offline render, keep a full ID even where two
                // unrelated surfaces happen to reuse the same 8-bit runtime tag.
                if (_ReferenceIDs!=0)
                    return float4(i.id&255u,(i.id>>8u)&255u,i.id>>16u,255u)/255.0;
                float3 c=i.paint;
                #ifdef CANVAS_FACADE
                float2 du=(i.duv.xy-i.corner.x*i.dw.xy)*i.depth;
                float2 dv=(i.duv.zw-i.corner.y*i.dw.xy)*i.depth;
                float2 width=max(.00001,float2(length(du),length(dv))*i.dw.zw);
                float ink=0;
                #ifdef LAB_CANVAS
                ink=panelInk(i.corner,float2(du.x,dv.x),float2(du.y,dv.y));
                #endif
                if(i.grid.x>=0)
                {
                    float light=sqrt(.28+1.55*min(cityFacade(i.id,i.corner),1.3));
                    #ifdef LAB_GROUPED
                    return float4(groupWindows(i.grid,i.id,c,light,du*i.dw.z,dv*i.dw.w,i.dw.zw),ink);
                    #elif defined(LAB_ACCENT)
                    return float4(accentWindows(i.grid,i.id,c,light,du*i.dw.z,dv*i.dw.w,i.dw.zw),ink);
                    #elif defined(LAB_DENSE)
                    return float4(denseWindows(i.grid,i.id,c,light,du*i.dw.z,dv*i.dw.w),ink);
                    #else
                    return float4(canvasWindows(i.grid,i.id,c,light,width),ink);
                    #endif
                }
                #endif
                bool emissive=false;
                if (i.grid.x>=0)
                {
                    uint2 cell=(uint2)floor(i.grid);
                    uint h=cell.x*1973u+cell.y*9277u+i.id*26699u;
                    h=(h^(h>>9u))*1597334677u;
                    float2 f=abs(frac(i.grid)-.5);
                    float3 glass=(h%7u<2u) ? float3(1,.80,.48) : c*.56+float3(.025,.056,.075);
                    if(f.x<.32 && f.y<.30) c=glass;
                    emissive=f.x<.32 && f.y<.30 && h%7u<2u;
                }
                #ifdef LAB_CITY
                if(!emissive && useCity(i.pos.x))
                {
                    float direct=cityFacade(i.id,i.corner);
                    // Keep the windows that are lit independent of the ceiling lamp.
                    c*=sqrt(.28+1.55*min(direct,1.3));
                }
                #endif
                #if defined(LAB_CITY) && defined(LAB_CANVAS)
                return float4(saturate(c),ink);
                #else
                return float4(saturate(c),(14u+i.id%242u)/255.0);
                #endif
            }
            ENDCG
        }
    }
}
