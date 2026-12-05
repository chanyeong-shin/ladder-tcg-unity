// 2026-12-05 user picked brightness mockup D: whole screen x1.25 under the CRT overlay (scanlines .20).
// Blend DstColor One gives dst*(1+src), so a flat _Gain of .25 multiplies what is already drawn by 1.25.
Shader "Breach/UI Brighten" {
 Properties { [PerRendererData] _MainTex("UI Texture",2D)="white" {} _Gain("Gain (screen x 1+gain)",Range(0,1))=.25 }
 SubShader {
  Tags {"Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True"}
  Cull Off Lighting Off ZWrite Off ZTest [unity_GUIZTestMode]
  Blend DstColor One
  Pass {
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   struct appdata {float4 vertex:POSITION;};
   struct v2f {float4 vertex:SV_POSITION;};
   float _Gain;
   v2f vert(appdata v){v2f o;o.vertex=UnityObjectToClipPos(v.vertex);return o;}
   fixed4 frag(v2f i):SV_Target{return fixed4(_Gain,_Gain,_Gain,1);}
   ENDCG
  }
 }
}
