Shader "EchoMine/Text" {
 Properties { _MainTex ("Glyphs", 2D) = "white" {} }
 SubShader {
  Pass {
   ZTest Always ZWrite Off Cull Off Blend SrcAlpha OneMinusSrcAlpha
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   sampler2D _MainTex;
   struct v {float4 pos:POSITION; float2 uv:TEXCOORD0; fixed4 color:COLOR;};
   struct f {float4 pos:SV_POSITION; float2 uv:TEXCOORD0; fixed4 color:COLOR;};
   f vert(v i){ f o; o.pos=UnityObjectToClipPos(i.pos);o.uv=i.uv;o.color=i.color;return o; }
   fixed4 frag(f i):SV_Target{fixed4 c=i.color;c.a*=tex2D(_MainTex,i.uv).a;return c;}
   ENDCG
  }
 }
}
