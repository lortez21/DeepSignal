using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using DeepSignal.Gameplay;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.XR;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Object=UnityEngine.Object;

namespace DeepSignal.Editor
{
    // Explicit local Editor checks. Never connects to a motion controller or sends device input.
    [InitializeOnLoad]
    public static class DiveGameplayCheck
    {
        const string Request="Library/DeepSignal.DiveCheck.request";
        static DiveSession session;
        static string mode;
        static double deadline;
        static float lastProgress;
        static Mouse mouse;
        static Keyboard keyboard;
        static DiveEnemy desktopTarget;
        static int inputStep,leftShots,rightShots;
        static double nextInput;
        static readonly List<string> checks=new();
        static readonly HashSet<string> captures=new();
        static readonly List<string> runtimeErrors=new();
        static string Folder=>Path.GetFullPath("../../Captures/Unity_Stages05_06");
        static DiveGameplayCheck(){EditorApplication.update+=Poll;Application.logMessageReceived+=Log;}
        static void Log(string message,string stack,LogType type)
        {if(session&&(type==LogType.Error||type==LogType.Exception||type==LogType.Assert))runtimeErrors.Add(message);}
        static void Require(bool value,string message){if(!value)throw new Exception(message);}
        static void Poll()
        {
            try
            {
                if(File.Exists(Request)&&!EditorApplication.isPlayingOrWillChangePlaymode&&!EditorApplication.isCompiling&&!EditorApplication.isUpdating)
                {
                    Require(SceneManager.GetActiveScene().path==DiveGameplaySetup.ScenePath,"Open gameplay scene first.");
                    EditorApplication.EnterPlaymode();return;
                }
                if(!session)
                {
                    if(!EditorApplication.isPlaying||!File.Exists(Request))return;
                    var candidate=Object.FindFirstObjectByType<DiveSession>();if(!candidate||!candidate.Initialized)return;
                    session=candidate;mode=File.ReadAllText(Request).Trim();File.Delete(Request);
                    checks.Clear();captures.Clear();runtimeErrors.Clear();lastProgress=0;
                    session.ManualSimulation=true;deadline=EditorApplication.timeSinceStartup+180;
                    // The manually driven checks model a focused game; desktop input check uses actual focus.
                    if(mode!="desktop")session.SendMessage("OnApplicationFocus",true);
                    Require(!XRSettings.isDeviceActive,"Desktop verification requires no active headset.");
                    Require(session.controls.actionMaps.SelectMany(m=>m.actions).All(a=>a.enabled),"Disabled input bindings.");
                    Require(Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None).Where(x=>x).All(x=>!x.GetType().Name.Contains("FutuRift")&&!x.GetType().Name.Contains("FoundationBench")),"Motion component found.");
                    checks.Add("Input bindings enabled; no hardware motion components; desktop Editor only.");
                    Directory.CreateDirectory(Folder);
                    if(mode=="combat"){Combat();Complete();return;}
                    if(mode=="clearance"){Clearance();Complete();return;}
                    if(mode=="desktop")
                    {
                        session.ManualSimulation=false;desktopTarget=Spawn(false,0);
                        mouse=InputSystem.AddDevice<Mouse>("Deep Signal gameplay check mouse");
                        keyboard=InputSystem.AddDevice<Keyboard>("Deep Signal gameplay check keyboard");
                        inputStep=0;nextInput=EditorApplication.timeSinceStartup+.3;
                        InputSystem.QueueStateEvent(mouse,new MouseState{position=session.playerCamera.WorldToScreenPoint(desktopTarget.AimPoint)});
                        return;
                    }
                    Require(mode=="route"||mode=="failure","Unknown check "+mode);
                    Arm(session.leftGun);Arm(session.rightGun);
                    if(mode=="route")Capture("01_Departure",session.playerCamera);
                }
                if(!EditorApplication.isPlaying)throw new Exception("Play stopped during verification.");
                Require(EditorApplication.timeSinceStartup<deadline,"Simulation timed out at "+session.Elapsed);
                if(mode=="desktop"){Desktop();return;}
                for(int frame=0;frame<50&&session.IsRunning;frame++)
                {
                    const float dt=.02f;
                    session.Advance(dt);Physics.SyncTransforms();
                    foreach(var e in session.Enemies)if(e.animator)e.animator.Update(dt);
                    Require(session.Enemies.Count(e=>e.IsAttacker)<=3,"More than three simultaneous attackers.");
                    Require(session.Progress+1e-5f>=lastProgress,"Progress went backwards.");lastProgress=session.Progress;
                    if(mode=="route")
                    {
                        var threats=session.Enemies.Where(e=>e.CanBeHit&&(e.Phase==EnemyPhase.Telegraph||e.Phase==EnemyPhase.Strike)).OrderBy(e=>Vector3.Distance(e.transform.position,session.ship.position)).ToArray();
                        if(threats.Length>0&&session.Elapsed<70&&!captures.Contains("02_Attack_warning"))Capture("02_Attack_warning",session.playerCamera);
                        Bot(session.leftGun,threats.FirstOrDefault(),dt);
                        Bot(session.rightGun,threats.LastOrDefault(),dt);
                        if(session.leftGun.EffectsVisible&&session.Elapsed>60&&!captures.Contains("03_Firing"))Capture("03_Firing",session.playerCamera);
                        if(session.Elapsed>=150&&!captures.Contains("04_Station_turn"))Capture("04_Station_turn",session.playerCamera);
                        if(session.Elapsed>=244&&!captures.Contains("05_Hunter"))Capture("05_Hunter",session.playerCamera);
                        if(session.Elapsed>=352&&!captures.Contains("06_Mixed_wave"))Capture("06_Mixed_wave",session.playerCamera);
                    }
                }
                if(session.IsRunning)return;
                if(session.Hull>0&&!session.Arrived)return; // Losing Editor focus is not a defeat.
                float frozen=session.Elapsed;session.Advance(1);
                Require(session.Elapsed==frozen&&!session.leftGun.TryFire()&&!session.rightGun.TryFire(),"Movement/fire continues after end.");
                Require(!session.leftGun.EffectsVisible&&!session.rightGun.EffectsVisible,"Residual weapon effects after end.");
                if(mode=="route")
                {
                    Require(session.Arrived,"Bot failed to reach dock: hull="+session.Hull+", t="+session.Elapsed+", kills="+session.Kills+", hits="+session.leftGun.Hits+"/"+session.rightGun.Hits);
                    Require(session.Spawned==DiveSession.Waves.Length,"Missing waves: "+session.Spawned);
                    Require(Vector3.Distance(session.ship.position,DiveRoute.Position(480))<.01f,"Incorrect dock position.");
                    Require(session.Progress>.9999f,"Incorrect final progress.");
                    Capture("07_Dock",session.playerCamera);
                    checks.Add($"Full 480-second route; {session.Spawned} enemies spawned, {session.Kills} killed via actual turret casts, peak {session.PeakAttackers}, hull {session.Hull}, score {session.Score}.");
                    checks.Add($"Left gun: {session.leftGun.Shots} shots / {session.leftGun.Hits} hits; right gun: {session.rightGun.Shots} / {session.rightGun.Hits}.");
                }
                else
                {
                    Require(session.Hull==0&&!session.Arrived,"No-fire run did not end in hull depletion.");
                    Capture("08_Hull_depleted_preview",session.playerCamera);
                    checks.Add($"No-fire run stops at {session.Elapsed:F2}s, hull 0, {session.HullImpacts} impacts. Time and fire remain stopped.");
                }
                checks.Add("Monotonic distance progress, attacker limit, terminal movement/fire/effect shutdown passed.");Complete();
            }
            catch(Exception e)
            {
                if(File.Exists(Request))File.Delete(Request);Write(false,e.ToString());CleanupInput();session=null;
                if(EditorApplication.isPlaying)EditorApplication.ExitPlaymode();Debug.LogException(e);
            }
        }
        static void Arm(DiveTurret gun){gun.Tick(.3f,session.ship.TransformPoint(new Vector3(0,1.5f,30)),false,true);}
        static void Desktop()
        {
            if(EditorApplication.timeSinceStartup<nextInput)return;
            Vector2 point=session.playerCamera.WorldToScreenPoint(desktopTarget.AimPoint);
            if(inputStep==0)
            {
                leftShots=session.leftGun.Shots;rightShots=session.rightGun.Shots;
                InputSystem.QueueStateEvent(mouse,new MouseState{position=point,buttons=1});nextInput=EditorApplication.timeSinceStartup+.18;
            }
            else if(inputStep==1)
            {
                Require(session.leftGun.Shots>leftShots&&session.leftGun.Hits>0&&session.rightGun.Shots==rightShots,"LMB did not independently fire/hit with left turret.");
                leftShots=session.leftGun.Shots;
                InputSystem.QueueStateEvent(mouse,new MouseState{position=point,buttons=2});nextInput=EditorApplication.timeSinceStartup+.18;
            }
            else if(inputStep==2)
            {
                Require(session.rightGun.Shots>rightShots&&session.rightGun.Hits>0&&session.leftGun.Shots==leftShots,"RMB did not independently fire/hit with right turret.");
                InputSystem.QueueStateEvent(mouse,new MouseState{position=point,buttons=4,delta=new Vector2(120,25)});nextInput=EditorApplication.timeSinceStartup+.2;
            }
            else if(inputStep==3)
            {
                Require(Quaternion.Angle(session.view.localRotation,Quaternion.identity)>1,"Middle mouse look failed.");
                InputSystem.QueueStateEvent(mouse,new MouseState{position=point});
                InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.R));nextInput=EditorApplication.timeSinceStartup+.2;
            }
            else
            {
                Require(Quaternion.Angle(session.view.localRotation,Quaternion.identity)<.01f,"R look reset failed.");
                checks.Add("Actual Update/input path: virtual LMB fires and hits only with left gun; RMB only right gun; MMB look; R resets view.");Complete();return;
            }
            inputStep++;
        }
        static void CleanupInput()
        {
            if(mouse!=null&&mouse.added)InputSystem.RemoveDevice(mouse);
            if(keyboard!=null&&keyboard.added)InputSystem.RemoveDevice(keyboard);
            mouse=null;keyboard=null;
        }
        static void Bot(DiveTurret gun,DiveEnemy enemy,float dt)
        {
            var point=enemy?enemy.AimPoint:session.ship.TransformPoint(new Vector3(0,1.5f,30));
            gun.Tick(dt,point,enemy!=null,true);
        }
        static DiveEnemy Spawn(bool hunter,int serial)
        {
            var e=Object.Instantiate(hunter?session.hunterPrefab:session.rammerPrefab,session.runtimeCreatures);
            e.Initialize(session,serial);e.transform.position=session.ship.TransformPoint(new Vector3(0,1.8f,12));
            e.transform.rotation=session.ship.rotation*Quaternion.Euler(0,180,0);e.animator.Update(.01f);Physics.SyncTransforms();return e;
        }
        static void Combat()
        {
            var rammer=Spawn(false,0);Arm(session.leftGun);Arm(session.rightGun);
            session.leftGun.Aim(rammer.AimPoint,1);session.rightGun.Aim(rammer.AimPoint,1);Physics.SyncTransforms();
            Require(Vector3.Angle(session.leftGun.muzzle.forward,rammer.AimPoint-session.leftGun.muzzle.position)<3,"Left muzzle does not follow aim.");
            Require(Vector3.Angle(session.rightGun.muzzle.forward,rammer.AimPoint-session.rightGun.muzzle.position)<3,"Right muzzle does not follow aim.");
            Require(session.leftGun.TryFire()&&rammer.Health==40,"Left gun did not deal 10 to Rammer.");
            Require(!session.leftGun.TryFire()&&rammer.Health==40,"Gun bypassed cooldown.");
            Require(session.rightGun.TryFire()&&rammer.Health==30,"Right gun is not independent or missed.");
            for(int hit=3;hit<=5;hit++)
            {
                session.leftGun.Tick(.25f,rammer.AimPoint,false,true);Physics.SyncTransforms();
                Require(session.leftGun.TryFire()&&rammer.Health==(5-hit)*10,"Rammer hit count incorrect.");
            }
            Require(!rammer.hitShape.enabled,"Rammer must die on fifth hit.");
            int score=session.Score;rammer.TakeHit(100);Require(session.Score==score&&score==100,"Duplicate kill score.");
            for(int i=0;i<700;i++)rammer.Tick(.02f);
            Require(session.Hull==100&&!rammer.AttackConsumed,"Dead enemy still attacks.");Object.DestroyImmediate(rammer.gameObject);
            var hunter=Spawn(true,1);session.rightGun.Tick(.25f,hunter.AimPoint,false,true);Physics.SyncTransforms();
            Require(session.rightGun.TryFire()&&hunter.Health==10,"Hunter must survive first hit.");
            session.rightGun.Tick(.25f,hunter.AimPoint,false,true);Physics.SyncTransforms();
            Require(session.rightGun.TryFire()&&hunter.Health==0&&session.Score==250,"Hunter must die on second shot and give 150.");Object.DestroyImmediate(hunter.gameObject);
            foreach(bool fast in new[]{false,true})
            {
                var e=Spawn(fast,0);int before=session.Hull,impacts=session.HullImpacts;
                bool telegraph=false,strike=false,retreat=false;
                for(int i=0;i<800;i++){e.Tick(.02f);telegraph|=e.Phase==EnemyPhase.Telegraph;strike|=e.Phase==EnemyPhase.Strike;retreat|=e.Phase==EnemyPhase.Retreat;}
                Require(telegraph&&strike&&retreat,"Enemy skipped a visible attack stage.");
                Require(session.Hull==before-(fast?10:15)&&session.HullImpacts==impacts+1,"Taran damage repeated or incorrect.");
                Require(e.AttackConsumed&&e.Phase==EnemyPhase.Finished,"Enemy did not retreat after attack.");Object.DestroyImmediate(e.gameObject);
            }
            // Inactive tracking must require a fresh trigger release before firing again.
            Arm(session.leftGun);session.leftGun.StopEffects();int shots=session.leftGun.Shots;
            session.leftGun.Tick(.3f,session.ship.position+session.ship.forward*30,true,true);
            Require(session.leftGun.Shots==shots,"Held trigger fired after input interruption.");
            float beforePause=session.Elapsed;var beforeShip=session.ship.position;
            session.SendMessage("OnApplicationFocus",false);session.Advance(1);
            Require(session.Elapsed==beforePause&&session.ship.position==beforeShip&&!session.leftGun.TryFire(),"Focus loss did not freeze movement/fire.");
            session.SendMessage("OnApplicationFocus",true);Require(session.IsRunning,"Focus recovery failed.");
            checks.Add("Both real muzzle rays hit; independent cooldowns; Rammer 5 hits / Hunter 2; kill score once; dead enemies cannot attack; both attack telegraphs and single damage events; fresh trigger release after interruption.");
        }
        static void Clearance()
        {
            foreach(var section in session.sections)section.root.SetActive(true);
            Physics.SyncTransforms();var problems=new List<string>();float maxTurn=0,maxSpeed=0,minY=0;
            for(float t=0;t<=480;t+=.5f)
            {
                var p=DiveRoute.Position(t);var q=DiveRoute.Rotation(t);
                // Conservative occupied hull volume, excluding empty nose/tail trim.
                foreach(var c in Physics.OverlapBox(p+q*new Vector3(0,.9f,-1.2f),new Vector3(2.8f,1.35f,4.8f),q,~0,QueryTriggerInteraction.Ignore))
                {
                    if(c.transform.IsChildOf(session.ship)||c.GetComponentInParent<CombatTarget>())continue;
                    if(problems.Count<40)problems.Add(t+"s "+c.name);
                }
                maxTurn=Mathf.Max(maxTurn,Quaternion.Angle(q,DiveRoute.Rotation(Mathf.Min(480,t+.5f)))*2);
                maxSpeed=Mathf.Max(maxSpeed,Vector3.Distance(p,DiveRoute.Position(Mathf.Min(480,t+.5f)))*2);minY=Mathf.Min(minY,p.y);
            }
            Require(problems.Count==0,"Route geometry overlaps hull: "+string.Join(", ",problems));
            Require(Vector3.Distance(DiveRoute.Position(480),DiveRoute.Position(479.99f))<.001f,"Dock approach does not ease to rest.");
            Require(maxTurn<15&&maxSpeed<4&&minY<-5,"Route turn/speed/depth unexpected.");
            checks.Add($"961 hull-volume samples: no environment overlaps; max sampled speed {maxSpeed:F2} m/s, angular change {maxTurn:F2} deg/s; depth change {minY:F2}m; smooth stop. Virtual route only, not physical chair limits.");
        }
        static void Complete()
        {
            Require(runtimeErrors.Count==0,"Runtime errors: "+string.Join("; ",runtimeErrors));
            Write(true,string.Join("\n",checks));CleanupInput();session=null;EditorApplication.ExitPlaymode();
        }
        static void Write(bool success,string detail)
        {
            string path=Path.GetFullPath("../../Docs/Tests/Unity_Stages05_06_"+(mode??"startup")+".json");Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path,JsonUtility.ToJson(new Result{success=success,detail=detail,utc=DateTime.UtcNow.ToString("O")},true));
        }
        public static void Capture(string name,Camera camera)
        {
            captures.Add(name);Canvas.ForceUpdateCanvases();
            var target=new RenderTexture(1920,1080,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);target.Create();
            var previous=RenderTexture.active;var image=new Texture2D(1920,1080,TextureFormat.RGB24,false);
            try
            {
                RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest{destination=target});
                RenderTexture.active=target;image.ReadPixels(new Rect(0,0,1920,1080),0,0);image.Apply();
                File.WriteAllBytes(Path.Combine(Folder,name+".png"),image.EncodeToPNG());
            }
            finally{RenderTexture.active=previous;target.Release();Object.DestroyImmediate(target);Object.DestroyImmediate(image);}
        }
        [Serializable]class Result{public bool success;public string detail,utc;}
    }
}
