Shader "DeepSignal/Water Particles"
{
 Properties{_Color("Tint",Color)=(.4,.85,1,1) _Ring("Bubble ring",Range(0,1))=0 _Softness("Soft depth",Float)=.3}
 SubShader
 {
  Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent"}
  Pass
  {
   Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Off
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_instancing
   #pragma multi_compile_fog
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
   CBUFFER_START(UnityPerMaterial)
   half4 _Color;float _Ring,_Softness;
   CBUFFER_END
   struct A{float4 positionOS:POSITION;float2 uv:TEXCOORD0;half4 color:COLOR;UNITY_VERTEX_INPUT_INSTANCE_ID};
   struct V{float4 positionCS:SV_POSITION;float2 uv:TEXCOORD0;half4 color:COLOR;float eye:TEXCOORD1;float fog:TEXCOORD2;UNITY_VERTEX_OUTPUT_STEREO};
   V vert(A i){V o;UNITY_SETUP_INSTANCE_ID(i);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);float3 w=TransformObjectToWorld(i.positionOS.xyz);o.positionCS=TransformWorldToHClip(w);o.eye=-TransformWorldToView(w).z;o.uv=i.uv;o.color=i.color*_Color;o.fog=ComputeFogFactor(o.positionCS.z);return o;}
   half4 frag(V i):SV_Target{UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);float r=length(i.uv*2-1);float soft=pow(saturate(1-r),2);float ring=exp(-pow((r-.74)*12,2))*.55+exp(-pow(length(i.uv-float2(.32,.7))*13,2))*.4;float z=LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(i.positionCS)),_ZBufferParams);float fade=saturate((z-i.eye)/max(.01,_Softness));return half4(MixFog(i.color.rgb,i.fog),i.color.a*lerp(soft,ring,_Ring)*fade);}
   ENDHLSL
  }
 }
}
