Shader "Hidden/LightLab/Avenue"
{
    SubShader
    {
        Tags { "Queue"="Geometry+1" "RenderType"="Opaque" }
        Pass
        {
            Cull Off ZWrite On
            CGPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "CityReceiver.hlsl"
            #pragma multi_compile_local __ LAB_CANVAS LAB_STEADY_ROAD
            #pragma multi_compile_local __ LAB_DENSE
            #if defined(LAB_DENSE) && defined(LAB_CANVAS)
            #include "DenseCoverage.hlsl"
            #endif
            #ifdef LAB_STEADY_ROAD
            #include "SteadyRoad.hlsl"
            #endif
            #ifdef LAB_CANVAS
            #include "CanvasCoverage.hlsl"
            #endif
            sampler2D _VehicleShadow;
            float4 _Panel,_Paint,_Erase;
            float _Center,_Debug,_Road;
            struct V {
                float4 p:SV_POSITION;float3 world:TEXCOORD0;float3 n:TEXCOORD1;float4 c:COLOR;
                #ifdef LAB_CANVAS
                float3 panel:TEXCOORD2;
                #ifdef LAB_DENSE
                float3 hub:TEXCOORD3;
                #endif
                #endif
            };
            V vert(float4 p:POSITION,float3 n:NORMAL,float4 c:COLOR,float3 panel:TEXCOORD0)
            {
                V v;
                v.p=UnityObjectToClipPos(p);
                v.world=mul(unity_ObjectToWorld,p).xyz;
                v.n=UnityObjectToWorldNormal(n);
                v.c=c;
                #ifdef LAB_CANVAS
                v.panel=panel;
                #ifdef LAB_DENSE
                // Only the flat 3..8 mm ring of StreetCar.Wheel lies here.
                v.hub=float3(p.xy*1000,abs(abs(p.z)-.0085)<.000001 && abs(n.z)>.99999?1:0);
                #endif
                #endif
                return v;
            }
            float inside(float2 uv,float4 r)
            {
                return all(uv>=r.xy)&&all(uv<r.zw);
            }
            float3 mark(float3 c,float2 uv,float4 bounds,float3 dye)
            {
                if(!inside(uv,bounds))return c;
                float2 d=min(uv-bounds.xy,bounds.zw-uv);
                float edge=min(d.x,d.y/6)>0.0015?.15:.85;
                return lerp(c,dye,edge);
            }
            float3 road(float3 p,float light)
            {
                float2 q=float2(p.x,p.z-_Center);
                float2 uv=float2(q.x*.5+.5,q.y*3+.5);
                float2 shade=tex2D(_VehicleShadow,uv).rg;
                float z=abs(q.y);
                float3 base=float3(.43,.48,.54);
                float grain=sin(731*q.x+163*q.y)*sin(431*q.y-388*q.x)*saturate(1-length(fwidth(q))*390);
                #ifdef LAB_STEADY_ROAD
                base=steadyRoad(q,base);
                #else
                float aa=max(.00025,fwidth(q.y));
                // Asphalt, two narrow centre stripes and solid edge lines.
                float center=1-smoothstep(.0012,.0012+aa,abs(z-.0032));
                base=lerp(base,float3(1,.76,.25),center);
                float stripe=1-smoothstep(.0016,.0016+aa,abs(z-.119));
                base=lerp(base,float3(.95,.94,.83),stripe);
                if(z>.126)
                {
                    base=float3(.31,.36,.41);
                    if(z>.131)
                    {
                        base=float3(.73,.75,.73);
                        if(frac((q.x+.03)*14)<.018 || abs(z-.145)<.0006)base*=.74;
                        if(z<.137)base=(frac(q.x*6)<.5)?float3(.98,.77,.32):float3(.29,.32,.36);
                    }
                }
                if(abs(abs(q.x)-.51)<.052 && z<.112)
                {
                    float d=abs(frac(q.y*48)-.5);
                    base=lerp(base,float3(.89,.90,.86),1-smoothstep(.27,.29+aa*34,d));
                }
                #endif
                base+=grain*.009;
                float3 c=base*sqrt(.23+1.54*min(1.3,light)*(1-shade.x))*(1-.83*shade.y);
                if(_Debug>.5)
                {
                    c=mark(c,uv,_Erase,float3(1,.43,.13));
                    c=mark(c,uv,_Paint,float3(.12,.98,.89));
                }
                return c;
            }
            float4 frag(V i):SV_Target
            {
                float3 p=i.world;
                float light=cityRoom(0,p.xz*.5+.5);
                if(_Road>.5)return float4(saturate(road(p,light)),1);
                float3 view=normalize(_WorldSpaceCameraPos-p);
                float3 n=normalize(i.n);
                if(dot(n,view)<0)n=-n;
                float3 L=normalize(float3(_Panel.x,2,_Panel.y)-p);
                float diffuse=saturate(dot(L,n));
                float3 c=i.c.rgb;
                #if defined(LAB_DENSE) && defined(LAB_CANVAS)
                float2 dx=ddx(i.hub.xy),dy=ddy(i.hub.xy);
                [branch] if(i.hub.z>.5)
                {
                    float metal=spokeInk(i.hub.xy,dx,dy);
                    c=lerp(float3(24,37,53),float3(182,207,214),metal)/255.;
                }
                #endif
                float spec=pow(saturate(dot(normalize(view+L),n)),36);
                float gloss=saturate((c.b-c.r)*4);
                float3 lighting=lerp(float3(.45,.47,.54),float3(.78,.82,.86),n.y*.5+.5);
                c*=lighting+min(1,light)*(.23+.52*diffuse);
                c+=spec*float3(.25,.22,.19)*min(1,light);
                float fresnel=pow(1-saturate(dot(n,view)),3);
                float3 refl=reflect(-view,n);
                float band=smoothstep(.15,.83,refl.y);
                c+=gloss*float3(.22,.37,.45)*(.10+fresnel+.40*band);
                c+=gloss*float3(.06,.08,.09)*smoothstep(.72,.76,refl.y);
                if(i.c.a>.001)c=i.c.rgb*1.16;
                #ifdef LAB_CANVAS
                // Each fan triangle on a cap has only one outer edge.
                float d=i.panel.x;
                float ink=i.panel.z>.5?canvasInk(d,float2(ddx(d),ddy(d))):panelInk(i.panel.xy);
                #ifdef LAB_DENSE
                // Sector borders are already filtered. Keep the two rims.
                float2 radial=float2(ddx(i.panel.y),ddy(i.panel.y));
                if(i.hub.z>.5)ink=canvasInk(min(i.panel.y,1-i.panel.y),i.panel.y<.5?radial:-radial);
                #endif
                return float4(saturate(c),ink);
                #else
                return float4(saturate(c),1);
                #endif
            }
            ENDCG
        }
    }
}
