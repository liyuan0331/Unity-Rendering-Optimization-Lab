Shader "Duel/Road" {
 Properties { _Noise("Noise",2D)="gray"{} }
 SubShader {
 Tags {"RenderType"="Opaque"}
 CGPROGRAM
 #pragma target 3.0
 #pragma surface surf Standard nofog nolightmap nodynlightmap noambient novertexlights exclude_path:deferred exclude_path:prepass
 #include "RoadMaterial.cginc"
 struct Input { float3 worldPos; };
 void surf(Input i,inout SurfaceOutputStandard o){wetRoad(i.worldPos,o);}
 ENDCG
 }
}
