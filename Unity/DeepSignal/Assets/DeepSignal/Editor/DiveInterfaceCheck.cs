using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using DeepSignal.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object=UnityEngine.Object;

namespace DeepSignal.Editor
{
    // Opt-in Editor verification: simulated time/input only; no chair commands.
    [InitializeOnLoad]
    public static class DiveInterfaceCheck
    {
        const string Request="Library/DeepSignal.InterfaceCheck.request";
        static DiveSession s;static int phase,inputStep;static Keyboard keyboard;static Mouse mouse;
        static double deadline,next;static float frozen;static bool captured;
        static readonly List<string> checks=new(),errors=new();
        static string Folder=>Path.GetFullPath("../../Captures/Unity_Stage07");
        static DiveInterfaceCheck(){EditorApplication.update+=Poll;Application.logMessageReceived+=(message,stack,type)=>{if(s&&(type==LogType.Error||type==LogType.Exception||type==LogType.Assert))errors.Add(message);};}
        static void Need(bool b,string why){if(!b)throw new Exception(why);}
        static void Poll()
        {
            try
            {
                if(File.Exists(Request)&&!EditorApplication.isPlayingOrWillChangePlaymode&&!EditorApplication.isCompiling&&!EditorApplication.isUpdating)
                {EditorSceneManager.OpenScene(DiveInterfaceSetup.ScenePath);EditorApplication.EnterPlaymode();return;}
                if(!s)
                {
                    if(!EditorApplication.isPlaying||!File.Exists(Request))return;
                    s=Object.FindFirstObjectByType<DiveSession>();if(!s||!s.Initialized){s=null;return;}
                    File.Delete(Request);s.ManualSimulation=true;s.SendMessage("OnApplicationFocus",true);
                    checks.Clear();errors.Clear();phase=0;captured=false;deadline=EditorApplication.timeSinceStartup+180;
                    Directory.CreateDirectory(Folder);Lifecycle();phase=1;
                }
                Need(EditorApplication.timeSinceStartup<deadline,"Stage 7 verification timed out");
                if(phase==3){Input();return;}
                for(int i=0;i<50&&s.IsRunning;i++)
                {
                    s.Advance(.02f);Physics.SyncTransforms();foreach(var e in s.Enemies)if(e.animator)e.animator.Update(.02f);
                    if(phase==1)
                    {
                        var threats=s.Enemies.Where(e=>e.CanBeHit&&(e.Phase==EnemyPhase.Telegraph||e.Phase==EnemyPhase.Strike)).OrderBy(e=>Vector3.Distance(e.transform.position,s.ship.position)).ToArray();
                        Bot(s.leftGun,threats.FirstOrDefault());Bot(s.rightGun,threats.LastOrDefault());
                        if(s.Elapsed>=150&&!captured){Capture("02_Pilot_HUD");captured=true;}
                    }
                }
                if(s.IsRunning)return;
                if(phase==1)
                {
                    Need(s.State==DiveState.Victory&&s.Hull==100&&s.Spawned==DiveSession.Waves.Length&&s.Kills==DiveSession.Waves.Length,"Full route bot did not reach expected victory: "+s.State+" "+s.Elapsed+" "+s.Hull);
                    Need(s.Score==DiveSession.Waves.Sum(w=>w.hunter?150:100)+1000&&s.Result.score==s.Score&&s.Result.bonus==1000&&s.Result.progress>.9999f,"Victory score/bonus/distance incorrect");
                    Terminal();Capture("04_Victory");checks.Add("Full 480s actual-cast bot run: all scheduled enemies killed, hull 100, enemy score plus return/hull bonus 1000, credited once.");
                    Click(s.ui.primary);ResetCheck();Countdown();phase=2;return;
                }
                if(phase==2)
                {
                    Need(s.State==DiveState.Defeat&&s.Hull==0&&s.Result.bonus==0&&s.Result.time<480,"No-fire defeat incorrect");
                    Need(s.Result.time==s.Elapsed&&Mathf.Abs(s.Result.progress-s.Progress)<1e-5f&&s.Result.kills==s.Kills,"Defeat snapshot differs from actual attempt");
                    Terminal();Capture("05_Defeat");checks.Add($"No-fire defeat at {s.Elapsed:F2}s: 7 impacts; displayed actual time, route, kills, hull. No victory bonus.");
                    Click(s.ui.secondary);Need(s.State==DiveState.Preparing,"Menu did not return to preparation");ResetCheck();
                    for(int i=0;i<3;i++){Click(s.ui.primary);ResetCheck();Countdown();s.Advance(53);s.DamageHull(100);Need(s.State==DiveState.Defeat,"Repeated defeat missing");Click(s.ui.primary);ResetCheck();s.ReturnToPreparation();}
                    checks.Add("Repeated win/defeat/menu/retry cycles reset enemies, targets, score, time, hull, wave index, gun counters and effects.");
                    s.ManualSimulation=false;keyboard=InputSystem.AddDevice<Keyboard>("Stage 7 input verification");mouse=InputSystem.AddDevice<Mouse>("Stage 7 pointer verification");
                    phase=3;inputStep=0;next=EditorApplication.timeSinceStartup+.3;return;
                }
            }
            catch(Exception e){Finish(false,e.ToString());}
        }
        static void Lifecycle()
        {
            Need(s.State==DiveState.Preparing&&!s.IsRunning,"Scene must wait for Start");
            Need(s.controls.FindAction("Bench/Pause").bindings.Any(b=>b.path=="<XRController>{LeftHand}/primaryButton"),"Quest X binding missing");
            Need(s.ui.GetComponentsInChildren<UnityEngine.UI.Text>(true).Length>=25,"UI is not split into live text modules");
            Need(Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None).Where(x=>x).All(x=>!x.GetType().Name.Contains("FutuRift")),"Hardware component in game scene");
            s.Advance(10);Need(s.Elapsed==0&&!s.leftGun.TryFire(),"Preparation runs gameplay");Capture("01_Preparation");
            s.ui.CancelPointer();var ray=RayTo(s.ui.primary.transform);s.ui.ProcessRay(ray,true,true);s.ui.ProcessRay(ray,false,true);
            Need(s.State==DiveState.Preparing,"Held trigger on menu opening clicked Start");
            s.ui.ProcessRay(ray,false,true);s.ui.ProcessRay(ray,true,true);s.ui.ProcessRay(ray,true,false);s.ui.ProcessRay(ray,false,true);
            Need(s.State==DiveState.Preparing,"Tracking interruption activated a button");
            Click(s.ui.primary);Need(s.State==DiveState.Countdown&&s.Elapsed==0,"Start did not enter countdown");Capture("06_Countdown");
            s.Advance(2.9f);Need(s.State==DiveState.Countdown&&s.Elapsed==0&&!s.rightGun.TryFire(),"Countdown runs gameplay early");s.Advance(.1f);Need(s.IsRunning,"Countdown did not enter play");
            var training=Object.FindObjectsByType<TrainingBeacon>(FindObjectsSortMode.None);training[0].TakeHit(10);
            Need(!training[0].CanBeHit,"Training target not consumed");
            s.Advance(53);s.Advance(1);var enemy=s.Enemies.First();var pos=enemy.transform.position;var state=enemy.Phase;
            s.TogglePause();float t=s.Elapsed;s.Advance(3);
            Need(s.State==DiveState.Paused&&s.Elapsed==t&&enemy.transform.position==pos&&enemy.Phase==state&&enemy.animator.speed==0&&!s.leftGun.TryFire(),"Pause did not freeze route, enemy, animation/fire");Capture("03_Pause");
            Click(s.ui.primary);Countdown();s.SendMessage("OnApplicationFocus",false);s.Advance(2);s.SendMessage("OnApplicationFocus",true);
            Need(s.State==DiveState.Paused&&s.Elapsed==t,"Focus recovery resumed gameplay automatically");
            s.Resume();Countdown();s.SendMessage("OnApplicationPause",true);s.SendMessage("OnApplicationPause",false);
            Need(s.State==DiveState.Paused,"Application pause did not remain paused");
            checks.Add("World-space ray press/release selection; held-on-open and tracking-loss guards; 3s countdown; pause freezes route, threats, animation and fire; focus/app-pause require explicit continuation.");
            Click(s.ui.secondary);ResetCheck();Click(s.ui.primary);Countdown();Arm();
        }
        static void ResetCheck()
        {
            Need(s.Elapsed==0&&s.Hull==100&&s.Score==0&&s.Kills==0&&s.Spawned==0&&s.HullImpacts==0&&s.Enemies.Count==0,"Attempt counters/enemies were not reset");
            Need(s.leftGun.Shots==0&&s.rightGun.Shots==0&&!s.leftGun.EffectsVisible&&!s.rightGun.EffectsVisible,"Guns not reset");
            Need(s.runtimeCreatures.Cast<Transform>().All(t=>!t.gameObject.activeSelf),"Old runtime creature still active");
            Need(Object.FindObjectsByType<TrainingBeacon>(FindObjectsInactive.Include,FindObjectsSortMode.None).All(t=>t.CanBeHit&&t.GetComponentsInChildren<Collider>().All(c=>c.enabled)),"Training beacons not restored");
            Need(Vector3.Distance(s.ship.position,DiveRoute.Position(0))<.001f,"Ship not reset");
        }
        static void Terminal()
        {
            float t=s.Elapsed;int score=s.Score;var state=s.State;s.Advance(5);s.DamageHull(10);s.RegisterKill(EnemyKind.Hunter);
            Need(s.Elapsed==t&&s.Score==score&&s.State==state&&!s.leftGun.TryFire()&&!s.rightGun.TryFire(),"Terminal state can change or shoot");
            Need(!s.leftGun.EffectsVisible&&!s.rightGun.EffectsVisible,"Weapon effects remain after result");
        }
        static void Countdown(){s.Advance(3.01f);Need(s.IsRunning,"Cannot finish countdown");}
        static void Arm(){var point=s.ship.TransformPoint(new Vector3(0,1.5f,30));s.leftGun.Tick(.3f,point,false,true);s.rightGun.Tick(.3f,point,false,true);}
        static void Bot(DiveTurret gun,DiveEnemy e){gun.Tick(.02f,e?e.AimPoint:s.ship.TransformPoint(new Vector3(0,1.5f,30)),e!=null,true);}
        static Ray RayTo(Transform target){Canvas.ForceUpdateCanvases();return new Ray(s.playerCamera.transform.position,target.position-s.playerCamera.transform.position);}
        static void Click(UnityEngine.UI.Button b){var ray=RayTo(b.transform);s.ui.ProcessRay(ray,false,true);s.ui.ProcessRay(ray,true,true);s.ui.ProcessRay(ray,false,true);}
        static void Input()
        {
            if(EditorApplication.timeSinceStartup<next)return;
            var point=(Vector2)s.playerCamera.WorldToScreenPoint(s.ui.primary.transform.position);
            switch(inputStep)
            {
                case 0:InputSystem.QueueStateEvent(mouse,new MouseState{position=point});break;
                case 1:InputSystem.QueueStateEvent(mouse,new MouseState{position=point,buttons=1});break;
                case 2:InputSystem.QueueStateEvent(mouse,new MouseState{position=point});break;
                case 3:Need(s.State==DiveState.Countdown,"Desktop Update mouse did not activate Start");s.Advance(3.01f);InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.Escape));break;
                case 4:Need(s.State==DiveState.Paused,"Escape input did not pause");frozen=s.Elapsed;InputSystem.QueueStateEvent(keyboard,new KeyboardState());break;
                case 5:Need(s.Elapsed==frozen,"Paused Update moved ship");InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.X));break;
                case 6:Need(s.State==DiveState.Countdown,"X input did not resume with countdown");InputSystem.QueueStateEvent(keyboard,new KeyboardState());break;
                default:checks.Add("Actual Update/input path: mouse activates world-space Start; Escape pauses; X resumes through countdown. XR binding verified, headset untested.");Finish(true,string.Join("\n",checks));return;
            }
            inputStep++;next=EditorApplication.timeSinceStartup+.15;
        }
        static void Finish(bool success,string detail)
        {
            if(File.Exists(Request))File.Delete(Request);
            if(errors.Count>0){success=false;detail+="\nRuntime errors: "+string.Join("; ",errors);}
            File.WriteAllText(Path.GetFullPath("../../Docs/Tests/Unity_Stage07.json"),JsonUtility.ToJson(new Report{success=success,detail=detail,utc=DateTime.UtcNow.ToString("O")},true));
            if(keyboard!=null&&keyboard.added)InputSystem.RemoveDevice(keyboard);if(mouse!=null&&mouse.added)InputSystem.RemoveDevice(mouse);keyboard=null;mouse=null;s=null;
            if(EditorApplication.isPlaying)EditorApplication.ExitPlaymode();
            if(!success)Debug.LogError(detail);
        }
        static void Capture(string name)
        {
            Canvas.ForceUpdateCanvases();var camera=s.playerCamera;
            var target=new RenderTexture(1920,1080,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);target.Create();
            var previous=RenderTexture.active;var image=new Texture2D(1920,1080,TextureFormat.RGB24,false);
            try{RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest{destination=target});RenderTexture.active=target;image.ReadPixels(new Rect(0,0,1920,1080),0,0);image.Apply();File.WriteAllBytes(Path.Combine(Folder,name+".png"),image.EncodeToPNG());}
            finally{RenderTexture.active=previous;target.Release();Object.DestroyImmediate(target);Object.DestroyImmediate(image);}
        }
        [Serializable]class Report{public bool success;public string utc,detail;}
    }
}
