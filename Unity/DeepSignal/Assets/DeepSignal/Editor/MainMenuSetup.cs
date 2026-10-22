using System;
using System.IO;
using System.Collections.Generic;
using DeepSignal.Gameplay;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using Object=UnityEngine.Object;
namespace DeepSignal.Editor
{
 [InitializeOnLoad]
 public static class MainMenuSetup
 {
  public const string MenuPath="Assets/DeepSignal/Scenes/MainMenu.unity",DivePath="Assets/DeepSignal/Scenes/Dive.unity",Folder="Assets/DeepSignal/Menu";
  static Material ui;static Font font;static readonly Color White=new(.88f,.98f,1),Cyan=new(.35f,.94f,.93f),Muted=new(.45f,.67f,.72f);
  static MainMenuSetup(){EditorApplication.update+=Poll;}
  static void Poll()
  {
   const string request="Library/DeepSignal.Menu.request";
   if(!File.Exists(request)||EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)return;
   string op=File.ReadAllText(request).Trim();File.Delete(request);
   try{if(op=="build")Build();else if(op=="open")EditorSceneManager.OpenScene(MenuPath);else if(op=="polish")Polish();else throw new Exception("Unknown menu request: "+op);Report(true,op);}
   catch(Exception e){Report(false,e.ToString());Debug.LogException(e);}
  }
  static void Report(bool ok,string detail){File.WriteAllText("Logs/DeepSignal.Menu.json",JsonUtility.ToJson(new Result{success=ok,detail=detail,utc=DateTime.UtcNow.ToString("O")},true));}
  [Serializable]class Result{public bool success;public string detail,utc;}
  public static void Build()
  {
   if(File.Exists(MenuPath)||File.Exists(DivePath))throw new Exception("Menu scenes already exist: preserve manual edits.");
   Directory.CreateDirectory(Folder);Directory.CreateDirectory("Assets/DeepSignal/Resources");AssetDatabase.Refresh();
   ui=AssetDatabase.LoadAssetAtPath<Material>("Assets/DeepSignal/Gameplay/UI/ReadableUI.mat");font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
   var fade=new Material(ui){name="Menu fade"};AssetDatabase.CreateAsset(fade,"Assets/DeepSignal/Resources/MenuFade.mat");
   EditorSceneManager.OpenScene(DiveAtmosphereSetup.ScenePath);var dive=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
   var s=Object.FindFirstObjectByType<DiveSession>();var gateway=new GameObject("Scene transitions").AddComponent<DiveSceneGateway>();gateway.view=s.playerCamera;gateway.session=s;s.ui.sceneGateway=gateway;PrefabUtility.RecordPrefabInstancePropertyModifications(s.ui);
   EditorSceneManager.SaveScene(dive,DivePath);
   EditorSceneManager.OpenScene(DiveAtmosphereSetup.OceanPath);var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
   var preview=Object.FindFirstObjectByType<OceanPreview>();var oldCamera=Camera.main;Object.DestroyImmediate(oldCamera.gameObject);
   var water=preview.water;var mesh=Grid();AssetDatabase.CreateAsset(mesh,Folder+"/OceanGrid.asset");water.GetComponent<MeshFilter>().sharedMesh=mesh;
   var mat=new Material(Shader.Find("DeepSignal/Menu Ocean")){name="Open water - broad swell"};AssetDatabase.CreateAsset(mat,Folder+"/Ocean.mat");water.sharedMaterial=mat;
   preview.vessel.SetPositionAndRotation(new Vector3(4,-.75f,1),Quaternion.Euler(0,154,0));
   var controls=AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/DeepSignal/Settings/FoundationControls.inputactions");
   var root=new GameObject("Seated player - fixed base platform");root.transform.position=new Vector3(0,.8f,-13);
   var origin=root.AddComponent<XROrigin>();var offset=new GameObject("Camera Offset");offset.transform.SetParent(root.transform,false);offset.transform.localPosition=Vector3.up*1.25f;
   var cameraObject=new GameObject("Main Camera");cameraObject.transform.SetParent(offset.transform,false);cameraObject.tag="MainCamera";
   var camera=cameraObject.AddComponent<Camera>();camera.clearFlags=CameraClearFlags.Skybox;camera.nearClipPlane=.05f;camera.farClipPlane=700;camera.fieldOfView=65;camera.allowHDR=true;camera.GetUniversalAdditionalCameraData().renderPostProcessing=true;cameraObject.AddComponent<AudioListener>();Track(cameraObject,"Head");
   origin.Camera=camera;origin.Origin=root;origin.CameraFloorOffsetObject=offset;origin.RequestedTrackingOriginMode=XROrigin.TrackingOriginMode.Device;origin.CameraYOffset=1.25f;
   var right=new GameObject("Right aim pose");right.transform.SetParent(offset.transform,false);Track(right,"Right");var left=new GameObject("Left aim pose");left.transform.SetParent(offset.transform,false);Track(left,"Left");
   var gate=new GameObject("Scene transitions").AddComponent<DiveSceneGateway>();gate.view=camera;
   var pointer=root.AddComponent<MenuRayInput>();pointer.view=camera;pointer.rightPose=right.transform;pointer.controls=controls;gate.pointer=pointer;
   BuildPlatform();
   var canvasGo=new GameObject("Main menu - separate editable modules",typeof(RectTransform),typeof(Canvas));var canvas=canvasGo.GetComponent<Canvas>();canvas.renderMode=RenderMode.WorldSpace;canvas.sortingOrder=20;canvas.worldCamera=camera;
   canvas.transform.position=new Vector3(-.86f,2.02f,-10.85f);canvas.transform.localScale=Vector3.one*.00175f;canvas.transform.rotation=Quaternion.Euler(0,-18,0);((RectTransform)canvas.transform).sizeDelta=new Vector2(650,760);
   pointer.canvas=canvas;var menu=canvasGo.AddComponent<MainMenuPanel>();menu.pointer=pointer;menu.gateway=gate;
   var plate=Plate("Panel frame",canvas.transform,0,0,650,760);plate.corner=26;plate.border=2;
   Bar("Top signal",canvas.transform,-208,374,170,4,Cyan);Bar("Top rest",canvas.transform,85,374,330,2,new Color(.12f,.35f,.4f));
   Text("Station ID",canvas.transform,0,328,556,26,"ПРИЧАЛ 07    /    СИСТЕМА ГОТОВА",18,Muted);
   Text("Title",canvas.transform,0,257,556,80,"DEEP SIGNAL",53,White);
   Text("Russian title",canvas.transform,0,199,556,36,"ГЛУБИННЫЙ СИГНАЛ",24,Cyan);
   Bar("Divider",canvas.transform,0,156,556,1,new Color(.16f,.4f,.44f));
   menu.home=Rect("Main page",canvas.transform,0,0,650,760).gameObject;
   Text("Mission",menu.home.transform,0,111,556,39,"ДОБЕРИСЬ ДО БАЗЫ",26,White);
   Text("Mission detail",menu.home.transform,0,65,556,38,"8 минут на глубине. Две пушки. Один путь.",21,Muted);
   menu.start=Button("Start",menu.home.transform,0,-10,556,82,"НАЧАТЬ ЗАПЛЫВ",30);
   menu.options=Button("Settings",menu.home.transform,0,-107,556,72,"НАСТРОЙКИ",26);
   menu.exit=Button("Exit",menu.home.transform,0,-196,556,65,"ВЫХОД",24);
   Text("Pointer hint",menu.home.transform,0,-291,556,42,"Наведи правый контроллер\nи нажми курок",19,Muted,TextAnchor.MiddleCenter);
   menu.settings=Rect("Settings page",canvas.transform,0,0,650,760).gameObject;
   Text("Settings heading",menu.settings.transform,0,100,556,40,"ГРОМКОСТЬ",27,White);
   Text("Music label",menu.settings.transform,-131,26,294,32,"МУЗЫКА",23,Muted);menu.musicDown=Button("Music minus",menu.settings.transform,64,26,62,58,"−",27);menu.musicUp=Button("Music plus",menu.settings.transform,248,26,62,58,"+",27);menu.musicValue=Text("Music value",menu.settings.transform,157,26,114,40,"65%",27,White,TextAnchor.MiddleCenter);
   Text("Effects label",menu.settings.transform,-131,-56,294,32,"ЭФФЕКТЫ",23,Muted);menu.effectsDown=Button("Effects minus",menu.settings.transform,64,-56,62,58,"−",27);menu.effectsUp=Button("Effects plus",menu.settings.transform,248,-56,62,58,"+",27);menu.effectsValue=Text("Effects value",menu.settings.transform,157,-56,114,40,"80%",27,White,TextAnchor.MiddleCenter);
   menu.back=Button("Back",menu.settings.transform,0,-196,556,65,"НАЗАД",24);menu.settings.SetActive(false);
   Text("Footer",canvas.transform,0,-349,556,24,"DEEP SIGNAL    •    ЭКСПЕДИЦИЯ 01",16,Muted);
   var rayMat=Mat("Ray",new Color(.25f,.9f,.95f),true);var line=new GameObject("Selection ray").AddComponent<LineRenderer>();line.transform.SetParent(root.transform,false);line.positionCount=2;line.startWidth=.002f;line.endWidth=.003f;line.sharedMaterial=rayMat;line.enabled=false;pointer.line=line;
   var dot=GameObject.CreatePrimitive(PrimitiveType.Sphere);dot.name="Selection cursor";Object.DestroyImmediate(dot.GetComponent<Collider>());dot.transform.SetParent(root.transform,false);dot.transform.localScale=Vector3.one*.009f;dot.GetComponent<Renderer>().sharedMaterial=rayMat;dot.SetActive(false);pointer.dot=dot.transform;
   new GameObject("UI event routing",typeof(EventSystem));
   RenderSettings.fogDensity=.0035f;RenderSettings.fogColor=new Color(.19f,.29f,.33f);
   EditorSceneManager.SaveScene(scene,MenuPath);AssetDatabase.SaveAssets();
   EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(MenuPath,true),new EditorBuildSettingsScene(DivePath,true)};
  }
  static void Polish()
  {
   EditorSceneManager.OpenScene(DivePath);
   var session=Object.FindFirstObjectByType<DiveSession>();session.ui.sceneGateway=Object.FindFirstObjectByType<DiveSceneGateway>();
   PrefabUtility.RecordPrefabInstancePropertyModifications(session.ui);EditorUtility.SetDirty(session.ui);
   EditorSceneManager.MarkSceneDirty(SceneManagerActive());EditorSceneManager.SaveScene(SceneManagerActive());
   EditorSceneManager.OpenScene(MenuPath);
   var m=Object.FindFirstObjectByType<MainMenuPanel>();
   var hint=m.home.transform.Find("Pointer hint").GetComponent<Text>();hint.rectTransform.sizeDelta=new Vector2(556,64);
   var ocean=Object.FindFirstObjectByType<OceanPreview>();ocean.vessel.position=new Vector3(3.6f,-.63f,-.8f);
   EditorSceneManager.MarkSceneDirty(SceneManagerActive());EditorSceneManager.SaveScene(SceneManagerActive());
  }
  static UnityEngine.SceneManagement.Scene SceneManagerActive()=>UnityEngine.SceneManagement.SceneManager.GetActiveScene();
  static void Track(GameObject go,string name)
  {var d=go.AddComponent<TrackedPoseDriver>();d.positionInput=Reference(name+"Position");d.rotationInput=Reference(name+"Rotation");d.trackingStateInput=Reference(name+"State");d.updateType=TrackedPoseDriver.UpdateType.UpdateAndBeforeRender;}
  static InputActionProperty Reference(string name)=>new InputActionProperty(AssetDatabase.LoadAssetAtPath<InputActionReference>("Assets/DeepSignal/Settings/InputReferences/"+name+".asset"));
  static Material Mat(string name,Color color,bool glow=false)
  {var m=new Material(Shader.Find("Universal Render Pipeline/Lit")){name=name};m.SetColor("_BaseColor",color);m.SetFloat("_Metallic",.7f);m.SetFloat("_Smoothness",.4f);if(glow){m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",color*2);}AssetDatabase.CreateAsset(m,Folder+"/"+name+".mat");return m;}
  static void BuildPlatform()
  {
   var root=new GameObject("Stationary boarding platform").transform;var steel=Mat("Platform steel",new Color(.065f,.095f,.11f));var edge=Mat("Platform edges",new Color(.18f,.24f,.26f));var amber=Mat("Dock amber",new Color(.85f,.45f,.12f),true);
   Box("Platform deck",root,new Vector3(0,.58f,-13.1f),new Vector3(6,.44f,5),steel);
   for(int i=-5;i<=5;i++)Box("Deck seam",root,new Vector3(i*.5f,.805f,-13.1f),new Vector3(.014f,.005f,4.8f),edge);
   Box("Front bumper",root,new Vector3(0,.63f,-10.58f),new Vector3(6.1f,.3f,.16f),edge);
   foreach(float x in new[]{-2.7f,2.7f})
   {
    Box("Handrail",root,new Vector3(x,1.55f,-12.6f),new Vector3(.075f,.075f,4),edge);
    foreach(float z in new[]{-14.4f,-12.4f,-10.8f}){Box("Rail support",root,new Vector3(x,1.15f,z),new Vector3(.08f,.75f,.08f),steel);Box("Amber marker",root,new Vector3(x,1.57f,z),new Vector3(.13f,.04f,.28f),amber);}
   }
   foreach(float x in new[]{-2.8f,2.8f})Box("Submerged support",root,new Vector3(x,-1,-11),new Vector3(.45f,3.4f,.45f),steel);
   // A small base silhouette anchors the scene without adding another explorable level.
   Box("Distant breakwater",root,new Vector3(47,-.1f,38),new Vector3(3,2,50),steel);
   for(int i=0;i<4;i++){Box("Far mooring post",root,new Vector3(47,2.5f,18+i*13),new Vector3(.6f,4,.6f),edge);Box("Far marker",root,new Vector3(47,4.6f,18+i*13),new Vector3(.8f,.15f,.8f),amber);}
  }
  static void Box(string name,Transform parent,Vector3 position,Vector3 scale,Material m){var g=GameObject.CreatePrimitive(PrimitiveType.Cube);g.name=name;g.transform.SetParent(parent,false);g.transform.position=position;g.transform.localScale=scale;g.GetComponent<Renderer>().sharedMaterial=m;}
  static Mesh Grid()
  {
   const int n=224;var vertices=new Vector3[(n+1)*(n+1)];var triangles=new int[n*n*6];int k=0;
   float Coord(int a){float f=(a-n*.5f)/(n*.5f);return Mathf.Sign(f)*(Mathf.Abs(f)*42+Mathf.Pow(Mathf.Abs(f),4)*420);}
   for(int z=0;z<=n;z++)for(int x=0;x<=n;x++){int i=z*(n+1)+x;vertices[i]=new Vector3(Coord(x),0,Coord(z));if(x<n&&z<n){triangles[k++]=i;triangles[k++]=i+n+1;triangles[k++]=i+1;triangles[k++]=i+1;triangles[k++]=i+n+1;triangles[k++]=i+n+2;}}
   var mesh=new Mesh{name="Ocean grid - dense near pier"};mesh.vertices=vertices;mesh.triangles=triangles;mesh.RecalculateNormals();mesh.bounds=new Bounds(Vector3.zero,new Vector3(928,4,928));return mesh;
  }
  static RectTransform Rect(string name,Transform parent,float x,float y,float w,float h){var r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();r.SetParent(parent,false);r.sizeDelta=new Vector2(w,h);r.anchoredPosition=new Vector2(x,y);return r;}
  static DivePlate Plate(string name,Transform parent,float x,float y,float w,float h){var p=Rect(name,parent,x,y,w,h).gameObject.AddComponent<DivePlate>();p.material=ui;p.raycastTarget=false;return p;}
  static Text Text(string name,Transform parent,float x,float y,float w,float h,string value,int size,Color color,TextAnchor align=TextAnchor.MiddleLeft){var t=Rect(name,parent,x,y,w,h).gameObject.AddComponent<Text>();t.font=font;t.fontSize=size;t.color=color;t.text=value;t.alignment=align;t.raycastTarget=false;t.material=ui;return t;}
  static void Bar(string name,Transform parent,float x,float y,float w,float h,Color c){var i=Rect(name,parent,x,y,w,h).gameObject.AddComponent<Image>();i.material=ui;i.color=c;i.raycastTarget=false;}
  static Button Button(string name,Transform parent,float x,float y,float w,float h,string title,int size){var p=Plate(name,parent,x,y,w,h);p.border=2;p.raycastTarget=true;var b=p.gameObject.AddComponent<Button>();b.targetGraphic=p;b.navigation=new Navigation{mode=Navigation.Mode.None};var c=b.colors;c.highlightedColor=new Color(1.3f,1.7f,1.7f);c.pressedColor=new Color(.7f,1.3f,1.4f);c.selectedColor=Color.white;c.fadeDuration=.08f;b.colors=c;Text("Label",p.transform,0,0,w-14,h-8,title,size,White,TextAnchor.MiddleCenter);return b;}
 }
}
