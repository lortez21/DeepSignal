Shader "DeepSignal/Menu Ocean"
{
 Properties { _OceanTime("Ocean time",Float)=0 _Deep("Deep water",Color)=(.008,.045,.055,1) }
 SubShader
 {
  Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
  Pass
  {
   Name "Forward" Tags {"LightMode"="UniversalForward"}
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_instancing
   #pragma multi_compile_fog
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
   CBUFFER_START(UnityPerMaterial)
   float4 _Deep;float _OceanTime;
   CBUFFER_END
   struct A {float4 positionOS:POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID};
   struct V {float4 positionCS:SV_POSITION;float3 world:TEXCOORD0;float3 normal:TEXCOORD1;float fog:TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO};
   float hash(float2 p){return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453);}
   float noise(float2 p){float2 i=floor(p),f=frac(p);f=f*f*(3-2*f);return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y);}
   void wave(float2 p,float2 direction,float length,float amplitude,float speed,float phase,inout float3 pos,inout float2 grad)
   {
    float2 d=normalize(direction);float k=6.2831853/length;float a=dot(p,d)*k-_OceanTime*speed+phase;
    pos.y+=amplitude*sin(a);pos.xz+=d*amplitude*.45*cos(a);grad+=d*k*amplitude*cos(a);
   }
   V vert(A v)
   {
    V o;UNITY_SETUP_INSTANCE_ID(v);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    float3 p=TransformObjectToWorld(v.positionOS.xyz);float2 q=p.xz;float2 g=0;
    wave(q,float2(.9,.35),19,.20,1.05,.3,p,g);wave(q,float2(-.32,1),11,.105,1.36,1.7,p,g);
    wave(q,float2(.7,-.7),6.2,.048,1.84,2.9,p,g);wave(q,float2(.1,.9),3.8,.02,2.1,.2,p,g);
    o.world=p;o.normal=normalize(float3(-g.x,1,-g.y));o.positionCS=TransformWorldToHClip(p);o.fog=ComputeFogFactor(o.positionCS.z);return o;
   }
   half4 frag(V i):SV_Target
   {
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    float2 p=i.world.xz;float t=_OceanTime;float2 q=p*1.6+float2(t*.11,-t*.14);
    float2 ripple=float2(noise(q+float2(.09,0))-noise(q-float2(.09,0)),noise(q+float2(0,.09))-noise(q-float2(0,.09)));
    float2 q2=p*4.7-float2(t*.17,t*.08);ripple+=.38*float2(noise(q2+.08)-noise(q2-.08),noise(q2+float2(-.08,.08))-noise(q2+float2(.08,-.08)));
    float distance=length(GetCameraPositionWS()-i.world);float3 n=normalize(i.normal+float3(-ripple.x*.45,0,-ripple.y*.45)*saturate(1-distance/180));
    float3 v=normalize(GetWorldSpaceViewDir(i.world));float3 reflected=reflect(-v,n);float fresnel=.025+.975*pow(1-saturate(dot(n,v)),5);
    float cloud=noise(reflected.xz*3.3/(.3+abs(reflected.y)))+.42*noise(reflected.xz*8/(.5+abs(reflected.y)));
    float3 sky=lerp(float3(.28,.38,.42),float3(.085,.15,.2),saturate(reflected.y));sky*=lerp(.7,1.18,saturate(cloud));
    Light light=GetMainLight();float spec=pow(saturate(dot(n,normalize(v+light.direction))),140)*.8;
    float3 col=lerp(_Deep.rgb*1.8,sky,fresnel*.86+.08)+light.color*spec;
    col+=float3(.025,.13,.12)*saturate(i.world.y+.08)*saturate(1-fresnel)*.65;
    col=MixFog(col,i.fog);return half4(col,1);
   }
   ENDHLSL
  }
 }
}
