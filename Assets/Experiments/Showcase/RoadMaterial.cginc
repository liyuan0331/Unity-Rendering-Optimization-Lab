 #include "SteadyRoad.hlsl"
 sampler2D _Noise;
 float3 _Cab;
 void wetRoad(float3 worldPos,inout SurfaceOutputStandard o){
     float2 p=worldPos.xz,q=p-_Cab.xz;
     float3 n=tex2D(_Noise,p*2.1).rgb;
     float3 flakes=tex2D(_Noise,p*6.0).rgb;
     float2 d=max(0,abs(q-float2(-.011,.007))-float2(.085,.028));
     float shade=1-smoothstep(.008,.045,length(d));
     float under=1-smoothstep(.032,.052,length(float2(max(0,abs(q.x)-.056),q.y)));
     float contact=1-smoothstep(.004,.018,length(abs(q)-float2(.064,.039)));
     float shadow=1-max(contact*.87,max(under*.77,shade*.55));
     float3 c=steadyRoad(p,float3(.147,.189,.265))*(.91+.13*n.y+.055*flakes.r);
     float2 l=float2((q.x-.107)*7,(abs(q.y)-.032)*45);
     float light=exp(-dot(l,l))*smoothstep(.096,.109,q.x);
     float glow=exp(-dot(q*float2(6,15),q*float2(6,15)));
     o.Albedo=c*.66*shadow;
     o.Normal=normalize(float3((n.xy+.44*flakes.xy-.72)*.118,1));
     o.Smoothness=.52+n.b*.27;o.Metallic=.23;
     o.Emission=(c*float3(.72,.79,.91)+light*float3(.40,.32,.16)+glow*float3(.01,.09,.11))*shadow;
 }
