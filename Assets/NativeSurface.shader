Shader "Light Lab/Native Surface"
{
    Properties
    {
        _Color ("Diffuse",Color)=(1,1,1,1)
        _Atlas ("Surface radiance",2D)="black" {}
    }
    SubShader
    {
        // Vertex coordinates must stay local for face selection.
        Tags { "Queue"="Geometry" "RenderType"="Opaque" "DisableBatching"="True" }
        Pass
        {
            Cull Back ZWrite On ZTest LEqual
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local __ LAB_EDGE_IDS LAB_CANVAS
            #pragma multi_compile_local __ LAB_CITY
            #include "UnityCG.cginc"
            #ifdef LAB_CANVAS
            #include "CanvasCoverage.hlsl"
            #endif
            #ifdef LAB_CITY
            #include "CityReceiver.hlsl"
            #endif

            sampler2D _Atlas;
            float4 _Atlas_TexelSize;
            float3 _Albedo;
            float _Surface, _Display, _Divider, _Power;
            struct Varyings
            {
                float4 pos : SV_POSITION;
                centroid float2 uv : TEXCOORD0;
                float3 normal : TEXCOORD1;
                nointerpolation float kind : TEXCOORD2;
                nointerpolation float2 tile : TEXCOORD3;
            };

            Varyings vert(appdata_base input)
            {
                Varyings o;
                o.pos=UnityObjectToClipPos(input.vertex);
                o.normal=UnityObjectToWorldNormal(input.normal);
                float3 p=input.vertex.xyz+.5;
                float3 n=input.normal;
                uint face=(uint)_Surface;
                float2 uv=p.xz;
                o.kind=0;
                if (face<5)
                {
                    if (face==2) uv=p.xy;
                    else if (face>2) uv=p.zy;
                    if (face!=2 && n.z<-.5) o.kind=1; // Front lip of the open room
                }
                else if (face==5)
                {
                    if (n.y>.5) face=10;
                    else if (n.y<-.5) o.kind=1;
                    else if (abs(n.x)>.5) { face=n.x>0 ? 8:6; uv=p.zy; }
                    else { face=n.z>0 ? 9:5; uv=p.xy; }
                }
                else if (face==6) { face=7; uv=input.texcoord.xy; }
                else o.kind=2; // The ceiling emitter is a real mesh.
                o.tile=float2(face & 3u,face >> 2u);
                o.uv=uv;
                return o;
            }

            float4 frag(Varyings input) : SV_Target
            {
                if (_Display==4) return float4(normalize(input.normal)*.5+.5,1);
                // Clamp after interpolation. At silhouettes the pixel center can
                // lie outside a tiny MSAA-covered triangle, especially near a pole.
                float2 span=1.0/float2(4,3);
                float2 at=input.tile*span+.5*_Atlas_TexelSize.xy+saturate(input.uv)*(span-_Atlas_TexelSize.xy);
                float4 sampleRGB=tex2D(_Atlas,at);
                float divider=_ScreenParams.x*_Divider;
                bool direct=(_Display==1 || (_Display==3 && input.pos.x<divider));
                float3 light=direct ? sampleRGB.a*_Albedo:sampleRGB.rgb;
                #ifdef LAB_CITY
                if (_Surface!=1 && input.kind==0 && useCity(input.pos.x))
                {
                    // Retain the indirect estimate only, removing ALL legacy direct light.
                    float chart=_Surface==0 ? 0:_Surface-1;
                    light=max(0,sampleRGB.rgb-sampleRGB.a*_Albedo)+_Albedo*cityRoom(chart,input.uv);
                }
                #endif
                if (input.kind==1) light=0;
                if (input.kind==2) light=_Power;
                float3 rgb=saturate((light*(2.51*light+.03))/(light*(2.43*light+.59)+.14));
                #ifdef UNITY_COLORSPACE_GAMMA
                rgb=pow(rgb,1.0/2.2);
                #endif
                if (_Display==3 && abs(input.pos.x-divider)<1) rgb=float3(.82,.98,.92);
                #ifdef LAB_CANVAS
                if(_Surface==6)return float4(rgb,sphereInk(input.normal));
                return float4(rgb,panelInk(input.uv));
                #elif defined(LAB_EDGE_IDS)
                // 10.1 uses alpha tags on opaque surfaces only. Background = 0,
                // charts = 1..11, room lip = 12 and ceiling emitter = 13.
                float tag=input.kind==0 ? dot(input.tile,float2(1,4))+1:11+input.kind;
                return float4(rgb,tag/255.0);
                #else
                return float4(rgb,1);
                #endif
            }
            ENDCG
        }
    }
}
