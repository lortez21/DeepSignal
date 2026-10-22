using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using DeepSignal.Gameplay;
using DeepSignal.Motion;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEditor;
using UnityEditor.SceneManagement;
using Object=UnityEngine.Object;

namespace DeepSignal.Editor
{
    [InitializeOnLoad]
    public static class DiveAtmosphereSetup
    {
        public const string ScenePath="Assets/DeepSignal/Scenes/Dive_Stages08_09.unity",OceanPath="Assets/DeepSignal/Scenes/Ocean_Stage09.unity";
        public const string Folder="Assets/DeepSignal/Atmosphere";
        const string Request="Library/DeepSignal.Atmosphere.request";
        static DiveAtmosphereSetup(){EditorApplication.update+=Poll;}
        static void Poll()
        {
            if(!File.Exists(Request)||EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling||EditorApplication.isUpdating)return;
            string op=File.ReadAllText(Request).Trim();File.Delete(Request);
            try{if(op=="build")Build();else if(op=="ocean")BuildOcean();else if(op=="polish")Polish();else if(op=="open")EditorSceneManager.OpenScene(ScenePath);else if(op=="preview")MotionPreviewWindow.Open();else throw new Exception("Unknown operation");Report(true,op);}
            catch(Exception e){Report(false,e.ToString());Debug.LogException(e);}
        }
        static void Report(bool success,string detail){File.WriteAllText("Logs/DeepSignal.Atmosphere.json",JsonUtility.ToJson(new Result{success=success,detail=detail,utc=DateTime.UtcNow.ToString("O")},true));}
        [Serializable]class Result{public bool success;public string detail,utc;}
        static Material Mat(string name,string shader,Color color)
        {string path=Folder+"/"+name+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);if(m)return m;var sh=Shader.Find(shader);if(!sh)throw new Exception("Missing shader: "+shader);m=new Material(sh){name=name};if(m.HasProperty("_Color"))m.SetColor("_Color",color);AssetDatabase.CreateAsset(m,path);return m;}
        public static void Build()
        {
            if(File.Exists(ScenePath))throw new Exception("Stage 8–9 scene already exists; do not overwrite manual edits.");
            Directory.CreateDirectory(Folder);AssetDatabase.Refresh();EditorSceneManager.OpenScene(DiveInterfaceSetup.ScenePath);
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();EditorSceneManager.SaveScene(scene,ScenePath);
            var s=Object.FindFirstObjectByType<DiveSession>();var motion=new GameObject("Motion preview - memory only").AddComponent<DiveMotionPreview>();motion.session=s;
            var fx=new GameObject("Underwater atmosphere").AddComponent<DiveWaterAtmosphere>();fx.session=s;
            var soft=Mat("Soft silt","DeepSignal/Water Particles",new Color(.65f,.9f,.95f,1));
            var bubble=Mat("Bubble rings","DeepSignal/Water Particles",new Color(.65f,.95f,1,1));bubble.SetFloat("_Ring",1);
            var glow=Mat("Pulse glow","Universal Render Pipeline/Particles/Unlit",Color.cyan);glow.SetColor("_BaseColor",new Color(.3f,1.5f,1.8f,1));glow.SetFloat("_Surface",1);glow.SetFloat("_Blend",0);glow.SetFloat("_SrcBlend",5);glow.SetFloat("_DstBlend",10);glow.SetFloat("_ZWrite",0);glow.renderQueue=3000;glow.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            s.silt.GetComponent<ParticleSystemRenderer>().sharedMaterial=soft;
            var sm=s.silt.main;sm.maxParticles=600;sm.startSize=new ParticleSystem.MinMaxCurve(.012f,.045f);sm.startColor=new Color(.45f,.72f,.76f,.6f);
            var se=s.silt.emission;se.rateOverTime=18;
            var vents=new List<ParticleSystem>();
            for(int side=-1;side<=1;side+=2)
            {var p=Particles("Hull vent bubbles "+side,s.ship,bubble,7,.045f,.10f,2.7f,.2f,110);p.transform.localPosition=new Vector3(side*3,0,5);var vel=p.velocityOverLifetime;vel.enabled=true;vel.space=ParticleSystemSimulationSpace.World;vel.y=.3f;vents.Add(p);}
            fx.bubbles=vents.ToArray();
            foreach(var gun in new[]{s.leftGun,s.rightGun})
            {
                var w=gun.gameObject.AddComponent<DiveWeaponEffects>();w.glow=glow;
                w.muzzleBubbles=Particles("Muzzle pressure bubbles",gun.transform,bubble,0,.025f,.07f,.7f,.8f,64);
                w.impactParticles=Particles("Contact scatter",gun.transform,soft,0,.045f,.16f,.5f,1.3f,96);
                gun.waterEffects=w;
            }
            var beam=Mat("Searchlight scattering","DeepSignal/Water Beam",new Color(.16f,.65f,.72f,.055f));
            var cone=Cone();AssetDatabase.CreateAsset(cone,Folder+"/SearchlightCone.asset");
            foreach(var light in s.ship.GetComponentsInChildren<Light>().Where(l=>l.type==LightType.Spot))
            {light.intensity=8;light.color=new Color(.65f,.9f,1);var g=new GameObject("Visible searchlight beam");g.transform.SetParent(light.transform,false);g.AddComponent<MeshFilter>().sharedMesh=cone;var r=g.AddComponent<MeshRenderer>();r.sharedMaterial=beam;r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;}
            var caustic=Mat("Subtle seabed caustics","DeepSignal/Subtle Caustics",new Color(.12f,.32f,.30f,.16f));var floors=new List<Renderer>();
            foreach(var floor in Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include,FindObjectsSortMode.None).Where(f=>f.name=="Seabed").ToArray())
            {var g=new GameObject("Caustic light overlay");g.transform.SetParent(floor.transform,false);g.transform.localPosition=Vector3.up*.008f;g.AddComponent<MeshFilter>().sharedMesh=floor.sharedMesh;var r=g.AddComponent<MeshRenderer>();r.sharedMaterial=caustic;r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;floors.Add(r);}
            fx.caustics=floors.ToArray();
            var uiMat=AssetDatabase.LoadAssetAtPath<Material>("Assets/DeepSignal/Gameplay/UI/ReadableUI.mat");
            fx.leftWarning=Rail("Left impact rail",s.ui.hud.transform,-565,uiMat);fx.rightWarning=Rail("Right impact rail",s.ui.hud.transform,565,uiMat);
            var label=new GameObject("Hull impact warning",typeof(RectTransform),typeof(CanvasRenderer),typeof(Text));label.transform.SetParent(s.ui.hud.transform,false);
            var txt=label.GetComponent<Text>();txt.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");txt.fontSize=23;txt.alignment=TextAnchor.MiddleCenter;txt.color=new Color(1,.57f,.25f);txt.material=uiMat;txt.raycastTarget=false;
            txt.rectTransform.anchoredPosition=new Vector2(0,111);txt.rectTransform.sizeDelta=new Vector2(650,34);fx.warning=txt;
            var lamp=new GameObject("Cabin damage lamp");lamp.transform.SetParent(s.ship,false);lamp.transform.localPosition=new Vector3(0,1.3f,.8f);fx.warningLight=lamp.AddComponent<Light>();fx.warningLight.type=LightType.Point;fx.warningLight.color=new Color(1,.32f,.08f);fx.warningLight.range=3;fx.warningLight.intensity=0;
            var enemies=new[]{s.rammerPrefab,s.hunterPrefab};for(int i=0;i<enemies.Length;i++)
            {var g=(GameObject)PrefabUtility.InstantiatePrefab(enemies[i].gameObject);g.GetComponent<DiveEnemy>().smoothRetreat=true;var saved=PrefabUtility.SaveAsPrefabAsset(g,Folder+"/"+g.name+"_Water.prefab");enemies[i]=saved.GetComponent<DiveEnemy>();Object.DestroyImmediate(g);}
            s.rammerPrefab=enemies[0];s.hunterPrefab=enemies[1];
            RenderSettings.fogColor=new Color(.055f,.17f,.205f);RenderSettings.fogDensity=.027f;
            var volume=Object.FindFirstObjectByType<Volume>();var profile=Object.Instantiate(volume.sharedProfile);AssetDatabase.CreateAsset(profile,Folder+"/UnderwaterVolume.asset");
            // Persist independent subassets, so the previous stage's profile stays untouched.
            profile.components.Clear();foreach(var source in volume.sharedProfile.components){var c=Object.Instantiate(source);profile.components.Add(c);AssetDatabase.AddObjectToAsset(c,profile);}
            volume.sharedProfile=profile;if(profile.TryGet<ColorAdjustments>(out var color))color.postExposure.value=.6f;if(profile.TryGet<Bloom>(out var bloom)){bloom.intensity.value=.28f;bloom.threshold.value=1.15f;}
            EditorUtility.SetDirty(profile);EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
            EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(ScenePath,true)};
        }
        static Image Rail(string name,Transform parent,float x,Material material)
        {var g=new GameObject(name,typeof(RectTransform),typeof(CanvasRenderer),typeof(Image));g.transform.SetParent(parent,false);var i=g.GetComponent<Image>();i.material=material;i.raycastTarget=false;i.color=Color.clear;i.rectTransform.sizeDelta=new Vector2(7,160);i.rectTransform.anchoredPosition=new Vector2(x,0);return i;}
        static ParticleSystem Particles(string name,Transform parent,Material material,float rate,float sizeMin,float sizeMax,float life,float speed,int limit)
        {
            var g=new GameObject(name);g.transform.SetParent(parent,false);var p=g.AddComponent<ParticleSystem>();p.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var m=p.main;m.playOnAwake=false;m.loop=true;m.duration=3;m.startLifetime=life;m.startSpeed=speed;m.startSize=new ParticleSystem.MinMaxCurve(sizeMin,sizeMax);m.startColor=new Color(.6f,.9f,1,.7f);m.maxParticles=limit;m.simulationSpace=ParticleSystemSimulationSpace.World;
            var emission=p.emission;emission.rateOverTime=rate;var shape=p.shape;shape.shapeType=ParticleSystemShapeType.Sphere;shape.radius=.15f;
            var col=p.colorOverLifetime;col.enabled=true;var gradient=new Gradient();gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(1,.12f),new GradientAlphaKey(0,1)});col.color=gradient;
            var renderer=p.GetComponent<ParticleSystemRenderer>();renderer.sharedMaterial=material;renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;return p;
        }
        static Mesh Cone()
        {
            const int sides=48,rings=12;var v=new Vector3[(rings+1)*(sides+1)];var uv=new Vector2[v.Length];var tris=new List<int>();
            for(int j=0;j<=rings;j++)for(int i=0;i<=sides;i++){int k=j*(sides+1)+i;float f=j/(float)rings,a=i/(float)sides*Mathf.PI*2;v[k]=new Vector3(Mathf.Cos(a)*f*8,Mathf.Sin(a)*f*8,f*27);uv[k]=new Vector2(i/(float)sides,f);if(j<rings&&i<sides){tris.AddRange(new[]{k,k+sides+1,k+1,k+1,k+sides+1,k+sides+2});}}
            var mesh=new Mesh{name="Open water light cone"};mesh.vertices=v;mesh.uv=uv;mesh.triangles=tris.ToArray();mesh.RecalculateBounds();mesh.RecalculateNormals();return mesh;
        }
        public static void BuildOcean()
        {
            if(File.Exists(OceanPath))throw new Exception("Ocean preview exists; preserve edits.");Directory.CreateDirectory(Folder);
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            RenderSettings.fog=true;RenderSettings.fogMode=FogMode.ExponentialSquared;RenderSettings.fogDensity=.007f;RenderSettings.fogColor=new Color(.19f,.29f,.33f);RenderSettings.ambientMode=AmbientMode.Trilight;RenderSettings.ambientSkyColor=new Color(.45f,.55f,.6f);RenderSettings.ambientEquatorColor=new Color(.21f,.30f,.33f);RenderSettings.ambientGroundColor=new Color(.05f,.12f,.15f);
            var sun=new GameObject("Distant overcast sun").AddComponent<Light>();sun.type=LightType.Directional;sun.transform.rotation=Quaternion.Euler(18,-36,0);sun.color=new Color(.77f,.87f,1);sun.intensity=2;sun.shadows=LightShadows.Soft;
            var water=new GameObject("Animated ocean surface");var mesh=Grid();AssetDatabase.CreateAsset(mesh,Folder+"/OceanGrid.asset");water.AddComponent<MeshFilter>().sharedMesh=mesh;var r=water.AddComponent<MeshRenderer>();r.sharedMaterial=Mat("Ocean surface","DeepSignal/Ocean Surface",Color.white);r.shadowCastingMode=ShadowCastingMode.Off;
            var vessel=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/DeepSignal/Art/Prefabs/Vessel.prefab"));vessel.name="Surface vessel preview";vessel.transform.position=new Vector3(0,-.75f,0);
            for(int side=-1;side<=1;side+=2){var gun=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/DeepSignal/Art/Prefabs/Turret.prefab"));gun.transform.SetParent(vessel.transform,false);gun.transform.localPosition=new Vector3(side*2,1.04f,-.3f);}
            var c=new GameObject("Surface preview camera").AddComponent<Camera>();c.tag="MainCamera";c.transform.position=new Vector3(12,4,14);c.transform.LookAt(new Vector3(0,.5f,0));c.fieldOfView=48;c.nearClipPlane=.1f;c.farClipPlane=500;c.clearFlags=CameraClearFlags.SolidColor;c.backgroundColor=RenderSettings.fogColor;c.allowHDR=true;
            c.GetUniversalAdditionalCameraData().renderPostProcessing=true;
            var volume=new GameObject("Surface grading").AddComponent<Volume>();volume.isGlobal=true;var profile=ScriptableObject.CreateInstance<VolumeProfile>();AssetDatabase.CreateAsset(profile,Folder+"/OceanVolume.asset");var tone=profile.Add<Tonemapping>(true);tone.mode.value=TonemappingMode.ACES;AssetDatabase.AddObjectToAsset(tone,profile);var adj=profile.Add<ColorAdjustments>(true);adj.postExposure.value=.5f;AssetDatabase.AddObjectToAsset(adj,profile);volume.sharedProfile=profile;
            var preview=new GameObject("Surface ambience - no platform output").AddComponent<OceanPreview>();preview.water=r;preview.vessel=vessel.transform;
            EditorSceneManager.SaveScene(scene,OceanPath);AssetDatabase.SaveAssets();
        }
        static Mesh Grid()
        {
            const int n=192;var v=new Vector3[(n+1)*(n+1)];var tris=new int[n*n*6];int k=0;
            for(int z=0;z<=n;z++)for(int x=0;x<=n;x++){int i=z*(n+1)+x;v[i]=new Vector3((x-n/2f)*1.1f,0,(z-n/2f)*1.1f);if(x<n&&z<n){tris[k++]=i;tris[k++]=i+n+1;tris[k++]=i+1;tris[k++]=i+1;tris[k++]=i+n+1;tris[k++]=i+n+2;}}
            var m=new Mesh{name="Ocean displacement grid"};m.vertices=v;m.triangles=tris;m.RecalculateNormals();m.RecalculateBounds();m.bounds=new Bounds(Vector3.zero,new Vector3(215,3,215));return m;
        }
        static void Polish()
        {
            EditorSceneManager.OpenScene(ScenePath);
            foreach(var l in Object.FindFirstObjectByType<DiveSession>().ship.GetComponentsInChildren<Light>().Where(l=>l.type==LightType.Spot))l.intensity=22;
            var beam=AssetDatabase.LoadAssetAtPath<Material>(Folder+"/Searchlight scattering.mat");beam.SetColor("_Color",new Color(.18f,.65f,.72f,.11f));EditorUtility.SetDirty(beam);
            EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
            EditorSceneManager.OpenScene(OceanPath);RenderSettings.skybox=Mat("Ocean overcast sky","DeepSignal/Overcast Sky",Color.white);
            var camera=Camera.main;camera.clearFlags=CameraClearFlags.Skybox;camera.transform.position=new Vector3(12,3.2f,-13);camera.transform.LookAt(new Vector3(0,.3f,0));
            Object.FindFirstObjectByType<OceanPreview>().vessel.rotation=Quaternion.Euler(0,180,0);
            EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene());AssetDatabase.SaveAssets();
        }
    }
}
