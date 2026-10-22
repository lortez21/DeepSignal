Shader "DeepSignal/Water Beam"
{
 Properties{_Color("Scattering",Color)=(.14,.65,.7,.09)}
 SubShader
 {
  Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Transparent-10"}
  Pass
  {
   Blend SrcAlpha One ZWrite Off Cull Off
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_instancing
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
   CBUFFER_START(UnityPerMaterial)
   half4 _Color;
   CBUFFER_END
   struct A{float4 positionOS:POSITION;float2 uv:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID};
   struct V{float4 positionCS:SV_POSITION;float2 uv:TEXCOORD0;float3 w:TEXCOORD1;UNITY_VERTEX_OUTPUT_STEREO};
   V vert(A i){V o;UNITY_SETUP_INSTANCE_ID(i);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);o.w=TransformObjectToWorld(i.positionOS.xyz);o.positionCS=TransformWorldToHClip(o.w);o.uv=i.uv;return o;}
   half4 frag(V i):SV_Target{UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);float3 axis=normalize(TransformObjectToWorldDir(float3(0,0,1)));float view=saturate(1-abs(dot(normalize(GetCameraPositionWS()-i.w),axis)));float d=LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(i.positionCS)),_ZBufferParams)+TransformWorldToView(i.w).z;return half4(_Color.rgb,_Color.a*pow(saturate(1-i.uv.y),2)*smoothstep(0,.08,i.uv.y)*saturate(d/.6)*(.3+.7*view));}
   ENDHLSL
  }
 }
}
