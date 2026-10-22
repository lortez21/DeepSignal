Shader "DeepSignal/Ocean Surface"
{
 Properties{_OceanTime("Ocean time",Float)=0 _Deep("Deep water",Color)=(.008,.055,.075,1) _Sky("Sky reflection",Color)=(.25,.41,.46,1)}
 SubShader
 {
  Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque"}
  Pass
  {
   Tags{"LightMode"="UniversalForward"} Cull Off
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_fog
   #pragma multi_compile_instancing
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
   CBUFFER_START(UnityPerMaterial)
   float _OceanTime;half4 _Deep,_Sky;
   CBUFFER_END
   float wave(float2 p){float t=_OceanTime;return .22*sin(dot(p,float2(.38,.16))+t*.65)+.12*sin(dot(p,float2(-.16,.6))-t*.9)+.06*sin(dot(p,float2(.8,.9))+t*1.15);}
   float3 normalWater(float2 p){float t=_OceanTime;float2 g=.22*float2(.38,.16)*cos(dot(p,float2(.38,.16))+t*.65)+.12*float2(-.16,.6)*cos(dot(p,float2(-.16,.6))-t*.9)+.06*float2(.8,.9)*cos(dot(p,float2(.8,.9))+t*1.15);g+=.035*float2(cos(p.x*3.8+t*1.4+p.y),sin(p.y*4.3-t*1.9+p.x));return normalize(float3(-g.x,1,-g.y));}
   struct A{float4 positionOS:POSITION;UNITY_VERTEX_INPUT_INSTANCE_ID};struct V{float4 positionCS:SV_POSITION;float3 w:TEXCOORD0;float fog:TEXCOORD1;UNITY_VERTEX_OUTPUT_STEREO};
   V vert(A i){V o;UNITY_SETUP_INSTANCE_ID(i);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);o.w=TransformObjectToWorld(i.positionOS.xyz);o.w.y+=wave(o.w.xz);o.positionCS=TransformWorldToHClip(o.w);o.fog=ComputeFogFactor(o.positionCS.z);return o;}
   half4 frag(V i):SV_Target{UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);float3 n=normalWater(i.w.xz),v=normalize(GetCameraPositionWS()-i.w);Light l=GetMainLight();float fres=.04+.96*pow(1-saturate(dot(n,v)),5);float spec=pow(saturate(dot(n,normalize(l.direction+v))),180);float crest=smoothstep(.32,.39,i.w.y)*.13;half3 c=lerp(_Deep.rgb,_Sky.rgb,fres)+l.color*spec*.8+crest*half3(.22,.35,.36);return half4(MixFog(c,i.fog),1);}
   ENDHLSL
  }
 }
}
