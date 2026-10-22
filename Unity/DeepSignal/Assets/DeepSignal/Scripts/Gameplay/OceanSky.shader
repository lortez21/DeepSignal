Shader "DeepSignal/Overcast Sky"
{
 Properties{_Top("Upper sky",Color)=(.035,.075,.105,1) _Horizon("Horizon",Color)=(.2,.30,.34,1)}
 SubShader
 {
  Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox"}
  Pass
  {
   Cull Off ZWrite Off
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_instancing
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   CBUFFER_START(UnityPerMaterial)
   half4 _Top,_Horizon;
   CBUFFER_END
   struct A{float4 positionOS:POSITION;UNITY_VERTEX_INPUT_INSTANCE_ID};struct V{float4 positionCS:SV_POSITION;float3 dir:TEXCOORD0;UNITY_VERTEX_OUTPUT_STEREO};
   V vert(A i){V o;UNITY_SETUP_INSTANCE_ID(i);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);o.positionCS=TransformObjectToHClip(i.positionOS.xyz);o.dir=i.positionOS.xyz;return o;}
   float hash(float2 p){return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453);}
   float noise(float2 p){float2 q=floor(p),f=frac(p);f=f*f*(3-2*f);return lerp(lerp(hash(q),hash(q+float2(1,0)),f.x),lerp(hash(q+float2(0,1)),hash(q+1),f.x),f.y);}
   half4 frag(V i):SV_Target{float3 d=normalize(i.dir);float y=saturate(d.y);half3 c=lerp(_Horizon.rgb,_Top.rgb,pow(y,.5));float2 p=d.xz/(.15+y)*2;float n=noise(p)*.55+noise(p*2.1)*.27+noise(p*4.2)*.13+noise(p*8.4)*.05;float cloud=smoothstep(.36,.68,n)*smoothstep(0,.06,y);c=lerp(c,half3(.24,.31,.34)*( .65+.35*n),cloud*.85);float glow=pow(saturate(dot(d,normalize(float3(-.6,.22,.7)))),40);c+=glow*half3(.24,.22,.17);return half4(c,1);}
   ENDHLSL
  }
 }
}
