Shader "DeepSignal/Readable Cockpit UI"
{
 Properties { [PerRendererData] _MainTex ("Texture",2D)="white"{} }
 SubShader
 {
  Tags { "Queue"="Overlay" "RenderType"="Transparent" "IgnoreProjector"="True" }
  Cull Off Lighting Off ZWrite Off ZTest Always Blend SrcAlpha OneMinusSrcAlpha
  Pass
  {
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_instancing
   #include "UnityCG.cginc"
   struct a { float4 vertex:POSITION; float4 color:COLOR; float2 uv:TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
   struct v { float4 vertex:SV_POSITION; fixed4 color:COLOR; float2 uv:TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
   sampler2D _MainTex;fixed4 _TextureSampleAdd;
   v vert(a i){v o;UNITY_SETUP_INSTANCE_ID(i);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);o.vertex=UnityObjectToClipPos(i.vertex);o.color=i.color;o.uv=i.uv;return o;}
   fixed4 frag(v i):SV_Target {return (tex2D(_MainTex,i.uv)+_TextureSampleAdd)*i.color;}
   ENDCG
  }
 }
}
