Shader "EchoMine/Ink" {
 SubShader {
  Pass {
   ZTest Always ZWrite Off Cull Off Blend SrcAlpha OneMinusSrcAlpha
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   struct v { float4 pos : POSITION; fixed4 color : COLOR; };
   struct f { float4 pos : SV_POSITION; fixed4 color : COLOR; };
   f vert(v i) { f o; o.pos = UnityObjectToClipPos(i.pos); o.color=i.color; return o; }
   fixed4 frag(f i) : SV_Target { return i.color; }
   ENDCG
  }
 }
}
