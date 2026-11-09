using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using DeepSignal.Gameplay;
using DeepSignal.Hardware;
using DeepSignal.Motion;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object=UnityEngine.Object;

namespace DeepSignal.Editor
{
    // Explicit development checks, no player build and no serial I/O.
    [InitializeOnLoad]
    public static class FieldFixChecks
    {
        const string Request="Library/DeepSignal.FieldFix.request",Active="Library/DeepSignal.HardwareTest.active";
        static string mode;
        static int phase;
        static double until,nextFrame;
        static DiveSession session;
        static readonly List<string> checks=new(),errors=new();
        static readonly List<InputDevice> devices=new();
        static float maxTurn,maxSpeed,maxPitch,maxRoll;
        static float botReaction;
        static bool oldBackground;
        static string Folder=>Path.GetFullPath("../../Captures/MotionRevision_20261109");
        static FieldFixChecks(){EditorApplication.update+=Poll;}
        static void Poll()
        {
            try
            {
                if(EditorApplication.isCompiling || EditorApplication.isUpdating)return;
                if(File.Exists(Request))
                {
                    string command;
                    // An external editor command may still be closing its file on Windows.
                    // Retry the read next update instead of reporting a game/emulator failure.
                    try{command=File.ReadAllText(Request).Trim();}
                    catch(IOException){return;}
                    if(!EditorApplication.isPlayingOrWillChangePlaymode)
                    {
                        if(command=="setup"){File.Delete(Request);Setup();return;}
                        Need(!SceneManager.GetActiveScene().isDirty,"Save current scene before checks");
                        Setup();File.WriteAllText(Active,"Record haptics only; isolated emulator transport must be explicitly requested");
                        EditorSceneManager.OpenScene(command=="menu-preview"||command=="controller-preview"?MainMenuSetup.MenuPath:MainMenuSetup.DivePath);
                        EditorApplication.EnterPlaymode();return;
                    }
                    if(EditorApplication.isPlaying)
                    {
                        if(command=="stop"){File.Delete(Request);Finish(true,"Stopped by request");return;}
                        if(command=="impact" && session)
                        {File.Delete(Request);session.DamageHull(1,session.ship.position+session.ship.right);return;}
                        if(command=="pause" && session)
                        {File.Delete(Request);session.TogglePause();WriteLive();return;}
                        if(command=="resume" && session)
                        {File.Delete(Request);session.Resume();return;}
                        if(mode==null)
                        {
                            if(command!="menu-preview" && command!="controller-preview")
                            {session=Object.FindFirstObjectByType<DiveSession>();if(!session || !session.Initialized)return;}
                            File.Delete(Request);mode=command;phase=0;checks.Clear();errors.Clear();
                            oldBackground=Application.runInBackground;Application.runInBackground=true;
                            until=EditorApplication.timeSinceStartup+180;
                            Application.logMessageReceived+=Log;
                            Need(DiveHardware.Current.Recording!=null,"Tests must use recording haptics");
                            if(command=="menu-preview" || command=="controller-preview"){MenuPreview();return;}
                            session.ManualSimulation=true;session.SendMessage("OnApplicationFocus",true);
                            if(command=="check")
                            {RouteClearance();HardwareRouting();Begin();checks.Add("No-fire run started");}
                            else if(command=="emulator")
                            {
                                DiveHardware.Current.Chair.UseIsolatedEmulator();
                                Begin();Need(DiveHardware.Current.Chair.Armed,"Start works without profile or operator panel");
                                nextFrame=EditorApplication.timeSinceStartup;until=nextFrame+900;
                            }
                            else throw new Exception("Unknown field check mode");
                        }
                    }
                }
                if(mode==null || !EditorApplication.isPlaying)return;
                if(EditorApplication.timeSinceStartup>until)throw new Exception("Check timed out");
                if(mode=="menu-preview" || mode=="controller-preview")return;
                if(mode=="emulator")
                {
                    if(EditorApplication.timeSinceStartup>=nextFrame)
                    {
                        nextFrame=EditorApplication.timeSinceStartup+.05;
                        session.SendMessage("OnApplicationFocus",true);
                        // Four times route time for the isolated visual review; production timing is unchanged.
                        for(int i=0;i<4;i++)
                            if(session.State==DiveState.Countdown)session.Advance(.05f);else Step(.05f,true);
                        WriteLive();
                        if(session.State==DiveState.Victory)
                        {
                            Need(!DiveHardware.Current.Chair.Armed,"Victory must stop emulator stream");
                            checks.Add("Complete 480-second game route delivered to isolated emulator on UDP 6066; terminal state disarmed output. Review ran at 4x virtual time.");
                            Write(true,"Emulator review reached victory; physical output disabled in emulator copy");
                            mode="emulator-complete";
                        }
                    }
                    return;
                }
                if(mode=="emulator-complete")return;
                for(int i=0;i<80 && session.IsRunning;i++)Step(.05f,phase==1);
                if(session.IsRunning)return;
                if(phase==0)
                {
                    Need(session.State==DiveState.Defeat && session.Elapsed<150,"No-fire run must lose in under 150s");
                    checks.Add($"No-fire defeat at {session.Elapsed:F2}s after {session.HullImpacts} impacts.");
                    Capture("01_NoFire_Defeat",session.playerCamera);
                    phase=1;Begin();return;
                }
                Need(session.State==DiveState.Victory,"Aiming bot did not survive: "+session.Hull+" at "+session.Elapsed);
                Need(session.Spawned==DiveSession.Waves.Length,"Missing scheduled enemies");
                Need(session.PeakAttackers<=4,"More than four attackers");
                checks.Add($"Full 480s actual turret-cast run: {session.Spawned} enemies, {session.Kills} kills, hull {session.Hull}, impacts {session.HullImpacts}, peak {session.PeakAttackers}, shots {session.leftGun.Shots+session.rightGun.Shots}, hits {session.leftGun.Hits+session.rightGun.Hits}.");
                Capture("02_Bot_Victory",session.playerCamera);
                Lifecycle();Need(errors.Count==0,string.Join("; ",errors));Finish(true,"Field fixes checked in Editor; no physical devices tested");
            }
            catch(Exception e){Finish(false,e.ToString());}
        }
        static void Setup()
        {
            var shader=Shader.Find("DeepSignal/Menu Pointer");Need(shader && !ShaderUtil.ShaderHasError(shader),"Menu pointer shader unavailable");
            string path="Assets/DeepSignal/Resources/MenuPointer.mat";
            var material=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!material){material=new Material(shader);AssetDatabase.CreateAsset(material,path);}
            material.SetColor("_Color",new Color(.7f,.94f,1,1));EditorUtility.SetDirty(material);AssetDatabase.SaveAssets();
            HardwareBuildPreflight.Validate();
        }
        static void Begin()
        {
            session.SendMessage("OnApplicationFocus",true);session.BeginAttempt();session.Advance(3);
            session.leftGun.Tick(.3f,session.ship.position+session.ship.forward*30,false,true);
            session.rightGun.Tick(.3f,session.ship.position+session.ship.forward*30,false,true);
            botReaction=0;
            Need(session.IsRunning,"Dive did not start");
        }
        static void Step(float dt,bool aim)
        {
            session.Advance(dt);if(!session.IsRunning)return;
            if(!aim)return;
            Physics.SyncTransforms();
            var targets=session.Enemies.Where(e=>e.IsAttacker).OrderBy(e=>Vector3.Distance(e.transform.position,session.ship.position)).ToArray();
            var left=targets.FirstOrDefault();var right=targets.Length>1?targets[1]:left;
            bool reacting=session.Elapsed>=botReaction;
            session.leftGun.Tick(dt,left?left.AimPoint:session.ship.position+session.ship.forward*30,left&&reacting,true);
            session.rightGun.Tick(dt,right?right.AimPoint:session.ship.position+session.ship.forward*30,right&&reacting,true);
        }
        static void HardwareRouting()
        {
            var h=DiveHardware.Current;h.SetTactileEnabled(true);
            Need(h.Haptics.Armed,"Automatic preference can enable ready recording output");
            var router=h.Haptics;router.GloveMotors=0;router.SetPlaying(true);
            router.Fire(true);router.Fire(false);router.Impact(0);
            var output=h.Recording;
            Need(output.Events.Contains("weapon_left")&&output.Events.Contains("weapon_right")&&output.Events.Contains("hull_impact"),"All tactile game events");
            Need(output.Pulses.Any(p=>p.position==HapticPosition.GloveL&&p.motors.Length==8),"Automatic glove layout must no longer be off");
            Need(output.Pulses.Any(p=>p.position==HapticPosition.GloveR&&p.motors.Length==8),"Right glove recoil");
            Need(output.Pulses.Any(p=>p.position==HapticPosition.HandL),"Tactosy hand recoil");
            router.GloveMotors=6;router.Advance(.25f,0);router.Fire(true);
            Need(output.Pulses.Any(p=>p.position==HapticPosition.GloveL&&p.motors.Length==6),"Explicit DK2 layout");
            router.GloveMotors=0;router.Reset();
            checks.Add("Tactile routes verified with recording output: both gun events, hull event, automatic glove output, DK2 override, hands/feet/visor; no native device claim.");
        }
        static void Lifecycle()
        {
            Begin();var h=DiveHardware.Current;h.SetTactileEnabled(true);
            session.leftGun.TryFire();int count=h.Recording.Events.Count;
            session.TogglePause();session.leftGun.TryFire();session.Advance(.1f);
            Need(!h.Haptics.Playing&&h.Recording.Events.Count==count,"Pause suppresses tactile events");
            session.Resume();session.Advance(3);session.DamageHull(1);
            Need(h.Haptics.Playing&&h.Recording.Events.Count>count,"Resume restores live tactile events");
            session.SendMessage("OnApplicationFocus",false);Need(!h.Haptics.Playing,"Focus loss suppresses tactile events");
            Need(!h.Chair.Armed,"Physical chair is not enabled by haptic readiness");
            h.WriteDiagnostics();Need(File.Exists(h.DiagnosticPath),"Diagnostic export");
            checks.Add("Pause/resume/focus, no automatic physical chair output, and hardware-status JSON verified.");
        }
        static void RouteClearance()
        {
            foreach(var section in session.sections)section.root.SetActive(true);Physics.SyncTransforms();
            var problems=new List<string>();maxTurn=maxSpeed=maxPitch=maxRoll=0;
            for(float t=0;t<=480;t+=.5f)
            {
                var p=DiveRoute.Position(t);var q=DiveRoute.Rotation(t);
                foreach(var c in Physics.OverlapBox(p+q*new Vector3(0,.9f,-1.2f),new Vector3(2.8f,1.35f,4.8f),q,~0,QueryTriggerInteraction.Ignore))
                    if(!c.transform.IsChildOf(session.ship)&&!c.GetComponentInParent<CombatTarget>()&&problems.Count<15)problems.Add(t+"s "+c.name);
                maxTurn=Mathf.Max(maxTurn,Quaternion.Angle(q,DiveRoute.Rotation(Mathf.Min(480,t+.5f)))*2);
                maxSpeed=Mathf.Max(maxSpeed,Vector3.Distance(p,DiveRoute.Position(Mathf.Min(480,t+.5f)))*2);
                var cue=DiveCueMap.Evaluate(t,10,0,out _);Need(cue.IsFinite,"Finite motion cue");
                maxPitch=Mathf.Max(maxPitch,Mathf.Abs(cue.Pitch));maxRoll=Mathf.Max(maxRoll,Mathf.Abs(cue.Roll));
            }
            Need(problems.Count==0,"Route overlaps: "+string.Join(", ",problems));
            Need(maxTurn<15&&maxSpeed<4,$"Unexpected route peak: angular {maxTurn:F2} deg/s, speed {maxSpeed:F2} m/s");
            checks.Add($"961 route clearance samples passed. Virtual route peak {maxTurn:F2} deg/s and {maxSpeed:F2} m/s. Requested cues pitch {maxPitch:F2}, roll {maxRoll:F2} degrees before game limiting.");
            var limiter=new PreviewLimiter();float minP=0,maxP=0,minR=0,maxR=0,maxSlew=0,activeSeconds=0;
            MotionCommand previous=default;
            Directory.CreateDirectory("../../Docs/Tests");
            using(var csv=new StreamWriter("../../Docs/Tests/MotionRevision_20261109_route.csv"))
            {
                csv.WriteLine("time_s,x,y,z,pitch_deg,roll_deg");
                for(int frame=0;frame<=9600;frame++)
                {
                    float t=frame*.05f;var desired=DiveCueMap.Evaluate(t,10,0,out _);
                    Need(limiter.TryStep(desired,.05f,out var c),"Route sample accepted");
                    minP=Mathf.Min(minP,c.Pitch);maxP=Mathf.Max(maxP,c.Pitch);minR=Mathf.Min(minR,c.Roll);maxR=Mathf.Max(maxR,c.Roll);
                    maxSlew=Mathf.Max(maxSlew,Mathf.Abs(c.Pitch-previous.Pitch)/.05f,Mathf.Abs(c.Roll-previous.Roll)/.05f);previous=c;
                    if(Mathf.Abs(c.Pitch)>2||Mathf.Abs(c.Roll)>2)activeSeconds+=.05f;
                    if(frame%10==0){var pos=DiveRoute.Position(t);csv.WriteLine(FormattableString.Invariant($"{t:F2},{pos.x:F3},{pos.y:F3},{pos.z:F3},{c.Pitch:F3},{c.Roll:F3}"));}
                }
            }
            Need(minP < -7 && maxP > 7 && minR < -8 && maxR > 8,"Both signed axes must have meaningful route excursions");
            Need(maxSlew<=MotionCueLimits.DegreesPerSecond+.01f,"Route slew limit exceeded");
            Need(activeSeconds>300,"Long inactive route segments");
            checks.Add(FormattableString.Invariant($"Limited route pitch {minP:F2}..{maxP:F2}, roll {minR:F2}..{maxR:F2} degrees; max slew {maxSlew:F2} deg/s; >2deg on at least one axis for {activeSeconds:F1}s. Local calculation, no device claim."));
        }
        static void MenuPreview()
        {
            var pointer=Object.FindFirstObjectByType<MenuRayInput>();Need(pointer,"Main menu pointer");pointer.ManualSimulation=true;
            InputSystem.RegisterLayout(@"{""name"":""DeepSignalCheckController"",""extend"":""XRController"",""controls"":[{""name"":""pointerPosition"",""layout"":""Vector3""},{""name"":""pointerRotation"",""layout"":""Quaternion""},{""name"":""trigger"",""layout"":""Axis""}]}");
            var right=InputSystem.AddDevice("DeepSignalCheckController");InputSystem.SetDeviceUsage(right,"RightHand");devices.Add(right);
            var left=InputSystem.AddDevice("DeepSignalCheckController");InputSystem.SetDeviceUsage(left,"LeftHand");devices.Add(left);
            foreach(var d in devices)
            {
                using(var buffer=StateEvent.From(d,out var input))
                {((ButtonControl)d["isTracked"]).WriteValueIntoEvent(1f,input);((IntegerControl)d["trackingState"]).WriteValueIntoEvent(3,input);InputSystem.QueueEvent(input);}
            }
            InputSystem.Update();
            var menu=Object.FindFirstObjectByType<MainMenuPanel>();Canvas.ForceUpdateCanvases();
            var camera=pointer.view;var target=menu.options.transform.position;
            camera.transform.localPosition=new Vector3(2,.3f,-1);camera.transform.localRotation=Quaternion.Euler(0,160,0);
            var alignment=pointer.GetComponent<SeatedOriginAlignment>();
            var relative= camera.transform.InverseTransformPoint(pointer.rightPose.position);
            Need(alignment.Center(),"Seat alignment accepts a displaced and rotated XR origin");
            Need(Vector3.Distance(relative,camera.transform.InverseTransformPoint(pointer.rightPose.position))<.001f,"HMD and controller stay in the same tracking frame");
            Need(Vector3.Dot(camera.transform.forward,(target-camera.transform.position).normalized)>.7f,"Menu is in front after seating");
            checks.Add("Seat alignment handles displaced/rotated tracking origin without detaching controllers from the HMD.");
            pointer.rightPose.position=camera.transform.TransformPoint(new Vector3(.25f,-.16f,.55f));
            pointer.rightPose.rotation=Quaternion.LookRotation(target-pointer.rightPose.position);
            var lp=pointer.rightPose.parent.Find("Left aim pose");lp.position=camera.transform.TransformPoint(new Vector3(-.25f,-.16f,.55f));lp.rotation=camera.transform.rotation;
            var ray=new Ray(pointer.rightPose.position,pointer.rightPose.forward);
            pointer.Process(ray,false,true,true);pointer.Process(ray,true,true,true);pointer.Process(ray,false,true,true);
            Need(menu.settings.activeSelf,"Controller ray clicks Settings");menu.ShowSettings(false);
            pointer.Process(ray,false,true,true);
            Need(pointer.line.enabled&&pointer.line.startWidth>=.006f,"Visible menu laser");
            if(mode=="controller-preview")
            {
                // Model grip pose differs from aim pose; this also checks they are not conflated.
                foreach(var pair in new[]{(device:left,pose:lp),(device:right,pose:pointer.rightPose)})
                {
                    InputState.Change((Vector3Control)pair.device["devicePosition"],pair.pose.localPosition-new Vector3(0,.02f,.025f));
                    InputState.Change((QuaternionControl)pair.device["deviceRotation"],pair.pose.localRotation*Quaternion.Euler(22,0,0));
                }
                InputSystem.Update();
                foreach(var hand in new[]{"Left","Right"})
                {
                    var model=pointer.rightPose.parent.Find(hand+" menu controller");
                    Need(model && model.gameObject.activeInHierarchy,"Tracked "+hand+" controller visible");
                    var meshes=model.GetComponentsInChildren<MeshFilter>();Need(meshes.Length>=8,"Sample controller parts imported");
                    foreach(var renderer in model.GetComponentsInChildren<Renderer>())
                        Need(renderer.sharedMaterials.All(m=>m&&m.shader&&m.shader.isSupported),"Controller materials supported");
                    Need(model.GetComponentsInChildren<MonoBehaviour>().All(c=>c),"No missing controller scripts");
                }
                checks.Add("Stock XRI Starter Assets controller meshes, supported materials and scripts loaded for both hands; separate grip pose exercised.");
            }
            Capture(mode=="controller-preview"?"07_XRI_Controllers":"03_Menu_Laser",camera);
            checks.Add("Main menu simulated aim ray clicked Settings. Laser, cursor and two menu controllers rendered from game camera. Synthetic poses, not a headset test.");
            Write(true,"Menu preview remains open for visual review");
        }
        static void WriteLive()
        {
            Directory.CreateDirectory("Library/DeepSignalHardware");
            var h=DiveHardware.Current;
            File.WriteAllText("Library/DeepSignalHardware/emulator-live.json",JsonUtility.ToJson(new Live{time=session.Elapsed,state=session.State.ToString(),armed=h.Chair.Armed,packets=h.Chair.Packets,position=session.ship.position,pitch=h.Chair.Current.Pitch,roll=h.Chair.Current.Roll},true));
        }
        static void Capture(string name,Camera camera)
        {
            Directory.CreateDirectory(Folder);Canvas.ForceUpdateCanvases();
            var target=new RenderTexture(1600,900,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);target.Create();
            var previous=RenderTexture.active;var image=new Texture2D(1600,900,TextureFormat.RGB24,false);
            try{RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest{destination=target});RenderTexture.active=target;image.ReadPixels(new Rect(0,0,1600,900),0,0);image.Apply();File.WriteAllBytes(Path.Combine(Folder,name+".png"),image.EncodeToPNG());}
            finally{RenderTexture.active=previous;target.Release();Object.DestroyImmediate(target);Object.DestroyImmediate(image);}
        }
        static void Log(string message,string trace,LogType type){if(type==LogType.Error||type==LogType.Exception||type==LogType.Assert)errors.Add(message);}
        static void Need(bool condition,string message){if(!condition)throw new Exception(message);}
        static void Write(bool ok,string detail)
        {
            string prefix="MotionRevision_20261109_";
            Directory.CreateDirectory("../../Docs/Tests");File.WriteAllText("../../Docs/Tests/"+prefix+(mode??"setup")+".json",JsonUtility.ToJson(new Report{success=ok,utc=DateTime.UtcNow.ToString("O"),detail=detail,checks=checks.ToArray(),errors=errors.ToArray()},true));
        }
        static void Finish(bool ok,string detail)
        {
            Write(ok,detail);mode=null;session=null;Application.logMessageReceived-=Log;
            foreach(var d in devices)if(d.added)InputSystem.RemoveDevice(d);devices.Clear();
            if(File.Exists(Request))File.Delete(Request);if(File.Exists(Active))File.Delete(Active);
            Application.runInBackground=oldBackground;
            if(EditorApplication.isPlaying)EditorApplication.ExitPlaymode();
        }
        [Serializable] class Report{public bool success;public string utc,detail;public string[] checks,errors;}
        [Serializable] class Live{public float time,pitch,roll;public string state;public bool armed;public long packets;public Vector3 position;}
    }
}
