Shader "DeepSignal/Subtle Caustics"
{
 Properties{_Color("Tint",Color)=(.08,.25,.23,.13) _EffectTime("Time",Float)=0}
 SubShader
 {
  Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Transparent-20"}
  Pass
  {
   Blend SrcAlpha One ZWrite Off Offset -1,-1
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_fog
   #pragma multi_compile_instancing
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   CBUFFER_START(UnityPerMaterial)
   half4 _Color;float _EffectTime;
   CBUFFER_END
   struct A{float4 positionOS:POSITION;UNITY_VERTEX_INPUT_INSTANCE_ID};struct V{float4 positionCS:SV_POSITION;float3 w:TEXCOORD0;float fog:TEXCOORD1;UNITY_VERTEX_OUTPUT_STEREO};
   V vert(A i){V o;UNITY_SETUP_INSTANCE_ID(i);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);o.w=TransformObjectToWorld(i.positionOS.xyz);o.positionCS=TransformWorldToHClip(o.w);o.fog=ComputeFogFactor(o.positionCS.z);return o;}
   half4 frag(V i):SV_Target{float2 p=i.w.xz*.7;float t=_EffectTime*.22;float v=sin(p.x+sin(p.y*1.3+t))+sin(p.y+sin(p.x*1.4-t));float streak=pow(saturate(1-abs(v)*2.5),5);return half4(MixFogColor(_Color.rgb,half3(0,0,0),i.fog),_Color.a*streak);}
   ENDHLSL
  }
 }
}
