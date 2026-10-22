using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using DeepSignal.Gameplay;
using DeepSignal.Prototype;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object=UnityEngine.Object;

namespace DeepSignal.Editor
{
    [InitializeOnLoad]
    public static class DiveGameplaySetup
    {
        public const string ScenePath="Assets/DeepSignal/Scenes/Dive_Stages05_06.unity";
        public const string Root="Assets/DeepSignal/Gameplay";
        private const string Request="Library/DeepSignal.Gameplay.request";
        static DiveGameplaySetup(){EditorApplication.update+=Poll;}
        private static void Poll()
        {
            if(!File.Exists(Request)||EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)return;
            string op;try{op=File.ReadAllText(Request).Trim();File.Delete(Request);}catch(IOException){return;}
            try
            {
                if(op=="build")Build();else if(op=="inspect")Inspect();else throw new Exception("Unknown gameplay operation "+op);
                File.WriteAllText("Logs/DeepSignal.Gameplay.json",JsonUtility.ToJson(new Status{success=true,operation=op,utc=DateTime.UtcNow.ToString("O")},true));
            }
            catch(Exception e){File.WriteAllText("Logs/DeepSignal.Gameplay.json",JsonUtility.ToJson(new Status{operation=op,detail=e.ToString(),utc=DateTime.UtcNow.ToString("O")},true));Debug.LogException(e);}
        }
        [MenuItem("Deep Signal/Gameplay/Build stages 05-06")]
        public static void Build()
        {
            for(int i=0;i<SceneManager.sceneCount;i++)if(SceneManager.GetSceneAt(i).isDirty)throw new Exception("Save scene edits before rebuilding.");
            foreach(string folder in new[]{"Prefabs","Controllers","Materials","Meshes"})Directory.CreateDirectory(Root+"/"+folder);
            AssetDatabase.Refresh();
            var scene=EditorSceneManager.OpenScene(UnderwaterStageSetup.ScenePath);
            EditorSceneManager.SaveScene(scene,ScenePath);
            var ship=GameObject.Find("DS07 - stationary art review").transform;ship.name="DS07 - route autopilot";
            var oldEnv=GameObject.Find("First underwater passage - stage 04");
            var particles=Object.Instantiate(oldEnv.GetComponentInChildren<ParticleSystem>().gameObject,ship).GetComponent<ParticleSystem>();
            particles.name="Local suspended silt";particles.transform.localPosition=new Vector3(0,1,18);
            Object.DestroyImmediate(oldEnv);
            Object.DestroyImmediate(GameObject.Find("Creature scale and Swim preview - no AI"));
            foreach(string name in new[]{"Review_Exterior","Review_Environment","Review_Creatures","Station amber beacon","Distant station blue light"})
            {var obj=GameObject.Find(name);if(obj)Object.DestroyImmediate(obj);}
            foreach(var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                if(l.name.StartsWith("Cabin")||l.name.StartsWith("DS07 searchlight"))l.transform.SetParent(ship,true);
            var preview=Object.FindFirstObjectByType<ArtStagePreview>();
            var controls=preview.controls;var view=preview.view;Object.DestroyImmediate(preview);
            var session=new GameObject("Dive - stages 05-06 preview").AddComponent<DiveSession>();
            session.ship=ship;session.view=view;session.playerCamera=view.GetComponent<Camera>();session.controls=controls;
            session.route=session.gameObject.AddComponent<DiveRoute>();session.silt=particles;
            session.leftPose=ship.GetComponentsInChildren<Transform>().First(t=>t.name.StartsWith("Left controller pose"));
            session.rightPose=ship.GetComponentsInChildren<Transform>().First(t=>t.name.StartsWith("Right controller pose"));
            session.runtimeCreatures=new GameObject("Runtime creatures").transform;
            Material cyan=Glow("Pulse cyan",new Color(.3f,2f,2.6f));
            Material amber=Glow("Attack amber",new Color(2.2f,.65f,.08f));
            session.leftGun=Weapon(GameObject.Find("Left external turret"),cyan);
            session.rightGun=Weapon(GameObject.Find("Right external turret"),cyan);
            session.rammerPrefab=Enemy("Rammer",EnemyKind.Rammer,amber);
            session.hunterPrefab=Enemy("Hunter",EnemyKind.Hunter,amber);
            session.sections=Environment();
            HUD(session);
            for(int i=0;i<3;i++)
            {
                float time=12+i*10;Quaternion rot=DiveRoute.Rotation(time);
                var target=Place("TrainingTarget",DiveRoute.Position(time)+rot*new Vector3(i==1?5:-5,1.2f,0),rot*Quaternion.Euler(0,180,0),Vector3.one*.55f,null);
                target.name="Practice beacon "+(i+1);target.AddComponent<TrainingBeacon>();
                var hit=target.AddComponent<BoxCollider>();hit.center=new Vector3(0,1,0);hit.size=new Vector3(2,2,.9f);
            }
            EditorSceneManager.SaveScene(scene,ScenePath);AssetDatabase.SaveAssets();
            EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(ScenePath,true)};
            Selection.activeGameObject=session.gameObject;
        }
        private static Material Glow(string name,Color color)
        {
            string path=Root+"/Materials/"+name.Replace(' ','_')+".mat";
            var m=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!m){m=new Material(Shader.Find("Universal Render Pipeline/Unlit"));AssetDatabase.CreateAsset(m,path);}
            m.SetColor("_BaseColor",color);EditorUtility.SetDirty(m);return m;
        }
        private static Transform Ball(string name,Transform parent,Material mat,float scale)
        {
            var go=GameObject.CreatePrimitive(PrimitiveType.Sphere);go.name=name;Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent,false);go.transform.localScale=Vector3.one*scale;
            var r=go.GetComponent<Renderer>();r.sharedMaterial=mat;r.shadowCastingMode=ShadowCastingMode.Off;return go.transform;
        }
        private static DiveTurret Weapon(GameObject obj,Material glow)
        {
            var gun=obj.AddComponent<DiveTurret>();var transforms=obj.GetComponentsInChildren<Transform>();
            gun.yawPivot=transforms.First(t=>t.name=="Yaw_PIVOT");gun.pitchPivot=transforms.First(t=>t.name=="Pitch_PIVOT");gun.recoil=transforms.First(t=>t.name=="Recoil_SLIDER");
            foreach(var a in obj.GetComponentsInChildren<Animation>()){a.playAutomatically=false;a.enabled=false;}
            gun.muzzle=new GameObject("Muzzle").transform;
            gun.muzzle.SetPositionAndRotation(obj.transform.TransformPoint(new Vector3(0,.30f,2.225f)),obj.transform.rotation);
            gun.muzzle.SetParent(gun.recoil,true);
            gun.flash=Ball("Temporary muzzle flash",gun.muzzle,glow,.12f);
            gun.reticle=Ball("Aim dot",obj.transform,glow,.06f);
            gun.impact=Ball("Temporary impact",obj.transform,glow,.16f);
            gun.tracer=new GameObject("Pulse trail").AddComponent<LineRenderer>();gun.tracer.transform.SetParent(obj.transform,false);
            gun.tracer.sharedMaterial=glow;gun.tracer.positionCount=2;gun.tracer.startWidth=.035f;gun.tracer.endWidth=.014f;
            gun.tracer.shadowCastingMode=ShadowCastingMode.Off;gun.tracer.useWorldSpace=true;gun.StopEffects();
            return gun;
        }
        private static DiveEnemy Enemy(string name,EnemyKind kind,Material amber)
        {
            var obj=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(ArtImportSetup.Root+"/Prefabs/"+name+".prefab"));
            obj.name=name+"_Combat";obj.transform.localScale=Vector3.one*.8f;
            var enemy=obj.AddComponent<DiveEnemy>();enemy.kind=kind;enemy.animator=obj.GetComponentInChildren<Animator>();
            var clips=AssetDatabase.LoadAllAssetsAtPath(ArtImportSetup.Root+"/Models/"+name+".fbx").OfType<AnimationClip>().Where(c=>!c.name.StartsWith("__preview__")).ToArray();
            string cp=Root+"/Controllers/"+name+"_Combat.controller";
            var controller=AssetDatabase.LoadAssetAtPath<AnimatorController>(cp)??AnimatorController.CreateAnimatorControllerAtPath(cp);
            var machine=controller.layers[0].stateMachine;
            foreach(var state in machine.states)machine.RemoveState(state.state);
            foreach(string clip in new[]{"Swim","Telegraph","Attack","Hit","Defeat"})
            {
                var state=machine.AddState(clip);state.motion=clips.First(c=>c.name==clip);
                if(clip=="Swim")machine.defaultState=state;
            }
            enemy.animator.runtimeAnimatorController=controller;enemy.animator.applyRootMotion=false;enemy.animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
            var capsule=obj.AddComponent<CapsuleCollider>();capsule.direction=2;
            capsule.center=new Vector3(0,.05f,-.35f);capsule.radius=kind==EnemyKind.Rammer?.78f:.45f;capsule.height=kind==EnemyKind.Rammer?3.3f:4.0f;
            enemy.hitShape=capsule;
            var ring=new GameObject("Attack warning - temporary").AddComponent<LineRenderer>();ring.transform.SetParent(obj.transform,false);ring.transform.localPosition=new Vector3(0,.3f,1.5f);
            ring.useWorldSpace=false;ring.loop=true;ring.positionCount=40;ring.sharedMaterial=amber;ring.startWidth=ring.endWidth=.03f;
            for(int i=0;i<40;i++){float a=i*Mathf.PI*2/40;ring.SetPosition(i,new Vector3(Mathf.Cos(a)*1.15f,Mathf.Sin(a)*1.15f,0));}
            ring.enabled=false;enemy.warning=ring;
            var saved=PrefabUtility.SaveAsPrefabAsset(obj,Root+"/Prefabs/"+name+"_Combat.prefab");Object.DestroyImmediate(obj);
            EditorUtility.SetDirty(controller);return saved.GetComponent<DiveEnemy>();
        }
        private static GameObject Place(string asset,Vector3 p,Quaternion r,Vector3 scale,Transform parent)
        {
            var obj=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(ArtImportSetup.Root+"/Prefabs/"+asset+".prefab"));
            obj.transform.SetParent(parent,false);obj.transform.SetPositionAndRotation(p,r);obj.transform.localScale=scale;return obj;
        }
        private static DiveSession.RouteSection[] Environment()
        {
            var sections=new List<DiveSession.RouteSection>();UnityEngine.Random.InitState(5607);
            for(int section=0;section<12;section++)
            {
                float from=section*40,to=(section+1)*40;
                var root=new GameObject("Route section "+(section+1).ToString("00")+" - "+from+"s to "+to+"s").transform;
                sections.Add(new DiveSession.RouteSection{root=root.gameObject,from=from,to=to});Floor(root,section,from,to);
                for(int row=0;row<10;row++)
                {
                    float time=from+row*4;var p=DiveRoute.Position(time);var q=DiveRoute.Rotation(time);
                    foreach(int side in new[]{-1,1})
                    {
                        var rock=Place("Rock"+((row+section)%6+1).ToString("00"),p+q*new Vector3(side*15,-3.6f,0),q*Quaternion.Euler(0,UnityEngine.Random.Range(0,360),UnityEngine.Random.Range(-10,10)),
                            new Vector3(UnityEngine.Random.Range(2.4f,4),UnityEngine.Random.Range(4,7),UnityEngine.Random.Range(3,5)),root);
                        var b=rock.GetComponentInChildren<Renderer>().bounds;
                        Vector3 right=q*Vector3.right;
                        float half=Mathf.Abs(right.x)*b.extents.x+Mathf.Abs(right.y)*b.extents.y+Mathf.Abs(right.z)*b.extents.z;
                        float inner=side*Vector3.Dot(b.center-p,right)-half;
                        if(inner<8)rock.transform.position+=right*side*(8-inner);
                    }
                    if(row%3==0)Place("SeabedDecor",p+q*new Vector3(row%2==0?-6:6,-4.4f,0),q,Vector3.one,root);
                }
                if(section>=3 && section<=8)
                {
                    float t=from+12;var p=DiveRoute.Position(t);var q=DiveRoute.Rotation(t);
                    Place("StationSupport",p+q*new Vector3(-7,-4,0),q*Quaternion.Euler(0,0,-6),Vector3.one*1.7f,root);
                    Place("StationTruss",p+q*new Vector3(-7,1,3),q, new Vector3(1,1,3),root);
                    Place("StationPipe",p+q*new Vector3(7,-2,7),q*Quaternion.Euler(0,0,8),new Vector3(1.4f,1.4f,4),root);
                    Beacon(root,p+q*new Vector3(-6,0,0),new Color(1,.4f,.12f));
                }
                if(section==1||section==7||section==10)
                {
                    float t=from+20;var p=DiveRoute.Position(t);var q=DiveRoute.Rotation(t);
                    Place("StationWreck",p+q*new Vector3(5,-4,0),q*Quaternion.Euler(0,25,0),Vector3.one*2,root);
                    Place("StationBulkhead",p+q*new Vector3(-7,-4,8),q*Quaternion.Euler(0,20,8),Vector3.one*1.7f,root);
                }
                if(section==0||section==4||section==7)
                {
                    float t=from+25;var p=DiveRoute.Position(t);var q=DiveRoute.Rotation(t);
                    Place("StationArch",p+q*new Vector3(0,-4,0),q,Vector3.one*1.8f,root);
                    Beacon(root,p+q*new Vector3(0,3,1),new Color(.1f,.6f,.8f));
                }
                if(section==5)
                {
                    // Slanted supports make the correction through the current leg visible.
                    float t=from+15;var p=DiveRoute.Position(t);var q=DiveRoute.Rotation(t);
                    Place("StationSupport",p+q*new Vector3(8,-4,0),q*Quaternion.Euler(0,0,24),Vector3.one*2,root);
                }
                if(section==11)
                {
                    var q=DiveRoute.Rotation(480);var p=DiveRoute.Position(480);
                    Place("SafeDock",p+q*new Vector3(0,-3.8f,-4),q,Vector3.one*2,root);
                    Beacon(root,p+q*new Vector3(0,3,2),new Color(.3f,.8f,.65f));
                }
            }
            return sections.ToArray();
        }
        private static void Floor(Transform root,int section,float from,float to)
        {
            const int rows=20,cols=20;var vertices=new Vector3[(rows+1)*(cols+1)];var uv=new Vector2[vertices.Length];var tri=new List<int>();
            for(int z=0;z<=rows;z++)for(int x=0;x<=cols;x++)
            {
                int i=z*(cols+1)+x;float t=Mathf.Lerp(from,to,z/(float)rows),side=(x-cols*.5f)*3;
                var p=DiveRoute.Position(t);var q=DiveRoute.Rotation(t);
                vertices[i]=p+q*new Vector3(side,-4.8f+Mathf.PerlinNoise(side*.15f+20,t*.12f)*.6f,0);
                uv[i]=new Vector2(x,z);
                if(x<cols&&z<rows)tri.AddRange(new[]{i,i+cols+1,i+1,i+1,i+cols+1,i+cols+2});
            }
            string path=Root+"/Meshes/RouteFloor"+section.ToString("00")+".asset";
            var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);if(!mesh){mesh=new Mesh();AssetDatabase.CreateAsset(mesh,path);}
            mesh.Clear();mesh.vertices=vertices;mesh.uv=uv;mesh.triangles=tri.ToArray();mesh.RecalculateNormals();mesh.RecalculateBounds();EditorUtility.SetDirty(mesh);
            var go=new GameObject("Seabed");go.transform.SetParent(root,false);go.AddComponent<MeshFilter>().sharedMesh=mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>(ArtImportSetup.Root+"/SceneMaterials/Seabed.mat");go.AddComponent<MeshCollider>().sharedMesh=mesh;
        }
        private static void Beacon(Transform root,Vector3 pos,Color color)
        {
            var light=new GameObject("Station beacon").AddComponent<Light>();light.transform.SetParent(root,false);light.transform.position=pos;
            light.type=LightType.Point;light.color=color;light.intensity=4;light.range=12;light.shadows=LightShadows.None;
        }
        private static Text Label(Transform parent,string name,Vector2 min,Vector2 max,int fontSize)
        {
            var go=new GameObject(name,typeof(RectTransform));go.transform.SetParent(parent,false);
            var rect=go.GetComponent<RectTransform>();rect.anchorMin=min;rect.anchorMax=max;rect.offsetMin=rect.offsetMax=Vector2.zero;
            var text=go.AddComponent<Text>();text.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");text.fontSize=fontSize;text.alignment=TextAnchor.MiddleCenter;text.color=new Color(.65f,.9f,.92f);return text;
        }
        private static void HUD(DiveSession session)
        {
            var go=new GameObject("Temporary combat readout - final UI awaits approval",typeof(RectTransform),typeof(Canvas));
            go.transform.SetParent(session.ship,false);go.transform.localPosition=new Vector3(0,1.10f,.9f);go.transform.localEulerAngles=new Vector3(12,0,0);go.transform.localScale=Vector3.one*.0017f;
            var canvas=go.GetComponent<Canvas>();canvas.renderMode=RenderMode.WorldSpace;canvas.worldCamera=session.playerCamera;
            go.GetComponent<RectTransform>().sizeDelta=new Vector2(1050,210);
            go.AddComponent<Image>().color=new Color(.008f,.025f,.035f,.94f);
            session.readout=Label(go.transform,"Combat readout",new Vector2(.02f,.35f),new Vector2(.98f,.95f),32);
            session.instructions=Label(go.transform,"Preview instructions",new Vector2(.02f,.04f),new Vector2(.98f,.28f),20);
            var bar=new GameObject("Hull bar",typeof(RectTransform));bar.transform.SetParent(go.transform,false);
            var rt=bar.GetComponent<RectTransform>();rt.anchorMin=new Vector2(.03f,.30f);rt.anchorMax=new Vector2(.97f,.34f);rt.offsetMin=rt.offsetMax=Vector2.zero;
            session.hullBar=bar.AddComponent<Image>();session.hullBar.type=Image.Type.Filled;session.hullBar.fillMethod=Image.FillMethod.Horizontal;
            session.readout.text="КОРПУС 100    ОЧКИ 0000    0:00 / 8:00\nОТПРАВЛЕНИЕ";
        }
        private static void Inspect()
        {
            var session=Object.FindFirstObjectByType<DiveSession>();if(!session)throw new Exception("No gameplay scene.");
            var lines=new List<string>();
            foreach(var gun in new[]{session.leftGun,session.rightGun})
                foreach(var t in new[]{gun.transform,gun.yawPivot,gun.pitchPivot,gun.recoil,gun.muzzle})lines.Add(t.name+" pos="+t.position+" rot="+t.eulerAngles+" forward="+t.forward+" scale="+t.lossyScale);
            File.WriteAllLines("Logs/DeepSignal.GameplayTransforms.txt",lines);
        }
        [Serializable] private class Status {public bool success;public string operation,detail,utc;}
    }
}
